using System;
using System.Linq;
using System.Threading;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private const string OfflineWriteField = "storage.offlineWrite";

        public sealed class OfflineStagingOutcome
        {
            private int _consumed;

            internal OfflineStagingOutcome(SessionProgressSave owner, ProgressSaveAdmission.Ticket ticket,
                OfflineSettlementWriteCandidate settlement, OfflineHistoryWriteCandidate history, FeatureDiagnostic diagnostic,
                StagingResult staging = null, PrepublicationResult prepublication = null, FeatureDiagnostic release = null)
            {
                Owner = owner;
                Ticket = ticket;
                Settlement = settlement;
                History = history;
                Diagnostic = diagnostic ?? release;
                ReleaseDiagnostic = release;
                Staging = staging;
                Prepublication = prepublication;
            }

            internal SessionProgressSave Owner { get; }
            internal ProgressSaveAdmission.Ticket Ticket { get; }
            internal OfflineSettlementWriteCandidate Settlement { get; }
            internal OfflineHistoryWriteCandidate History { get; }
            internal StagingResult Staging { get; }
            internal PrepublicationResult Prepublication { get; }
            internal bool TryConsume() => Interlocked.Exchange(ref _consumed, 1) == 0;
            public bool IsReady => Prepublication != null && Prepublication.Ready != null;
            public StorageFileId TemporaryFile => Staging == null ? null : Staging.File;
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
        }

        public OfflineStagingOutcome StageOfflineSettlement(OfflineSettlementWriteCandidate candidate, ProgressSaveValidationWork work = null) =>
            StageOfflineWrite(candidate, null, work);

        public OfflineStagingOutcome StageOfflineHistoryCompaction(OfflineHistoryWriteCandidate candidate, ProgressSaveValidationWork work = null) =>
            StageOfflineWrite(null, candidate, work);

        // The session owner calls staging at the session boundary. The handoff retains
        // the active lane and lease until dispatch or abandonment.
        private OfflineStagingOutcome StageOfflineWrite(OfflineSettlementWriteCandidate settlement, OfflineHistoryWriteCandidate history,
            ProgressSaveValidationWork work)
        {
            if (settlement == null ? history == null || !ReferenceEquals(history.Coordinator, this) : !ReferenceEquals(settlement.Coordinator, this))
            {
                return new OfflineStagingOutcome(this, null, settlement, history, StaleOfflineWrite());
            }

            var binding = settlement == null ? history.Binding : settlement.Queue.Settlement.Binding;
            var basis = settlement == null ? history.Basis : settlement.Queue.Boundary.Basis;
            bool MatchesSession() => binding.Check() == null && _admission.IsCurrentBinding(binding)
                && _admission.MatchesConfirmedVersion(binding, basis.ReadVersion)
                && (settlement == null ? binding.Session.MatchesOfflineHistoryReferences(history.Session)
                    : binding.Session.MatchesOfflineHead(settlement.Queue.Settlement.Head));

            var diagnostic = binding.Check() ?? _admission.CheckSaveConditions(binding);
            if (diagnostic != null || !MatchesSession())
            {
                return new OfflineStagingOutcome(this, null, settlement, history, diagnostic ?? StaleOfflineWrite());
            }
            var admission = _admission.RequestOfflineWrite(binding);
            var ticket = admission.Ticket;
            if (ticket == null)
            {
                return new OfflineStagingOutcome(this, null, settlement, history, admission.Diagnostic);
            }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            ticket.Operation.IsVerificationSettlement = settlement != null;
#endif
            bool handoff = false;
            var evidence = EvidenceState.Clear;
            StagingResult staged = null;
            try
            {
                bool IsActive(StorageOperation operation) => ReferenceEquals(operation, ticket.Operation)
                    && _admission.IsActiveWriteTicket(operation) && MatchesSession();
                var context = _admission.GetWriteContext(ticket.Operation);
                if (context == null)
                {
                    return new OfflineStagingOutcome(this, ticket, settlement, history, StaleOfflineWrite());
                }

                var observed = basis.Observation.Files;
                var current = observed.First(file => file.File.Equals(StorageFileId.Current)).Read.State;
                var previous = observed.First(file => file.File.Equals(StorageFileId.PreviousNormal)).Read.State;
                var request = new Request(ticket.Operation, binding, StoragePublishMode.Rotate, basis, current, previous,
                    settlement == null ? history.Envelope : settlement.Envelope, settlement == null ? history.CopyBytes() : settlement.CopyBytes(),
                    (bytes, budget) => settlement == null ? ValidateOfflineHistoryWrite(history, bytes, budget)
                        : ValidateOfflineSettlementWrite(settlement, bytes, budget));
                var prepared = _writer.Prepare(request, context.Target, context.LocalSaveServiceAvailable, IsActive, context.EvidenceState, work);
                if (prepared.Candidate == null)
                {
                    evidence = prepared.ReleaseDiagnostic == null ? SaveResultPolicy.FailureEvidence(prepared.Diagnostic) : EvidenceState.UnresolvedEvidence;
                    return new OfflineStagingOutcome(this, ticket, settlement, history, prepared.Diagnostic, release: prepared.ReleaseDiagnostic);
                }

                evidence = EvidenceState.UnresolvedEvidence;
                staged = _writer.Stage(prepared.Candidate);
                if (staged.Verified == null)
                {
                    if (staged.ReleaseDiagnostic == null && (staged.Write == null
                        || (staged.Write.Status == StorageMutationStatus.NotApplied && staged.Observed == null)))
                    {
                        evidence = SaveResultPolicy.FailureEvidence(staged.Diagnostic);
                    }
                    return new OfflineStagingOutcome(this, ticket, settlement, history, staged.Diagnostic, staged, release: staged.ReleaseDiagnostic);
                }

                var confirmed = _writer.ConfirmForPublication(staged.Verified, _admission.GetWriteContext);
                handoff = confirmed.Ready != null;
                return new OfflineStagingOutcome(this, ticket, settlement, history, confirmed.Diagnostic, staged, confirmed, confirmed.ReleaseDiagnostic);
            }
            catch (Exception error) when (error is TimeoutException || error is OperationCanceledException)
            {
                evidence = EvidenceState.UnresolvedEvidence;
                return new OfflineStagingOutcome(this, ticket, settlement, history,
                    new FeatureDiagnostic("StorageSessionSaveInterrupted", OfflineWriteField, details: error.GetType().Name), staged);
            }
            finally
            {
                if (!handoff) { _admission.Complete(ticket, evidence); }
            }
        }

        public FeatureDiagnostic AbandonOfflineWrite(OfflineStagingOutcome outcome)
        {
            if (outcome == null || !ReferenceEquals(outcome.Owner, this) || !outcome.IsReady
                || !outcome.TryConsume() || !outcome.Prepublication.Ready.TryBeginDispatch())
            {
                return new FeatureDiagnostic("StorageWriteTicketInactive", OfflineWriteField);
            }

            try { return _writer.ReleasePublicationLease(outcome.Prepublication.Ready.Lease); }
            finally { _admission.Complete(outcome.Ticket, EvidenceState.UnresolvedEvidence); }
        }

        private static FeatureDiagnostic StaleOfflineWrite() => new FeatureDiagnostic("StaleOfflineSettlement", OfflineWriteField);
    }
}
