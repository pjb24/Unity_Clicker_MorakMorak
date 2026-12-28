using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveStorageObserver;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using RecoveryResult = MorakMorak.Application.ProgressSaveRecovery.Result;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        public sealed class OfflineReconciliationOutcome
        {
            internal OfflineReconciliationOutcome(PublicationStatus status, OfflinePublicationOutcome original, RecoveryResult recovery = null,
                OfflinePublicationOutcome confirmed = null, FeatureDiagnostic diagnostic = null, bool requiresRestore = false)
            {
                Status = status;
                Original = original;
                Recovery = recovery;
                Confirmed = confirmed;
                Diagnostic = diagnostic ?? (recovery == null ? null : recovery.Diagnostic);
                RequiresRestore = requiresRestore;
            }

            public PublicationStatus Status { get; }
            public OfflinePublicationOutcome Original { get; }
            public RecoveryResult Recovery { get; }
            public OfflinePublicationOutcome Confirmed { get; }
            public bool RequiresRestore { get; }
            public FeatureDiagnostic Diagnostic { get; }
        }

        public OfflineReconciliationOutcome ReconcileOfflineWrite(ProgressSaveAdmission.Binding binding, OfflinePublicationOutcome original,
            ProgressSaveValidationWork work = null)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            if (original == null || original.Finalization == null
                || !ReferenceEquals(original.Staging.Owner, this)
                || (original.Status != PublicationStatus.OutcomeUnknown && !original.Staging.Ticket.OfflineFileConfirmed
                    && !original.Staging.Ticket.OfflinePublicationHousekeeping))
            {
                return HoldOfflineReconciliation(original, new FeatureDiagnostic("StoragePublicationTicketMismatch", OfflineWriteField));
            }

            var originalTicket = original.Staging.Ticket;
            var ownerError = binding.Owner.CheckOwner(originalTicket.Operation.Owner);
            if (ownerError != null) { return HoldOfflineReconciliation(original, ownerError); }
            var admission = _admission.BeginOfflineReconciliation(binding, originalTicket);
            var reader = admission.Ticket;
            if (reader == null) { return HoldOfflineReconciliation(original, admission.Diagnostic); }

            try
            {
                var ready = original.Finalization.Verification.Publication.Request;
                var prepared = ready.Staged.Prepared;
                var observer = prepared.Observation.Observer;
                var observation = observer.Observe(reader.Operation, binding.Source, true,
                    (file, state, _) => ResolveOfflinePublicationEvidence(original.Staging, prepared, file, state), work);
                // W6 and a clean release, or an earlier reconciliation, may already have cleared the writer hold.
                // The admission still owns the exact deferred ticket and the file state must be checked again.
                bool confirmationReleased = original.ReconciledBasis != null
                    || (original.Status == PublicationStatus.WriteConfirmed && original.Finalization.EvidenceState == EvidenceState.Clear);
                var reconciled = _writer.InspectPublication(original.Finalization, observation, binding.Source, true, confirmationReleased);
                if (reconciled.Recovery.Status == Decision.Held)
                {
                    return HoldOfflineReconciliation(original, reconciled.Recovery.Diagnostic, reconciled.Recovery);
                }

                bool published = reconciled.Status == PublicationStatus.WriteConfirmed;
                bool matchesLive = published && ReferenceEquals(binding, originalTicket.Binding)
                    && (original.Staging.Settlement == null ? binding.Session.MatchesOfflineHistoryReferences(original.Staging.History.Session)
                        : binding.Session.MatchesOfflineHead(original.Staging.Settlement.Queue.Settlement.Head));
                var diagnostic = _admission.ResolveOfflineReconciliation(reader, originalTicket, reconciled.Recovery, published, matchesLive,
                    prepared.Publication.Current.Version, () => _writer.ReleaseReconciledPublication(original.Finalization, confirmationReleased),
                    out bool adoption, out bool requiresRestore);
                if (diagnostic != null)
                {
                    return HoldOfflineReconciliation(original, diagnostic, new RecoveryResult(Decision.Held, observation, diagnostic: diagnostic));
                }

                var confirmed = published ? new OfflinePublicationOutcome(original.Staging, original.Finalization,
                    requiresRestore ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear, awaitingAdoption: adoption, reconciledBasis: reconciled.Recovery) : null;
                return new OfflineReconciliationOutcome(reconciled.Status, original, reconciled.Recovery, confirmed, requiresRestore: requiresRestore);
            }
            catch (Exception error) when (error is TimeoutException || error is OperationCanceledException)
            {
                return HoldOfflineReconciliation(original, new FeatureDiagnostic("StorageRestoreInterrupted", OfflineWriteField, details: error.GetType().Name));
            }
            finally { _admission.Complete(reader); }
        }

        private static FeatureValidationResult<Evidence> ResolveOfflinePublicationEvidence(OfflineStagingOutcome staging, Prepared prepared,
            StorageFileId file, StorageFileState state)
        {
            bool isCandidate = state.Version == prepared.Publication.Temporary.Version
                && (file.Equals(StorageFileId.Current) || file.Equals(staging.TemporaryFile));
            if (isCandidate)
            {
                var source = staging.Settlement == null ? prepared.OriginalCurrent.ValidationEvidence.Original : staging.Ticket.Binding.Source;
                return FeatureValidationResult<Evidence>.Success(new Evidence(source, prepared.Candidate));
            }

            var original = file.Equals(StorageFileId.PreviousNormal) && state.Version == prepared.Publication.Current.Version
                ? prepared.OriginalCurrent : prepared.Observation.Files.SingleOrDefault(row => row.File.Equals(file));
            return original != null && original.ValidationEvidence != null && original.Read.State.Version == state.Version
                ? FeatureValidationResult<Evidence>.Success(original.ValidationEvidence)
                : FeatureValidationResult<Evidence>.Failure(new FeatureDiagnostic("StoragePublicationEvidenceMismatch", OfflineWriteField));
        }

        private static OfflineReconciliationOutcome HoldOfflineReconciliation(OfflinePublicationOutcome original, FeatureDiagnostic diagnostic,
            RecoveryResult recovery = null) => new OfflineReconciliationOutcome(original == null ? PublicationStatus.OutcomeUnknown : original.Status,
                original, recovery, diagnostic: diagnostic);
    }
}
