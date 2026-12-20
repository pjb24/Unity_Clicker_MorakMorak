using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        private const string CurrentField = "storage.current";
        private const string PreviousField = "storage.previousNormal";
        private const string DirectoryField = "storage.directory";

        public sealed class VerificationResult
        {
            internal VerificationResult(PublicationResult publication, PublicationStatus status, FeatureDiagnostic diagnostic,
                FeatureValidationResult<StorageFileRead> current = null, FeatureValidationResult<StorageFileRead> previous = null,
                FeatureValidationResult<StorageDirectoryContents> directory = null, ProgressSaveEnvelope verifiedCurrent = null,
                FeatureDiagnostic releaseDiagnostic = null, FeatureValidationResult<StorageFileRead> quarantine = null)
            {
                Publication = publication;
                Status = status;
                Diagnostic = diagnostic;
                Current = current;
                Previous = previous;
                Directory = directory;
                VerifiedCurrent = verifiedCurrent;
                ReleaseDiagnostic = releaseDiagnostic;
                Quarantine = quarantine;
            }

            public PublicationResult Publication { get; }
            public PublicationStatus Status { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureValidationResult<StorageFileRead> Current { get; }
            public FeatureValidationResult<StorageFileRead> Previous { get; }
            public FeatureValidationResult<StorageDirectoryContents> Directory { get; }
            public ProgressSaveEnvelope VerifiedCurrent { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public FeatureValidationResult<StorageFileRead> Quarantine { get; }
        }

        // Verify the file outcome for the original ticket. Live-session adoption is a separate decision.
        // The confirmed lease remains with the result for finalization. Unknown outcomes keep the key fenced.
        public VerificationResult VerifyPublication(PublicationResult publication)
        {
            if (publication == null)
            {
                throw new ArgumentNullException(nameof(publication));
            }

            var request = publication.Request;
            if (!ReferenceEquals(request.Staged.Prepared.Writer, this))
            {
                return new VerificationResult(publication, publication.Status,
                    new FeatureDiagnostic("StorageWritePreparationMismatch", PublicationField));
            }

            if (publication.Status != PublicationStatus.AwaitingVerification)
            {
                return new VerificationResult(publication, publication.Status, publication.Diagnostic,
                    releaseDiagnostic: publication.ReleaseDiagnostic);
            }

            if (!publication.TryBeginVerification())
            {
                return new VerificationResult(publication, publication.Status,
                    new FeatureDiagnostic("StoragePublicationVerificationAlreadyAttempted", PublicationField));
            }

            VerificationResult result = null;
            FeatureDiagnostic release = null;
            try
            {
                result = VerifyUnderLease(publication);
            }
            finally
            {
                if (result == null || result.Status != PublicationStatus.WriteConfirmed)
                {
                    release = ReleasePublicationLease(request.Lease);
                }
            }

            return release == null ? result : new VerificationResult(publication, result.Status, result.Diagnostic,
                result.Current, result.Previous, result.Directory, result.VerifiedCurrent, release, result.Quarantine);
        }

        private VerificationResult VerifyUnderLease(PublicationResult publication)
        {
            var request = publication.Request;
            var operation = request.Lease.Operation;
            var diagnostic = VerifyPublicationLease(request);
            if (diagnostic != null)
            {
                return new VerificationResult(publication, PublicationStatus.OutcomeUnknown, diagnostic);
            }

            var current = ReadVerificationEvidence(() => _storage.Read(operation, StorageFileId.Current), CurrentField);
            var previous = ReadVerificationEvidence(() => _storage.Read(operation, StorageFileId.PreviousNormal), PreviousField);
            var quarantineFile = request.Publication.Quarantine == null ? null : StorageFileId.Quarantine(operation.OperationId);
            var quarantine = quarantineFile == null ? null
                : ReadVerificationEvidence(() => _storage.Read(operation, quarantineFile), QuarantineField);
            var directory = ReadVerificationEvidence(() => _storage.Observe(operation), DirectoryField);
            var prepared = request.Staged.Prepared;
            var verifiedCurrent = ReadVerificationEvidence(() => VerifyCurrent(prepared, current), CurrentField);
            diagnostic = verifiedCurrent.Error ?? VerifyPrevious(prepared, previous)
                ?? (quarantine == null ? null : VerifyQuarantine(prepared, quarantine))
                ?? VerifyPublishedDirectory(request.Publication.Mode, directory, quarantineFile)
                ?? VerifyPublishedHistory(prepared, directory.Value) ?? VerifyPublicationLease(request);
            return new VerificationResult(publication,
                diagnostic == null ? PublicationStatus.WriteConfirmed : PublicationStatus.OutcomeUnknown,
                diagnostic, current, previous, directory, verifiedCurrent.Value, quarantine: quarantine);
        }

        private FeatureDiagnostic VerifyPublishedHistory(Prepared prepared, StorageDirectoryContents directory)
        {
            if (!prepared.Publication.RetainHistoryEvidence || !(_storage is IProgressSavePublicationEvidence history))
            {
                return null;
            }

            var entry = FindPublishedHistory(prepared.Publication, directory);
            if (entry != null)
            {
                var read = ReadVerificationEvidence(() => history.ReadPublicationEvidence(prepared.Lease.Operation, entry), "storage.publicationEvidence");
                if (!read.IsValid) { return read.Error; }
                if (read.Value.State.Exists && read.Value.State.Version == entry.Candidate.Version
                    && prepared.MatchesBytes(read.Value.CopyBytes())) { return null; }
            }

            return new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence");
        }

        private static StoragePublicationEvidence FindPublishedHistory(StoragePublishRequest request, StorageDirectoryContents directory) =>
            directory.PublicationEvidence.SingleOrDefault(entry => entry.Candidate.Version == request.Temporary.Version
                && entry.Current.Version == request.Current.Version && entry.Previous.Version == request.PreviousNormal.Version);

        private FeatureDiagnostic VerifyPublicationLease(ReadyToPublish request)
        {
            var lease = request.Lease;
            var operation = lease.Operation;
            if (!_publicationHolds.TryGetValue(operation.Owner.LogicalPath, out var held) || !ReferenceEquals(held, request))
            {
                return new FeatureDiagnostic("StoragePublicationTicketMismatch", PublicationField);
            }

            try
            {
                return _storage.CheckLease(lease);
            }
            catch (Exception error)
            {
                return new FeatureDiagnostic("StorageLeaseUnavailable", "storage.lease", details: error.GetType().Name);
            }
        }

        private static FeatureValidationResult<T> ReadVerificationEvidence<T>(Func<FeatureValidationResult<T>> read, string field) where T : class
        {
            try
            {
                return read() ?? FeatureValidationResult<T>.Failure(new FeatureDiagnostic("StoragePublicationReadbackFailed", field, details: "MissingPortResult"));
            }
            catch (Exception error)
            {
                return FeatureValidationResult<T>.Failure(new FeatureDiagnostic("StoragePublicationReadbackFailed", field, details: error.GetType().Name));
            }
        }

        private FeatureValidationResult<ProgressSaveEnvelope> VerifyCurrent(Prepared prepared, FeatureValidationResult<StorageFileRead> current)
        {
            if (!current.IsValid)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(current.Error);
            }

            byte[] bytes = current.Value.CopyBytes();
            if (!current.Value.State.Exists || current.Value.State.Version != prepared.Publication.Temporary.Version || !prepared.MatchesBytes(bytes))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("StoragePublishedCurrentMismatch", CurrentField));
            }

            return ValidateRereadCandidate(prepared, bytes, "StoragePublishedCandidateMismatch", CurrentField);
        }

        private static FeatureDiagnostic VerifyPrevious(Prepared prepared, FeatureValidationResult<StorageFileRead> previous)
        {
            if (!previous.IsValid)
            {
                return previous.Error;
            }

            var actual = previous.Value;
            if (prepared.Publication.Mode == StoragePublishMode.Create)
            {
                return actual.State.Exists ? new FeatureDiagnostic("StoragePublishedBackupMismatch", PreviousField) : null;
            }

            bool repair = prepared.Publication.Mode == StoragePublishMode.Repair;
            var original = repair ? prepared.RecoveryBackup : prepared.OriginalCurrent;
            var expected = repair ? prepared.Publication.PreviousNormal : prepared.Publication.Current;
            // Exact identity with the version validated in its original source preserves that validation.
            if (original == null || original.Status != FileStatus.Valid || original.Original == null)
            {
                return new FeatureDiagnostic("StorageOriginalCurrentUnverified", PreviousField);
            }

            return actual.State.Exists && actual.State.Version == expected.Version
                && actual.State.Version == original.Read.State.Version
                && actual.CopyBytes().SequenceEqual(original.Read.CopyBytes()) ? null : new FeatureDiagnostic("StoragePublishedBackupMismatch", PreviousField);
        }

        private static FeatureDiagnostic VerifyPublishedDirectory(StoragePublishMode mode, FeatureValidationResult<StorageDirectoryContents> directory,
            StorageFileId quarantine)
        {
            if (!directory.IsValid)
            {
                return directory.Error;
            }

            var actual = directory.Value;
            bool hasBackup = mode != StoragePublishMode.Create;
            int expectedCount = 1 + (hasBackup ? 1 : 0) + (quarantine == null ? 0 : 1);
            bool matches = !actual.HasUnclassifiedEntries && actual.Files.Count == expectedCount
                && actual.Files.Contains(StorageFileId.Current) && (!hasBackup || actual.Files.Contains(StorageFileId.PreviousNormal))
                && (quarantine == null || actual.Files.Contains(quarantine));
            return matches ? null : new FeatureDiagnostic("StoragePublishedDirectoryMismatch", DirectoryField);
        }
    }
}
