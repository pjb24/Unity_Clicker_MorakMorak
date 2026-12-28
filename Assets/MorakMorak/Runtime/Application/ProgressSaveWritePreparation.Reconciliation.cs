using System;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        public sealed class ReconciliationResult
        {
            internal ReconciliationResult(FinalizationResult original, ProgressSaveRecovery.Result recovery, PublicationStatus status)
            {
                Original = original;
                Recovery = recovery;
                Status = status;
            }

            public FinalizationResult Original { get; }
            public ProgressSaveRecovery.Result Recovery { get; }
            public PublicationStatus Status { get; }
        }

        // Reconcile only a clean, independently validated observation that matches all files
        // of the old or the published state for this exact ticket.
        public ReconciliationResult ReconcilePublication(FinalizationResult original, Observation observation,
            ProgressSaveSource currentTarget, bool localSaveServiceAvailable)
        {
            var result = InspectPublication(original, observation, currentTarget, localSaveServiceAvailable);
            return result.Recovery.Status != Decision.Held && !ReleaseReconciledPublication(original)
                ? ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublicationTicketMismatch", PublicationField)) : result;
        }

        internal ReconciliationResult InspectPublication(FinalizationResult original, Observation observation,
            ProgressSaveSource currentTarget, bool localSaveServiceAvailable, bool confirmationReleased = false)
        {
            if (original == null)
            {
                throw new ArgumentNullException(nameof(original));
            }

            if (observation == null)
            {
                throw new ArgumentNullException(nameof(observation));
            }

            var publication = original.Verification.Publication;
            var ready = publication.Request;
            bool ownsHold = _publicationHolds.TryGetValue(original.Owner.LogicalPath, out var held) && ReferenceEquals(held, ready);
            bool hadConfirmedRelease = confirmationReleased && original.Status != PublicationStatus.NotApplied && held == null;
            if (!observation.Observer.UsesStorage(_storage) || !ReferenceEquals(ready.Staged.Prepared.Writer._storage, _storage)
                || observation.Operation.OperationId == original.Ticket || original.Owner.CheckOwner(observation.Operation.Owner) != null
                || (!hadConfirmedRelease && (original.EvidenceState == EvidenceState.Clear || !ownsHold)))
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublicationTicketMismatch", PublicationField));
            }

            var diagnostic = CheckAdmission(observation, currentTarget, localSaveServiceAvailable, EvidenceState.Clear);
            if (diagnostic != null)
            {
                return ReconciliationHeld(original, observation, diagnostic);
            }
            if (ready.Publication.Mode == StoragePublishMode.Create && observation.Directory.PublicationEvidence.Count != 0)
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
            }

            var prepared = ready.Staged.Prepared;
            var current = observation.Files.SingleOrDefault(file => file.File.Equals(StorageFileId.Current));
            var backup = observation.Files.SingleOrDefault(file => file.File.Equals(StorageFileId.PreviousNormal));
            if (current == null || backup == null || observation.Files.Count != 2)
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
            }

            bool repair = ready.Publication.Mode == StoragePublishMode.Repair;
            if (repair && ready.Publication.Quarantine != null)
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StorageQuarantineMismatch", QuarantineField));
            }
            if (repair && !observation.Directory.MatchesPublicationEvidence(ready.Publication.ExpectedRepairHistory))
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence"));
            }

            bool published = original.Status != PublicationStatus.NotApplied
                && MatchesState(current, ready.Publication.Temporary) && prepared.MatchesBytes(current.Read.CopyBytes())
                && MatchesOriginal(backup, prepared.Observation, repair ? StorageFileId.PreviousNormal : StorageFileId.Current);
            bool unchanged = original.Status != PublicationStatus.WriteConfirmed && !confirmationReleased
                && MatchesOriginal(current, prepared.Observation, StorageFileId.Current)
                && MatchesOriginal(backup, prepared.Observation, StorageFileId.PreviousNormal);
            if (!published && !unchanged)
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublicationEvidenceMismatch", PublicationField));
            }

            if (published && publication.RequiresDirectorySync
                && (publication.PortResult.ObservedGuarantees & StorageGuarantees.DirectorySync) == 0)
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublicationGuaranteeUnverified", PublicationField));
            }

            if (published && ready.Publication.RetainHistoryEvidence
                && (!(_storage is IProgressSavePublicationEvidence) || FindPublishedHistory(ready.Publication, observation.Directory) == null
                    || !HasRetainedRotationHistory(ready.Publication, observation.Directory)))
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence"));
            }

            if (ready.Publication.Mode == StoragePublishMode.Rotate && (!published || !ready.Publication.RetainHistoryEvidence)
                && !SamePublicationEvidence(prepared.Observation.Directory, observation.Directory))
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.publicationEvidence"));
            }

            // Decide rechecks the file set, bytes and history under an observation lease before accepting the candidate.
            var recovery = new ProgressSaveRecovery().Decide(observation, currentTarget, localSaveServiceAvailable, EvidenceState.Clear);
            bool empty = unchanged && ready.Publication.Mode == StoragePublishMode.Create;
            if (recovery.Status != (empty ? Decision.NoData : Decision.ReadReady) || recovery.WriteBlock != null)
            {
                return ReconciliationHeld(original, observation, recovery.WriteBlock ?? new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField));
            }

            if (repair && published && ProgressSaveRestoreValidator.RequiresStartupHistory(prepared.Candidate.Payload.Ledger)
                && !ready.Publication.ExpectedRepairHistory.Any(entry => entry.Candidate.Version == ready.Publication.Temporary.Version
                    && entry.Current.Version == ready.Publication.PreviousNormal.Version))
            {
                return ReconciliationHeld(original, observation, new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence"));
            }

            return new ReconciliationResult(original, recovery, published ? PublicationStatus.WriteConfirmed : PublicationStatus.NotApplied);
        }

        internal bool ReleaseReconciledPublication(FinalizationResult original, bool confirmationReleased = false) =>
            confirmationReleased ? !_publicationHolds.ContainsKey(original.Owner.LogicalPath)
                : RemovePublicationHold(original.Verification.Publication.Request);

        private static bool MatchesOriginal(ObservedFile observed, Observation original, StorageFileId originalRole)
        {
            var originalFile = original.Files.FirstOrDefault(file => file.File.Equals(originalRole));
            if (originalFile == null || originalFile.Read == null)
            {
                return false;
            }

            var expected = originalFile.Read;
            return MatchesState(observed, expected.State) && observed.Read.HasSameBytes(expected);
        }

        private static bool MatchesState(ObservedFile observed, StorageFileState expected)
        {
            return observed.Status == (expected.Exists ? FileStatus.Valid : FileStatus.Absent)
                && observed.Read.State.Exists == expected.Exists && observed.Read.State.Version == expected.Version;
        }

        private static ReconciliationResult ReconciliationHeld(FinalizationResult original, Observation observation, FeatureDiagnostic diagnostic)
        {
            return new ReconciliationResult(original, new ProgressSaveRecovery.Result(Decision.Held, observation, diagnostic: diagnostic), original.Status);
        }
    }
}
