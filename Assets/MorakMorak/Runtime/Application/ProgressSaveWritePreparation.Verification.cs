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

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            if (AndroidSaveVerification.IsSelected(request.Publication, AndroidSaveVerification.BeforeW6))
            {
                AndroidSaveVerification.StopAt(request.Publication, AndroidSaveVerification.BeforeW6,
                    $"result={publication.PortResult.Status} observedGuarantees={publication.PortResult.ObservedGuarantees} w6=not-entered");
            }
#endif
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
            var mode = request.Publication.Mode;
            var verifiedCurrent = ReadVerificationEvidence(() => VerifyCurrent(prepared, current), CurrentField);
            diagnostic = verifiedCurrent.Error ?? VerifyPrevious(prepared, previous)
                ?? (quarantine == null ? null : VerifyQuarantine(prepared, quarantine))
                ?? VerifyPublishedDirectory(mode, directory, quarantineFile)
                ?? VerifyPublishedHistory(prepared, directory.Value);
            if (diagnostic == null)
            {
                var initial = directory.Value;
                if (mode == StoragePublishMode.Rotate)
                {
                    // Check the retained bytes before the last file reads and inventory check.
                    diagnostic = VerifyPublishedHistory(prepared, initial);
                }

                // Candidate validation can take time. Recheck the published files and directory before confirming.
                if (diagnostic == null)
                {
                    current = ReadVerificationEvidence(() => _storage.Read(operation, StorageFileId.Current), CurrentField);
                    diagnostic = CheckPublishedCurrent(prepared, current, out _);
                }
                if (diagnostic == null && mode != StoragePublishMode.Create)
                {
                    previous = ReadVerificationEvidence(() => _storage.Read(operation, StorageFileId.PreviousNormal), PreviousField);
                    diagnostic = VerifyPrevious(prepared, previous);
                }
                if (diagnostic == null && quarantineFile != null)
                {
                    quarantine = ReadVerificationEvidence(() => _storage.Read(operation, quarantineFile), QuarantineField);
                    diagnostic = VerifyQuarantine(prepared, quarantine);
                }
                if (diagnostic == null && mode == StoragePublishMode.Repair)
                {
                    // Check retained bytes before the final enumeration so late residual files remain visible.
                    diagnostic = VerifyPublishedHistory(prepared, initial);
                }
                if (diagnostic == null)
                {
                    directory = ReadVerificationEvidence(() => _storage.Observe(operation), DirectoryField);
                    diagnostic = VerifyPublishedDirectory(mode, directory, quarantineFile);
                    if (diagnostic == null && !SamePublicationEvidence(initial, directory.Value))
                    {
                        diagnostic = new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence");
                    }
                }
            }

            diagnostic = diagnostic ?? VerifyPublicationLease(request);
            return new VerificationResult(publication,
                diagnostic == null ? PublicationStatus.WriteConfirmed : PublicationStatus.OutcomeUnknown,
                diagnostic, current, previous, directory, diagnostic == null ? verifiedCurrent.Value : null, quarantine: quarantine);
        }

        private FeatureDiagnostic VerifyPublishedHistory(Prepared prepared, StorageDirectoryContents directory)
        {
            if (prepared.Publication.Mode == StoragePublishMode.Repair)
            {
                return VerifyRetainedRepairHistory(prepared, directory);
            }

            if (!prepared.Publication.RetainHistoryEvidence)
            {
                return null;
            }

            var publication = prepared.Publication;
            if (!HasRetainedRotationHistory(publication, directory))
            {
                return new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence");
            }

            var entry = FindPublishedHistory(publication, directory);
            if (entry != null && _storage is IProgressSavePublicationEvidence history)
            {
                var read = ReadVerificationEvidence(() => history.ReadPublicationEvidence(prepared.Lease.Operation, entry), "storage.publicationEvidence");
                if (!read.IsValid) { return read.Error; }
                if (read.Value.State.Exists && read.Value.State.Version == entry.Candidate.Version
                    && prepared.MatchesBytes(read.Value.CopyBytes())) { return null; }
            }

            return new FeatureDiagnostic("StoragePublishedHistoryMismatch", "storage.publicationEvidence");
        }

        private static bool HasRetainedRotationHistory(StoragePublishRequest request, StorageDirectoryContents directory)
        {
            var expected = request.ExpectedRotationHistory;
            return expected == null || expected.Where(record => record.Candidate.Version == request.Current.Version
                || record.Candidate.Version == request.PreviousNormal.Version).All(record => directory.PublicationEvidence.Any(published =>
                    published.Candidate.Version == record.Candidate.Version && published.Current.Version == record.Current.Version
                    && published.Previous.Version == record.Previous.Version));
        }

        private FeatureDiagnostic VerifyRetainedRepairHistory(Prepared prepared, StorageDirectoryContents directory)
        {
            const string Field = "storage.publicationEvidence";
            var mismatch = new FeatureDiagnostic("StoragePublishedHistoryMismatch", Field);
            var expected = prepared.Publication.ExpectedRepairHistory;
            if (!directory.MatchesPublicationEvidence(expected)) { return mismatch; }
            if (expected.Count == 0) { return null; }
            if (!(_storage is IProgressSavePublicationEvidence history)) { return mismatch; }

            foreach (var entry in expected)
            {
                var observed = ReadVerificationEvidence(() => history.ReadPublicationEvidence(prepared.Lease.Operation, entry), Field);
                if (!observed.IsValid) { return observed.Error; }
                var read = observed.Value;
                if (!read.State.Exists || read.State.Version != entry.Candidate.Version) { return mismatch; }
                if ((read.State.Version == prepared.Publication.PreviousNormal.Version && !read.HasSameBytes(prepared.RecoveryBackup.Read))
                    || (read.State.Version == prepared.Publication.Temporary.Version && !prepared.MatchesBytes(read.CopyBytes())))
                {
                    return mismatch;
                }
            }

            return null;
        }

        private static StoragePublicationEvidence FindPublishedHistory(StoragePublishRequest request, StorageDirectoryContents directory)
        {
            var expected = request.ExpectedPublicationEvidence;
            var candidates = directory.PublicationEvidence.Where(entry => entry.Candidate.Version == expected.Candidate.Version).Take(2).ToArray();
            return candidates.Length == 1 && candidates[0].Current.Version == expected.Current.Version
                && candidates[0].Previous.Version == expected.Previous.Version ? candidates[0] : null;
        }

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
            var diagnostic = CheckPublishedCurrent(prepared, current, out byte[] bytes);
            return diagnostic == null ? ValidateRereadCandidate(prepared, bytes, "StoragePublishedCandidateMismatch", CurrentField)
                : FeatureValidationResult<ProgressSaveEnvelope>.Failure(diagnostic);
        }

        private static FeatureDiagnostic CheckPublishedCurrent(Prepared prepared, FeatureValidationResult<StorageFileRead> current, out byte[] bytes)
        {
            bytes = null;
            if (!current.IsValid)
            {
                return current.Error;
            }

            bytes = current.Value.CopyBytes();
            if (!current.Value.State.Exists || current.Value.State.Version != prepared.Publication.Temporary.Version || !prepared.MatchesBytes(bytes))
            {
                return new FeatureDiagnostic("StoragePublishedCurrentMismatch", CurrentField);
            }

            return null;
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
                && actual.HasSameBytes(original.Read) ? null : new FeatureDiagnostic("StoragePublishedBackupMismatch", PreviousField);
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
                && (quarantine == null || actual.Files.Contains(quarantine))
                && (mode != StoragePublishMode.Create || actual.PublicationEvidence.Count == 0);
            return matches ? null : new FeatureDiagnostic("StoragePublishedDirectoryMismatch", DirectoryField);
        }
    }
}
