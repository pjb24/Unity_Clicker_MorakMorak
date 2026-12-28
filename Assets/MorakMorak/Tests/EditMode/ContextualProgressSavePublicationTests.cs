using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ContextualProgressSavePublicationTests
    {
        private const string RootPrefix = "MorakMorak-Contextual-Publish-";
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";
        private static readonly byte[] Candidate = { 10, 11 };
        private static readonly byte[] Original = { 20, 21 };
        private string _root;
        private StorageOperation _operation;
        private StorageLease _lease;
        private ProgressSaveFileStore _store;
        private ContextualDouble _backend;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), RootPrefix + Guid.NewGuid().ToString("N"));
            _operation = new StorageOperation(Owner("slot-0001"), Guid.NewGuid());
            _backend = new ContextualDouble();
        }

        [TearDown]
        public void TearDown()
        {
            if (_lease != null)
            {
                Assert.That(_store.ReleaseLease(_lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
            }
            if (Directory.Exists(_root))
            {
                string fullPath = Path.GetFullPath(_root);
                Assert.That(Path.GetDirectoryName(fullPath), Is.EqualTo(Path.GetFullPath(Path.GetTempPath())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)).IgnoreCase);
                Assert.That(Path.GetFileName(fullPath), Does.StartWith(RootPrefix));
                Directory.Delete(fullPath, recursive: true);
            }
        }

        [TestCase("different-instance", "StorageLeaseMismatch")]
        [TestCase("different-owner", "StorageLeaseMismatch")]
        [TestCase("unbound", "StorageLeaseMismatch")]
        [TestCase("released", "StorageLeaseNotOwned")]
        [TestCase("foreign-store", "StorageLeaseNotOwned")]
        public void Publish_LeaseOrOperationMismatch_StopsBeforeCapabilityAndMutation(string fault, string expectedCode)
        {
            Start(ContextualStore());
            var temporary = Stage();
            var operation = _operation;
            var targetStore = _store;
            var lease = _lease;
            switch (fault)
            {
                case "different-instance":
                    operation = new StorageOperation(_operation.Owner, _operation.OperationId);
                    break;
                case "different-owner":
                    operation = new StorageOperation(Owner("slot-0002"), _operation.OperationId);
                    break;
                case "released":
                    Assert.That(_store.ReleaseLease(lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
                    _lease = null;
                    break;
                case "foreign-store":
                    targetStore = ContextualStore();
                    break;
            }
            var request = fault == "unbound"
                ? new StoragePublishRequest(StoragePublishMode.Create, StorageFileState.Absent, StorageFileState.Absent, temporary)
                : CreateRequest(operation, temporary);

            var result = targetStore.Publish(lease, request);

            AssertRejected(result, expectedCode);
            Assert.That(_backend.CapabilityCalls, Is.Zero);
            Assert.That(_backend.PublishCalls, Is.Zero);
        }

        [TestCase("changed-temporary", "StorageVersionChanged", 1)]
        [TestCase("directory-as-temporary", "StoragePathRejected", 0)]
        [TestCase("foreign-temporary", "StorageObservationChanged", 0)]
        [TestCase("unclassified", "StorageUnclassifiedEntries", 0)]
        [TestCase("entry-added-by-probe", "StorageUnclassifiedEntries", 1)]
        public void Publish_InvalidFileInventory_SkipsMutation(string fault, string code, int capabilityCalls)
        {
            Start(ContextualStore());
            var request = CreateRequest(_operation, Stage());
            switch (fault)
            {
                case "changed-temporary":
                    File.WriteAllBytes(TemporaryPath, Original);
                    break;
                case "directory-as-temporary":
                    File.Delete(TemporaryPath);
                    Directory.CreateDirectory(TemporaryPath);
                    break;
                case "foreign-temporary":
                    File.WriteAllBytes(Path.Combine(Slot, TemporaryName(Guid.NewGuid())), Original);
                    break;
                case "unclassified":
                    File.WriteAllBytes(Path.Combine(Slot, "foreign.dat"), Original);
                    break;
                default:
                    _backend.OnCapabilities = () => File.WriteAllBytes(Path.Combine(Slot, "late.dat"), Original);
                    break;
            }

            var result = _store.Publish(_lease, request);

            AssertRejected(result, code);
            Assert.That(_backend.CapabilityCalls, Is.EqualTo(capabilityCalls));
            Assert.That(_backend.PublishCalls, Is.Zero);
            Assert.That(File.Exists(Path.Combine(Slot, Current)), Is.False);
        }

        [Test]
        public void Publish_ReentrantCalls_AreRejectedWhileKnownRejectionAllowsCheckedCleanup()
        {
            Start(ContextualStore());
            var request = CreateRequest(_operation, Stage());
            StorageMutationResult reentrantRelease = null;
            StorageMutationResult reentrantRemove = null;
            var rejection = StorageMutationResult.NotApplied(new FeatureDiagnostic("InjectedConflict", "storage.publish"));
            _backend.OnPublish = () =>
            {
                reentrantRelease = _store.ReleaseLease(_lease);
                reentrantRemove = _store.RemoveTemporary(_lease, request.Temporary);
                return rejection;
            };

            var result = _store.Publish(_lease, request);

            Assert.That(result, Is.SameAs(rejection));
            Assert.That(_backend.Context.Operation, Is.SameAs(_operation));
            Assert.That(_backend.Context.OwnerDirectory, Is.EqualTo(Slot));
            Assert.That(_backend.Context.TemporaryName, Is.EqualTo(Path.GetFileName(TemporaryPath)));
            AssertRejected(reentrantRelease, "StorageLeaseUnavailable");
            AssertRejected(reentrantRemove, "StorageLeaseUnavailable");
            Assert.That(reentrantRelease.Diagnostic.Details, Is.EqualTo("PublicationInProgress"));
            Assert.That(reentrantRemove.Diagnostic.Details, Is.EqualTo("PublicationInProgress"));
            Assert.That(_store.RemoveTemporary(_lease, request.Temporary).Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(File.Exists(TemporaryPath), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_UncertainResult_LeavesTemporaryForRecovery(bool knownPartial)
        {
            Start(ContextualStore());
            var request = CreateRequest(_operation, Stage());
            var diagnostic = new FeatureDiagnostic("InjectedUncertain", "storage.publish");
            var expected = knownPartial ? StorageMutationResult.PartiallyApplied(diagnostic) : StorageMutationResult.OutcomeUnknown(diagnostic);
            _backend.OnPublish = () => expected;

            var result = _store.Publish(_lease, request);

            Assert.That(result, Is.SameAs(expected));
            AssertRejected(_store.RemoveTemporary(_lease, request.Temporary), "StorageTemporaryOwnershipUnverified");
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(TemporaryPath));
        }

        [Test]
        public void Publish_ContextualCreateCapabilityAloneDoesNotDispatchMissingCurrentRepair()
        {
            Start(ContextualStore());
            string backupPath = Path.Combine(Slot, Backup);
            File.WriteAllBytes(backupPath, Original);
            var request = new StoragePublishRequest(_operation, StoragePublishMode.Repair, StorageFileState.Absent,
                ReadState(StorageFileId.PreviousNormal), Stage());

            Assert.That(_store.GetCapabilities(_operation.Owner) & StorageGuarantees.AtomicCreate, Is.EqualTo(StorageGuarantees.AtomicCreate));
            Assert.That(_store.GetRepairCapabilities(_operation.Owner, hasCurrent: false) & StorageGuarantees.AtomicCreate,
                Is.EqualTo(StorageGuarantees.None));
            var result = _store.Publish(_lease, request);

            AssertRejected(result, "StorageCapabilityUnavailable");
            Assert.That(_backend.PublishCalls, Is.Zero);
            Assert.That(File.Exists(Path.Combine(Slot, Current)), Is.False);
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(backupPath));
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(TemporaryPath));
        }

        [TestCase(StoragePublishMode.Create, StorageGuarantees.AtomicCreate)]
        [TestCase(StoragePublishMode.Rotate, StorageGuarantees.AtomicReplaceWithBackup)]
        [TestCase(StoragePublishMode.Repair, StorageGuarantees.AtomicRepairPreservingBackup)]
        public void Publish_WindowsContract_DispatchesOriginalMoveAndReplaceArguments(StoragePublishMode mode, StorageGuarantees guarantee)
        {
            var windows = new WindowsDouble();
            Start(new ProgressSaveFileStore(_root, windows));
            var current = StorageFileState.Absent;
            var backup = StorageFileState.Absent;
            StorageFileState quarantine = null;
            if (mode != StoragePublishMode.Create)
            {
                File.WriteAllBytes(Path.Combine(Slot, Current), Original);
                current = ReadState(StorageFileId.Current);
            }
            if (mode == StoragePublishMode.Repair)
            {
                File.WriteAllBytes(Path.Combine(Slot, Backup), Candidate);
                backup = ReadState(StorageFileId.PreviousNormal);
                Assert.That(_store.CreateQuarantine(_lease, Original).Status, Is.EqualTo(StorageMutationStatus.Applied));
                quarantine = ReadState(StorageFileId.Quarantine(_operation.OperationId));
            }
            var request = new StoragePublishRequest(mode, current, backup, Stage(), quarantine);

            var result = _store.Publish(_lease, request);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(guarantee));
            Assert.That(windows.MoveCalls, Is.EqualTo(mode == StoragePublishMode.Create ? 1 : 0));
            Assert.That(windows.ReplaceCalls, Is.EqualTo(mode == StoragePublishMode.Create ? 0 : 1));
            Assert.That(windows.TemporaryPath, Is.EqualTo(TemporaryPath));
            Assert.That(windows.CurrentPath, Is.EqualTo(Path.Combine(Slot, Current)));
            Assert.That(windows.BackupPath, Is.EqualTo(mode == StoragePublishMode.Rotate ? Path.Combine(Slot, Backup) : null));
        }

        private static ProgressSaveKey Owner(string slot) =>
            GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", slot));

        private static StoragePublishRequest CreateRequest(StorageOperation operation, StorageFileState temporary) =>
            new StoragePublishRequest(operation, StoragePublishMode.Create, StorageFileState.Absent, StorageFileState.Absent, temporary);

        private string Slot => Path.Combine(_root, "saves", _operation.Owner.GameId, _operation.Owner.SlotId);
        private string TemporaryPath => Path.Combine(Slot, TemporaryName(_operation.OperationId));
        private static string TemporaryName(Guid id) => "progress." + id.ToString("N") + ".tmp";
        private ProgressSaveFileStore ContextualStore() => ProgressSaveFileStore.CreateWithPublicationContext(_root, _backend);

        private void Start(ProgressSaveFileStore store)
        {
            _store = store;
            _lease = GameplayModelTestData.Valid(store.AcquireLease(_operation));
        }

        private StorageFileState Stage()
        {
            Assert.That(_store.CreateTemporary(_lease, Candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
            return ReadState(StorageFileId.Temporary(_operation.OperationId));
        }

        private StorageFileState ReadState(StorageFileId file) => GameplayModelTestData.Valid(_store.Read(_operation, file)).State;

        private static void AssertRejected(StorageMutationResult result, string code)
        {
            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private sealed class ContextualDouble : IContextualProgressSaveFilePublication
        {
            internal int CapabilityCalls { get; private set; }
            internal int PublishCalls { get; private set; }
            internal Action OnCapabilities { get; set; }
            internal Func<StorageMutationResult> OnPublish { get; set; }
            internal ProgressSaveFilePublicationContext Context { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory)
            {
                CapabilityCalls++;
                if (OnCapabilities != null)
                {
                    OnCapabilities();
                }
                return StorageGuarantees.AtomicCreate;
            }

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Context = context;
                PublishCalls++;
                return OnPublish();
            }
        }

        private sealed class WindowsDouble : IProgressSaveFilePublication
        {
            internal int MoveCalls { get; private set; }
            internal int ReplaceCalls { get; private set; }
            internal string TemporaryPath { get; private set; }
            internal string CurrentPath { get; private set; }
            internal string BackupPath { get; private set; }

            public StorageGuarantees GetCapabilities(string directory) => StorageGuarantees.AtomicCreate
                | StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.AtomicRepairPreservingBackup;

            public void MoveNew(string temporary, string current)
            {
                MoveCalls++;
                TemporaryPath = temporary;
                CurrentPath = current;
            }

            public void ReplaceExisting(string temporary, string current, string backup)
            {
                ReplaceCalls++;
                TemporaryPath = temporary;
                CurrentPath = current;
                BackupPath = backup;
            }
        }
    }
}
