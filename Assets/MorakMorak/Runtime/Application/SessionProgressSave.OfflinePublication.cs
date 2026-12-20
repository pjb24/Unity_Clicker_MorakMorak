using System;
using System.Threading;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        public sealed class OfflinePublicationOutcome
        {
            private int _adoptionStarted;

            internal OfflinePublicationOutcome(OfflineStagingOutcome staging, FinalizationResult finalization,
                EvidenceState evidence, FeatureDiagnostic diagnostic = null, bool awaitingAdoption = false,
                ProgressSaveRecovery.Result reconciledBasis = null)
            {
                Staging = staging;
                Finalization = finalization;
                Evidence = evidence;
                Diagnostic = diagnostic ?? (finalization == null || reconciledBasis != null ? null : finalization.Diagnostic);
                AwaitingAdoption = awaitingAdoption;
                ReconciledBasis = reconciledBasis;
            }

            internal OfflineStagingOutcome Staging { get; }
            internal FinalizationResult Finalization { get; }
            internal ProgressSaveRecovery.Result ReconciledBasis { get; }
            internal bool TryBeginAdoption() => Interlocked.Exchange(ref _adoptionStarted, 1) == 0;
            public bool AwaitingAdoption { get; }
            public PublicationStatus Status => ReconciledBasis != null ? PublicationStatus.WriteConfirmed
                : Finalization == null ? PublicationStatus.NotApplied : Finalization.Status;
            public EvidenceState Evidence { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic => Finalization == null || ReconciledBasis != null ? null : Finalization.ReleaseDiagnostic;
            public StorageMutationResult Cleanup => Finalization == null ? null : Finalization.Cleanup;
            public ProgressSaveKey Owner => Finalization == null ? null : Finalization.Owner;
            public Guid? OperationId => Finalization == null ? (Guid?)null : Finalization.Ticket;
            public StorageFileId TemporaryFile => Staging == null ? null : Staging.TemporaryFile;
            public ProgressSaveEnvelope ConfirmedEnvelope => ReconciledBasis != null ? ReconciledBasis.Candidate
                : Status == PublicationStatus.WriteConfirmed ? Finalization.Verification.VerifiedCurrent : null;
            public string ConfirmedVersion => ReconciledBasis != null ? ReconciledBasis.ReadVersion
                : Status == PublicationStatus.WriteConfirmed ? Finalization.Verification.Current.Value.State.Version : null;
            public string PreviousVersion => Status == PublicationStatus.WriteConfirmed ? Staging.Prepublication.Ready.Publication.Current.Version : null;
            public ProgressSaveLedger.SettlementReceipt ConfirmedReceipt
            {
                get
                {
                    if (Status != PublicationStatus.WriteConfirmed || Staging.Settlement == null) { return null; }
                    var receipts = ConfirmedEnvelope.Payload.Ledger.Receipts;
                    return receipts[receipts.Count - 1];
                }
            }
        }

        // File confirmation transfers the active ticket to the session adoption step.
        public OfflinePublicationOutcome PublishOfflineWrite(OfflineStagingOutcome staging)
        {
            if (staging == null || !ReferenceEquals(staging.Owner, this) || !staging.IsReady)
            {
                var diagnostic = staging == null || !ReferenceEquals(staging.Owner, this) ? null : staging.Diagnostic;
                return new OfflinePublicationOutcome(null, null, EvidenceState.Clear,
                    diagnostic ?? new FeatureDiagnostic("StorageWriteTicketInactive", OfflineWriteField));
            }
            var ticket = staging.Ticket;
            if (!ticket.Binding.Session.IsOwnerThread)
            {
                return new OfflinePublicationOutcome(staging, null, EvidenceState.Clear, new FeatureDiagnostic("SessionThreadMismatch", OfflineWriteField));
            }
            if (!staging.TryConsume())
            {
                return new OfflinePublicationOutcome(staging, null, EvidenceState.Clear,
                    new FeatureDiagnostic("StoragePublicationAlreadyAttempted", OfflineWriteField));
            }

            bool awaitingAdoption = false;
            var evidence = EvidenceState.PublicationOutcomeUnknown;
            try
            {
                var published = _writer.Publish(staging.Prepublication.Ready);
                var final = _writer.FinalizePublication(_writer.VerifyPublication(published));
                evidence = final.EvidenceState;
                ticket.OfflinePublicationHousekeeping = evidence == EvidenceState.UnresolvedEvidence;
                if (final.Status == PublicationStatus.WriteConfirmed)
                {
                    awaitingAdoption = _admission.RetainOfflineFileConfirmation(ticket);
                    if (!awaitingAdoption) { evidence = EvidenceState.UnresolvedEvidence; }
                }
                else if (evidence == EvidenceState.Clear)
                {
                    evidence = SaveResultPolicy.FailureEvidence(final.Diagnostic);
                }
                return new OfflinePublicationOutcome(staging, final, evidence, awaitingAdoption: awaitingAdoption);
            }
            finally
            {
                if (!awaitingAdoption) { _admission.Complete(ticket, evidence); }
            }
        }

        public bool DeferOfflineAdoption(OfflinePublicationOutcome outcome) => outcome != null && outcome.AwaitingAdoption
            && ReferenceEquals(outcome.Staging.Owner, this) && outcome.TryBeginAdoption()
            && _admission.DeferOfflineFileAdoption(outcome.Staging.Ticket);
    }
}
