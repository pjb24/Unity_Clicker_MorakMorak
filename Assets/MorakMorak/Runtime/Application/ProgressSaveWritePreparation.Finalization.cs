using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        public sealed class FinalizationResult
        {
            internal FinalizationResult(VerificationResult verification, EvidenceState evidenceState, FeatureDiagnostic releaseDiagnostic)
            {
                Verification = verification;
                EvidenceState = evidenceState;
                ReleaseDiagnostic = releaseDiagnostic;
            }

            public VerificationResult Verification { get; }
            public StorageOperation Operation => Verification.Publication.Request.Lease.Operation;
            public ProgressSaveKey Owner => Operation.Owner;
            public Guid Ticket => Operation.OperationId;
            public PublicationStatus Status => Verification.Status;
            public FeatureDiagnostic Diagnostic => Verification.Diagnostic;
            public StorageMutationResult Cleanup => Verification.Publication.Cleanup;
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public EvidenceState EvidenceState { get; }
        }

        // Finalize the original file outcome independently of cleanup and lease-release results.
        public FinalizationResult FinalizePublication(VerificationResult verification)
        {
            if (verification == null)
            {
                throw new ArgumentNullException(nameof(verification));
            }

            var publication = verification.Publication;
            var ready = publication.Request;
            if (!ReferenceEquals(ready.Staged.Prepared.Writer, this) || verification.Status == PublicationStatus.AwaitingVerification)
            {
                throw new ArgumentException("Finalization requires a terminal outcome from this writer.", nameof(verification));
            }

            lock (publication.FinalizationGate)
            {
                if (publication.Finalization != null)
                {
                    return publication.Finalization;
                }

                var release = verification.ReleaseDiagnostic;
                if (verification.Status == PublicationStatus.WriteConfirmed)
                {
                    release = ReleasePublicationLease(ready.Lease);
                    if (release == null)
                    {
                        RemovePublicationHold(ready);
                    }
                }

                var evidence = EvidenceState.Clear;
                if (verification.Status == PublicationStatus.OutcomeUnknown)
                {
                    evidence = EvidenceState.PublicationOutcomeUnknown;
                }
                else if (release != null || (publication.Cleanup != null && publication.Cleanup.Status != StorageMutationStatus.Applied))
                {
                    evidence = EvidenceState.UnresolvedEvidence;
                }

                publication.Finalization = new FinalizationResult(verification, evidence, release);
                return publication.Finalization;
            }
        }

        private StorageMutationResult CleanupRejectedPublication(ReadyToPublish ready)
        {
            if (ready.Publication.Mode == StoragePublishMode.Repair)
            {
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageRepairEvidenceHeld", DirectoryField));
            }

            try
            {
                var staged = ready.Staged;
                var diagnostic = CheckStagedOwnership(staged)
                    ?? CheckPublicationFiles(staged, new Dictionary<StorageFileId, StorageFileRead>(), out _)
                    ?? CheckStagedOwnership(staged);
                return diagnostic == null ? _storage.RemoveTemporary(ready.Lease, ready.Publication.Temporary)
                    ?? StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StorageTemporaryCleanupFailed", TemporaryField, details: "MissingPortResult"))
                    : StorageMutationResult.NotApplied(diagnostic);
            }
            catch (Exception error)
            {
                return StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StorageTemporaryCleanupFailed", TemporaryField,
                    details: error.GetType().Name));
            }
        }

        internal FeatureDiagnostic ReleasePublicationLease(StorageLease lease)
        {
            try
            {
                var release = _storage.ReleaseLease(lease);
                if (release != null && release.Status == StorageMutationStatus.Applied) { return null; }
                return (release == null ? null : release.Diagnostic) ?? new FeatureDiagnostic("StorageLeaseReleaseFailed", "storage.lease");
            }
            catch (Exception error)
            {
                return new FeatureDiagnostic("StorageLeaseReleaseFailed", "storage.lease", details: error.GetType().Name);
            }
        }

        private bool RemovePublicationHold(ReadyToPublish ready)
        {
            var entry = new KeyValuePair<string, ReadyToPublish>(ready.Lease.Operation.Owner.LogicalPath, ready);
            // Conditional removal prevents late recovery of an old ticket from clearing a newer hold.
            return ((ICollection<KeyValuePair<string, ReadyToPublish>>)_publicationHolds).Remove(entry);
        }
    }
}
