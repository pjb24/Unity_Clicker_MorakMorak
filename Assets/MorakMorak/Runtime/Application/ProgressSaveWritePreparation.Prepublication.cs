using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class ProgressSaveWritePreparation
    {
        public sealed class WriteContext
        {
            public WriteContext(object sessionIdentity, ProgressSaveKey owner, ProgressSaveSource target, bool localSaveServiceAvailable,
                ProgressSaveRecovery.EvidenceState evidenceState)
            {
                SessionIdentity = sessionIdentity ?? throw new ArgumentNullException(nameof(sessionIdentity));
                Owner = owner ?? throw new ArgumentNullException(nameof(owner));
                Target = target ?? throw new ArgumentNullException(nameof(target));
                LocalSaveServiceAvailable = localSaveServiceAvailable;
                EvidenceState = evidenceState;
            }

            public object SessionIdentity { get; }
            public ProgressSaveKey Owner { get; }
            public ProgressSaveSource Target { get; }
            public bool LocalSaveServiceAvailable { get; }
            public ProgressSaveRecovery.EvidenceState EvidenceState { get; }
        }

        public sealed class ReadyToPublish
        {
            private int _dispatchStarted;

            internal ReadyToPublish(Staged staged, Func<StorageOperation, WriteContext> getCurrentContext)
            {
                Staged = staged;
                GetCurrentContext = getCurrentContext;
            }

            internal Func<StorageOperation, WriteContext> GetCurrentContext { get; }
            public Staged Staged { get; }
            public StorageLease Lease => Staged.Prepared.Lease;
            public StoragePublishRequest Publication => Staged.Prepared.Publication;
            internal bool TryBeginDispatch() => Interlocked.Exchange(ref _dispatchStarted, 1) == 0;
        }

        public sealed class PrepublicationResult
        {
            internal PrepublicationResult(ReadyToPublish ready, Dictionary<StorageFileId, StorageFileRead> files,
                StorageDirectoryContents directory, FeatureDiagnostic diagnostic, FeatureDiagnostic releaseDiagnostic = null)
            {
                Ready = ready;
                Files = new ReadOnlyDictionary<StorageFileId, StorageFileRead>(files);
                Directory = directory;
                Diagnostic = diagnostic;
                ReleaseDiagnostic = releaseDiagnostic;
            }

            public ReadyToPublish Ready { get; }
            public IReadOnlyDictionary<StorageFileId, StorageFileRead> Files { get; }
            public StorageDirectoryContents Directory { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
        }

        // Use the current write-lane context before and after the disk checks. A successful
        // handoff retains the lease for immediate dispatch, which rechecks the expectations at the port.
        public PrepublicationResult ConfirmForPublication(Staged staged, Func<StorageOperation, WriteContext> getCurrentContext)
        {
            if (staged == null)
            {
                throw new ArgumentNullException(nameof(staged));
            }

            if (getCurrentContext == null)
            {
                throw new ArgumentNullException(nameof(getCurrentContext));
            }

            var files = new Dictionary<StorageFileId, StorageFileRead>();
            var prepared = staged.Prepared;
            if (!ReferenceEquals(prepared.Writer, this))
            {
                return new PrepublicationResult(null, files, null, new FeatureDiagnostic("StorageWritePreparationMismatch", "storage.publish"));
            }

            if (!staged.TryBeginPublicationCheck())
            {
                return new PrepublicationResult(null, files, null, new FeatureDiagnostic("StoragePublicationAlreadyChecked", "storage.publish"));
            }

#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            AndroidSaveVerification.StopAt(prepared.Publication, AndroidSaveVerification.BeforeW4, "verified=staged-candidate w5=not-entered");
#endif
            ReadyToPublish ready = null;
            StorageDirectoryContents directory = null;
            FeatureDiagnostic diagnostic = null;
            FeatureDiagnostic release = null;
            try
            {
                diagnostic = CheckCurrentContext(prepared, getCurrentContext) ?? CheckStagedOwnership(staged)
                    ?? CheckPublicationFiles(staged, files, out directory) ?? CheckStagedOwnership(staged)
                    ?? CheckCurrentContext(prepared, getCurrentContext);
                if (diagnostic == null)
                {
                    ready = new ReadyToPublish(staged, getCurrentContext);
                }
            }
            finally
            {
                if (ready == null)
                {
                    release = ReleasePublicationLease(prepared.Lease);
                }
            }

            return new PrepublicationResult(ready, files, directory, diagnostic, release);
        }

        private FeatureDiagnostic CheckCurrentContext(Prepared prepared, Func<StorageOperation, WriteContext> getCurrentContext)
        {
            var operation = prepared.Lease.Operation;
            var current = getCurrentContext(operation);
            if (current == null || !ReferenceEquals(prepared.SessionIdentity, current.SessionIdentity))
            {
                return new FeatureDiagnostic("StorageWriteSessionChanged", "storage.publish");
            }

            return operation.Owner.CheckOwner(current.Owner)
                ?? CheckPublicationHold(operation.Owner)
                ?? CheckTicket(operation, prepared.IsActiveTicket)
                ?? ProgressSaveRecovery.CheckAdmission(prepared.Observation, current.Target, current.LocalSaveServiceAvailable, current.EvidenceState);
        }

        private FeatureDiagnostic CheckStagedOwnership(Staged staged)
        {
            var prepared = staged.Prepared;
            var expected = prepared.Publication.Temporary;
            if (!staged.File.Equals(StorageFileId.Temporary(prepared.Lease.Operation.OperationId))
                || !staged.VerifiedRead.State.Exists || staged.VerifiedRead.State.Version != expected.Version)
            {
                return new FeatureDiagnostic("StorageTemporaryOwnershipUnverified", TemporaryField);
            }

            return _storage.CheckTemporaryOwnership(prepared.Lease, expected);
        }

        private FeatureDiagnostic CheckPublicationFiles(Staged staged, Dictionary<StorageFileId, StorageFileRead> files,
            out StorageDirectoryContents directory)
        {
            directory = null;
            var prepared = staged.Prepared;
            var operation = prepared.Lease.Operation;
            var expected = prepared.Publication;
            var diagnostic = CheckPublicationFile(operation, files, StorageFileId.Current, expected.Current, "storage.current")
                ?? CheckPublicationFile(operation, files, StorageFileId.PreviousNormal, expected.PreviousNormal, "storage.previousNormal")
                ?? CheckPublicationFile(operation, files, staged.File, expected.Temporary, TemporaryField);
            if (diagnostic != null)
            {
                return diagnostic;
            }

            if (!prepared.MatchesBytes(files[staged.File].CopyBytes()))
            {
                return new FeatureDiagnostic("StorageTemporaryVersionMismatch", TemporaryField);
            }

            if (expected.RetainHistoryEvidence)
            {
                foreach (var original in prepared.Observation.Files)
                {
                    if (!files[original.File].HasSameBytes(original.Read))
                    {
                        return new FeatureDiagnostic("StorageVersionChanged",
                            original.File.Equals(StorageFileId.Current) ? CurrentField : PreviousField);
                    }
                }
            }

            if (expected.Quarantine != null)
            {
                var quarantine = StorageFileId.Quarantine(operation.OperationId);
                diagnostic = CheckPublicationFile(operation, files, quarantine, expected.Quarantine, QuarantineField)
                    ?? VerifyQuarantine(prepared, FeatureValidationResult<StorageFileRead>.Success(files[quarantine]));
                if (diagnostic != null)
                {
                    return diagnostic;
                }
            }

            var observed = _storage.Observe(operation);
            if (!observed.IsValid)
            {
                return observed.Error;
            }

            directory = observed.Value;
            if (expected.Mode == StoragePublishMode.Create && directory.PublicationEvidence.Count != 0)
            {
                return new FeatureDiagnostic("StorageRecoveryEvidenceHeld", "storage.directory");
            }
            if (expected.Mode == StoragePublishMode.Rotate
                && !ProgressSaveStorageObserver.SamePublicationEvidence(prepared.Observation.Directory, directory))
            {
                return new FeatureDiagnostic("StorageObservationChanged", "storage.publicationEvidence");
            }

            var present = new HashSet<StorageFileId>();
            foreach (var file in files)
            {
                if (file.Value.State.Exists)
                {
                    present.Add(file.Key);
                }
            }

            if (directory.HasUnclassifiedEntries || !present.SetEquals(directory.Files))
            {
                return new FeatureDiagnostic("StorageObservationChanged", "storage.directory");
            }

            return expected.Mode == StoragePublishMode.Repair ? CheckRepairPublicationFiles(prepared, files, directory) : null;
        }

        private FeatureDiagnostic CheckRepairPublicationFiles(Prepared prepared, Dictionary<StorageFileId, StorageFileRead> files,
            StorageDirectoryContents directory)
        {
            var current = files[StorageFileId.Current];
            var previous = files[StorageFileId.PreviousNormal];
            if (!current.HasSameBytes(prepared.DamagedCurrent ?? StorageFileRead.Absent))
            {
                return new FeatureDiagnostic("StorageVersionChanged", CurrentField);
            }
            if (!previous.HasSameBytes(prepared.RecoveryBackup.Read))
            {
                return new FeatureDiagnostic("StorageVersionChanged", PreviousField);
            }
            if (!directory.MatchesPublicationEvidence(prepared.Publication.ExpectedRepairHistory))
            {
                return new FeatureDiagnostic("StorageObservationChanged", "storage.publicationEvidence");
            }

            var operation = prepared.Lease.Operation;
            return prepared.Observation.Observer.CheckPublicationHistory(operation, directory, current, previous)
                ?? operation.Budget.CheckRemaining(0, 0, current.Length + 3L * (prepared.Length + previous.Length + current.Length));
        }

        private FeatureDiagnostic CheckPublicationFile(StorageOperation operation, Dictionary<StorageFileId, StorageFileRead> files,
            StorageFileId file, StorageFileState expected, string field)
        {
            var observed = _storage.Read(operation, file);
            if (!observed.IsValid)
            {
                return observed.Error;
            }

            var actual = observed.Value;
            files.Add(file, actual);
            return actual.State.Exists != expected.Exists || actual.State.Version != expected.Version
                ? new FeatureDiagnostic("StorageVersionChanged", field) : null;
        }
    }
}
