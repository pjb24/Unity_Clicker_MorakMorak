using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ProgressSaveStorageObserver
    {
        private const string DirectoryField = "storage.directory";
        private readonly IStoragePort _storage;
        private readonly IProgressSaveDocumentCodec _codec;
        private readonly ProgressSaveCompatibility _compatibility = new ProgressSaveCompatibility();

        public ProgressSaveStorageObserver(IStoragePort storage, IProgressSaveDocumentCodec codec)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        }

        public enum FileStatus
        {
            Absent,
            Valid,
            Corrupt,
            ReviewRequired,
            ForeignOwner,
            Unavailable,
            FeatureBlocked,
            Changed
        }

        public sealed class Evidence
        {
            public Evidence(ProgressSaveSource original, ProgressSaveEnvelope verifiedHistory = null)
            {
                Original = original ?? throw new ArgumentNullException(nameof(original));
                VerifiedHistory = verifiedHistory;
            }

            public ProgressSaveSource Original { get; }
            public ProgressSaveEnvelope VerifiedHistory { get; }
        }

        public sealed class ObservedFile
        {
            internal ObservedFile(StorageFileId file, FileStatus status, StorageFileRead read, FeatureDiagnostic diagnostic = null,
                ProgressSaveEnvelope original = null, ProgressSaveEnvelope candidate = null, FeatureDiagnostic pendingHeadBlock = null,
                Evidence validationEvidence = null, VerifiedProgressRestore verifiedRestore = null)
            {
                File = file;
                Status = status;
                Read = read;
                Diagnostic = diagnostic;
                Original = original;
                Candidate = candidate;
                PendingHeadBlock = pendingHeadBlock;
                ValidationEvidence = validationEvidence;
                VerifiedRestore = verifiedRestore;
            }

            public StorageFileId File { get; }
            public FileStatus Status { get; }
            public StorageFileRead Read { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public ProgressSaveEnvelope Original { get; }
            public ProgressSaveEnvelope Candidate { get; }
            public FeatureDiagnostic PendingHeadBlock { get; }
            internal Evidence ValidationEvidence { get; }
            internal VerifiedProgressRestore VerifiedRestore { get; }

            internal ObservedFile WithoutCandidate()
            {
                return Candidate == null ? this : new ObservedFile(File, Status, Read, Diagnostic, Original);
            }
        }

        public sealed class Observation
        {
            internal Observation(ProgressSaveStorageObserver observer, StorageOperation operation, ProgressSaveSource target, StorageDirectoryContents directory,
                List<ObservedFile> files, FeatureDiagnostic diagnostic, FeatureDiagnostic releaseDiagnostic)
            {
                Observer = observer;
                Operation = operation;
                Target = target;
                Directory = directory;
                Diagnostic = diagnostic ?? releaseDiagnostic;
                ReleaseDiagnostic = releaseDiagnostic;
                Files = (Diagnostic == null ? files : files.ConvertAll(file => file.WithoutCandidate())).AsReadOnly();
            }

            internal ProgressSaveStorageObserver Observer { get; }
            public StorageOperation Operation { get; }
            public ProgressSaveSource Target { get; }
            public StorageDirectoryContents Directory { get; }
            public IReadOnlyList<ObservedFile> Files { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public bool IsStable { get { return Diagnostic == null; } }
        }

        // The evidence resolver must supply independently established history when required.
        // T and Q are inspected as evidence; this operation never selects or publishes a file.
        public Observation Observe(StorageOperation operation, ProgressSaveSource target, bool localSaveServiceAvailable,
            Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> resolveEvidence,
            ProgressSaveValidationWork validationWork = null) =>
            Observe(operation, target, localSaveServiceAvailable, resolveEvidence, validationWork, ordinaryStartup: false);

        internal Observation ObserveStartup(StorageOperation operation, ProgressSaveSource target) =>
            Observe(operation, target, true, null, null, ordinaryStartup: true);

        private Observation Observe(StorageOperation operation, ProgressSaveSource target, bool localSaveServiceAvailable,
            Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> resolveEvidence,
            ProgressSaveValidationWork validationWork, bool ordinaryStartup)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            var files = new List<ObservedFile>();
            StorageDirectoryContents directory = null;
            FeatureDiagnostic diagnostic = CheckAdmission(operation.Owner, target, localSaveServiceAvailable);
            if (diagnostic != null)
            {
                return new Observation(this, operation, target, directory, files, diagnostic, null);
            }

            var lease = _storage.AcquireLease(operation);
            if (!lease.IsValid)
            {
                return new Observation(this, operation, target, directory, files, lease.Error, null);
            }

            StorageMutationResult release;
            try
            {
                var observed = ReferenceEquals(lease.Value.Operation, operation) ? _storage.Observe(operation)
                    : FeatureValidationResult<StorageDirectoryContents>.Failure(new FeatureDiagnostic("StorageLeaseMismatch", "storage.lease"));
                if (observed.IsValid)
                {
                    directory = observed.Value;
                    var work = validationWork ?? new ProgressSaveValidationWork();
                    var listedFiles = new HashSet<StorageFileId>(directory.Files);
                    foreach (var file in EnumerateRoles(directory))
                    {
                        var row = ReadFile(operation, file, listedFiles, directory, target, localSaveServiceAvailable, resolveEvidence, work, ordinaryStartup);
                        files.Add(row);
                        if (row.Status == FileStatus.Unavailable || row.Status == FileStatus.Changed)
                        {
                            diagnostic = diagnostic ?? row.Diagnostic;
                        }
                    }

                    diagnostic = diagnostic ?? CheckStable(operation, directory, files, ordinaryStartup ? work : null);
                }
                else
                {
                    diagnostic = observed.Error;
                }
            }
            finally
            {
                release = _storage.ReleaseLease(lease.Value);
            }

            return new Observation(this, operation, target, directory, files, diagnostic, release.Diagnostic);
        }

        // Confirm again immediately before selection when the earlier observation is reused.
        // This shares the original I/O budget. The caller owns the higher-level session admission.
        public FeatureDiagnostic Confirm(Observation observation)
        {
            if (observation == null) { throw new ArgumentNullException(nameof(observation)); }
            return Confirm(observation, observation.Operation);
        }

        internal FeatureDiagnostic Confirm(Observation observation, StorageOperation operation)
        {
            if (observation == null || !ReferenceEquals(observation.Observer, this))
            {
                throw new ArgumentException("A confirmation requires an observation made by this reader.", nameof(observation));
            }

            if (!observation.IsStable)
            {
                return observation.Diagnostic;
            }

            var ownerError = observation.Operation.Owner.CheckOwner(operation.Owner);
            if (ownerError != null) { return ownerError; }
            var lease = _storage.AcquireLease(operation);
            if (!lease.IsValid)
            {
                return lease.Error;
            }

            FeatureDiagnostic diagnostic;
            StorageMutationResult release;
            try
            {
                diagnostic = ReferenceEquals(lease.Value.Operation, operation)
                    ? CheckStable(operation, observation.Directory, observation.Files)
                    : new FeatureDiagnostic("StorageLeaseMismatch", "storage.lease");
            }
            finally
            {
                release = _storage.ReleaseLease(lease.Value);
            }

            return diagnostic ?? release.Diagnostic;
        }

        internal bool UsesStorage(IStoragePort storage) => ReferenceEquals(_storage, storage);

        internal FeatureDiagnostic ConfirmUnderLease(Observation observation, IStoragePort storage, StorageLease lease)
        {
            if (!ReferenceEquals(observation.Observer, this) || !ReferenceEquals(_storage, storage))
            {
                return new FeatureDiagnostic("StorageObservationMismatch", DirectoryField);
            }

            return observation.Diagnostic ?? lease.Operation.Owner.CheckOwner(observation.Operation.Owner)
                ?? CheckStable(lease.Operation, observation.Directory, observation.Files);
        }

        private ObservedFile ReadFile(StorageOperation operation, StorageFileId file, HashSet<StorageFileId> listedFiles, StorageDirectoryContents directory,
            ProgressSaveSource target, bool localSaveServiceAvailable,
            Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> resolveEvidence,
            ProgressSaveValidationWork work, bool ordinaryStartup)
        {
            var read = _storage.Read(operation, file);
            if (!read.IsValid)
            {
                var status = read.Error.Code == "StorageVersionChanged" ? FileStatus.Changed : FileStatus.Unavailable;
                return new ObservedFile(file, status, null, read.Error);
            }

            var raw = read.Value;
            if (raw.State.Exists != listedFiles.Contains(file))
            {
                return new ObservedFile(file, FileStatus.Changed, raw, Changed(file));
            }

            if (!raw.State.Exists)
            {
                return new ObservedFile(file, FileStatus.Absent, raw);
            }

            var decoded = _codec.ReadEnvelope(raw.CopyBytes(), operation.Owner, operation.Owner, work);
            if (!decoded.IsValid)
            {
                return Failed(file, raw, decoded.Error);
            }

            var evidence = ordinaryStartup ? ReadStartupEvidence(operation, file, raw, decoded.Value, directory, target, work)
                : resolveEvidence == null ? null : resolveEvidence(file, raw.State, decoded.Value);
            if (evidence == null || !evidence.IsValid)
            {
                var cause = evidence == null ? new FeatureDiagnostic("CompatibilityReviewRequired", "#/payload/provenance",
                    details: "OriginalSourceUnavailable") : evidence.Error;
                return new ObservedFile(file, IsBudgetFailure(cause.Code) ? FileStatus.Unavailable : FileStatus.ReviewRequired, raw, cause);
            }

            var originalCheck = _compatibility.EvaluateOriginal(decoded, operation.Owner, evidence.Value.Original, work);
            var original = ordinaryStartup && evidence.Value.VerifiedHistory == null
                ? ProgressSaveCompatibility.ValidateOrdinaryStartup(originalCheck, out var verifiedRestore)
                : _compatibility.ValidateRestore(originalCheck, evidence.Value.VerifiedHistory, out verifiedRestore);
            if (!original.IsValid)
            {
                return Failed(file, raw, original.Error);
            }

            var targetCheck = _compatibility.Evaluate(decoded, operation.Owner, evidence.Value.Original, target, localSaveServiceAvailable, work);
            if (targetCheck.Status != ProgressSaveCompatibility.Decision.ContinueValidation)
            {
                var status = IsBudgetFailure(targetCheck.Diagnostic.Code) ? FileStatus.Unavailable : FileStatus.ReviewRequired;
                if (targetCheck.Status == ProgressSaveCompatibility.Decision.FeatureBlocked)
                {
                    status = FileStatus.FeatureBlocked;
                }

                return new ObservedFile(file, status, raw, targetCheck.Diagnostic, original.Value);
            }

            bool candidateRole = file.Role == StorageFileRole.Current || file.Role == StorageFileRole.PreviousNormal;
            return new ObservedFile(file, FileStatus.Valid, raw, original: original.Value, candidate: candidateRole ? targetCheck.Candidate : null,
                pendingHeadBlock: candidateRole ? targetCheck.PendingHeadBlock : null, validationEvidence: evidence.Value,
                verifiedRestore: candidateRole ? verifiedRestore : null);
        }

        private FeatureValidationResult<Evidence> ReadStartupEvidence(StorageOperation operation, StorageFileId file, StorageFileRead raw,
            ProgressSaveEnvelope decoded, StorageDirectoryContents directory, ProgressSaveSource target, ProgressSaveValidationWork work)
        {
            if (ProgressSaveCompatibility.CheckRecordedSource(decoded, target) != null)
            {
                return FeatureValidationResult<Evidence>.Failure(new FeatureDiagnostic("CompatibilityReviewRequired", "#/payload/provenance",
                    details: "OriginalSourceUnavailable"));
            }

            // T and Q retain their evidence-only roles.
            if (file.Role != StorageFileRole.Current && file.Role != StorageFileRole.PreviousNormal)
            {
                return FeatureValidationResult<Evidence>.Success(new Evidence(target));
            }

            var entry = directory.PublicationEvidence.SingleOrDefault(row => row.Candidate.Version == raw.State.Version);
            if (entry == null)
            {
                return FeatureValidationResult<Evidence>.Success(new Evidence(target));
            }

            if (!(_storage is IProgressSavePublicationEvidence history))
            {
                return FeatureValidationResult<Evidence>.Failure(UnverifiedHistory("PublicationHistoryReaderUnavailable"));
            }

            var read = history.ReadPublicationEvidence(operation, entry);
            if (!read.IsValid) { return FeatureValidationResult<Evidence>.Failure(read.Error); }
            if (!read.Value.State.Exists || read.Value.State.Version != raw.State.Version || !raw.HasSameBytes(read.Value))
            {
                return FeatureValidationResult<Evidence>.Failure(UnverifiedHistory("PublishedSnapshotMismatch/" + file.Role));
            }

            var original = _codec.ReadEnvelope(read.Value.CopyBytes(), operation.Owner, operation.Owner, work);
            return original.IsValid ? FeatureValidationResult<Evidence>.Success(new Evidence(target, original.Value))
                : FeatureValidationResult<Evidence>.Failure(original.Error);
        }

        private static FeatureDiagnostic UnverifiedHistory(string details) =>
            new FeatureDiagnostic("CompatibilityReviewRequired", "#/payload/ledger", details: details);

        private FeatureDiagnostic CheckStable(StorageOperation operation, StorageDirectoryContents initial, IReadOnlyList<ObservedFile> files,
            ProgressSaveValidationWork startupWork = null)
        {
            if (initial.HasUnclassifiedEntries)
            {
                return new FeatureDiagnostic("StorageUnclassifiedEntries", DirectoryField);
            }

            if (initial.Files.Any(file => file.Role == StorageFileRole.RotationCopy))
            {
                return new FeatureDiagnostic("StorageRecoveryEvidenceHeld", DirectoryField);
            }

            foreach (var file in files)
            {
                var renewed = _storage.Read(operation, file.File);
                if (!renewed.IsValid)
                {
                    return renewed.Error;
                }

                StorageFileState before = file.Read.State;
                StorageFileState after = renewed.Value.State;
                if (before.Exists != after.Exists || before.Version != after.Version || !file.Read.HasSameBytes(renewed.Value))
                {
                    return Changed(file.File);
                }
            }

            var current = files.First(row => row.File.Equals(StorageFileId.Current));
            var previous = files.First(row => row.File.Equals(StorageFileId.PreviousNormal));
            var previousEnvelope = previous.Status == FileStatus.Valid ? previous.Original : null;
            var historyError = CheckPublicationHistory(operation, initial, current.Read, previous.Read, startupWork, previousEnvelope);
            if (historyError != null) { return historyError; }

            var final = _storage.Observe(operation);
            if (!final.IsValid)
            {
                return final.Error;
            }

            return final.Value.HasUnclassifiedEntries || !new HashSet<StorageFileId>(initial.Files).SetEquals(final.Value.Files)
                || !SamePublicationEvidence(initial, final.Value)
                ? new FeatureDiagnostic("StorageObservationChanged", DirectoryField) : null;
        }

        internal FeatureDiagnostic CheckPublicationHistory(StorageOperation operation, StorageDirectoryContents directory,
            StorageFileRead currentRead, StorageFileRead previousRead, ProgressSaveValidationWork startupWork = null,
            ProgressSaveEnvelope verifiedBackup = null)
        {
            var records = directory.PublicationEvidence;
            if (records.Count == 0) { return null; }
            if (!(_storage is IProgressSavePublicationEvidence history)) { return UnverifiedHistory("PublicationHistoryReaderUnavailable"); }
            string current = currentRead.State.Version;
            string previous = previousRead.State.Version;
            var previousRecord = records.SingleOrDefault(row => row.Candidate.Version == previous);
            foreach (var record in records)
            {
                var read = history.ReadPublicationEvidence(operation, record);
                if (!read.IsValid) { return read.Error; }
                if (!read.Value.State.Exists || read.Value.State.Version != record.Candidate.Version)
                {
                    return UnverifiedHistory("PublishedSnapshotMissingOrChanged");
                }

                bool matchesCurrent = record.Candidate.Version == current && record.Current.Version == previous;
                bool matchesPrevious = record.Candidate.Version == previous;
                if ((matchesCurrent && !currentRead.HasSameBytes(read.Value)) || (matchesPrevious && !previousRead.HasSameBytes(read.Value)))
                {
                    return UnverifiedHistory("PublishedSnapshotBytesDiffer");
                }
                bool rotatedOut = previousRecord != null && previousRecord.Current.Version == record.Candidate.Version;
                bool notApplied = record.Current.Version == current && record.Previous.Version == previous;
                if (!matchesCurrent && !matchesPrevious && !rotatedOut && !notApplied)
                {
                    return UnverifiedHistory("UnrelatedPublicationRecord");
                }
                if (startupWork != null && !matchesCurrent && !matchesPrevious)
                {
                    // At cold startup an unattached candidate is unresolved. A retained predecessor
                    // must belong to this slot and precede the independently validated backup.
                    if (!rotatedOut) { return UnverifiedHistory("UnconfirmedPublicationCandidate"); }
                    if (verifiedBackup == null) { return UnverifiedHistory("PublicationPredecessorBackupUnavailable"); }
                    var predecessor = _codec.ReadEnvelope(read.Value.CopyBytes(), operation.Owner, operation.Owner, startupWork);
                    if (!predecessor.IsValid) { return predecessor.Error; }
                    if (!ProgressSaveRecovery.IsImmediateSuccessor(verifiedBackup, predecessor.Value))
                    {
                        return UnverifiedHistory("PublicationPredecessorLineageMismatch");
                    }
                }
            }
            return null;
        }

        internal static bool SamePublicationEvidence(StorageDirectoryContents before, StorageDirectoryContents after) =>
            after.MatchesPublicationEvidence(before.PublicationEvidence);

        private static FeatureDiagnostic CheckAdmission(ProgressSaveKey owner, ProgressSaveSource target, bool serviceAvailable)
        {
            if (target == null)
            {
                return new FeatureDiagnostic("CompatibilityReviewRequired", "#/payload/provenance", details: "TargetSourceUnavailable");
            }

            return target.Definition.Configuration.Revision.GameId != owner.GameId
                ? new FeatureDiagnostic("SaveOwnerMismatch", "#/gameId") : ProgressSaveCompatibility.CheckLocalSave(target, serviceAvailable);
        }

        private static ObservedFile Failed(StorageFileId file, StorageFileRead raw, FeatureDiagnostic diagnostic)
        {
            string code = diagnostic.Code;
            FileStatus status;
            if (code == "SaveOwnerMismatch" || (code == "InvalidIdentifier" && (diagnostic.Field == "#/gameId" || diagnostic.Field == "#/slotId")))
            {
                status = FileStatus.ForeignOwner;
            }
            else if (IsBudgetFailure(code))
            {
                status = FileStatus.Unavailable;
            }
            else if (ProgressSaveCompatibility.RequiresReview(code))
            {
                status = FileStatus.ReviewRequired;
            }
            else
            {
                status = code == "FeatureUnavailable" || code == "MissingFeatureHandler" ? FileStatus.FeatureBlocked : FileStatus.Corrupt;
            }

            return new ObservedFile(file, status, raw, diagnostic);
        }

        private static bool IsBudgetFailure(string code)
        {
            return code == "SaveInputBudgetExceeded" || code == "SaveIoBudgetExceeded"
                || code == "SaveValidationBudgetExceeded" || code == "SaveHistoryBudgetExceeded";
        }

        private static IEnumerable<StorageFileId> EnumerateRoles(StorageDirectoryContents directory)
        {
            yield return StorageFileId.Current;
            yield return StorageFileId.PreviousNormal;
            foreach (var file in directory.Files)
            {
                if (file.Role == StorageFileRole.Temporary || file.Role == StorageFileRole.Quarantine)
                {
                    yield return file;
                }
            }
        }

        private static FeatureDiagnostic Changed(StorageFileId file)
        {
            return new FeatureDiagnostic("StorageObservationChanged", DirectoryField, details: file.Role.ToString());
        }
    }
}
