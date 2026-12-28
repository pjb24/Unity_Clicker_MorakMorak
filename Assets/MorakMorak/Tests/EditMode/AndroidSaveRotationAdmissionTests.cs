using System;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationAdmissionTests
    {
        private const string RootPrefix = "MorakMorak-RotationAdmission-";
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";
        private static readonly byte[] Original = { 1, 2 };
        private static readonly byte[] Candidate = { 3, 4 };
        private static readonly byte[] Other = { 5, 6 };
        private string _root;
        private ProgressSaveFileStore _store;
        private StorageOperation _operation;
        private StorageLease _lease;
        private RotationDouble _adapter;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), RootPrefix + Guid.NewGuid().ToString("N"));
            var owner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            _operation = new StorageOperation(owner, Guid.NewGuid());
            _adapter = new RotationDouble();
            _store = ProgressSaveFileStore.CreateWithPublicationContext(_root, _adapter);
            _lease = GameplayModelTestData.Valid(_store.AcquireLease(_operation));
        }

        [TearDown]
        public void TearDown()
        {
            if (_lease != null)
            {
                _store.ReleaseLease(_lease);
            }
            if (Directory.Exists(_root))
            {
                string fullPath = Path.GetFullPath(_root);
                string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(Path.GetDirectoryName(fullPath), Is.EqualTo(parent).IgnoreCase);
                Assert.That(Path.GetFileName(fullPath), Does.StartWith(RootPrefix));
                Directory.Delete(fullPath, recursive: true);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_StableRotation_BindsPreviousCurrentAndWorkFileToTheLease(bool hasBackup)
        {
            var request = Stage(hasBackup);

            var result = _store.Publish(_lease, request);

            Assert.That(result.Diagnostic.Code, Is.EqualTo("TestRotationAdmitted"));
            Assert.That(_adapter.Admissions, Is.EqualTo(1));
            Assert.That(_adapter.Context.Request, Is.SameAs(request));
            Assert.That(_adapter.Context.Operation, Is.SameAs(_lease.Operation));
            Assert.That(_adapter.Context.OwnerDirectory, Is.EqualTo(Slot));
            Assert.That(_adapter.Context.RotationCopyName, Is.EqualTo(CopyName(_operation.OperationId)));
            Assert.That(request.RotationCopy, Is.EqualTo(StorageFileId.RotationCopy(_operation.OperationId)));
            Assert.That(request.PreviousNormal.Exists, Is.EqualTo(hasBackup));
            Assert.That(File.Exists(Path.Combine(Slot, _adapter.Context.RotationCopyName)), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_PreExistingRotationCopy_IsDistinctEvidenceAndBlocksAdmission(bool sameOperation)
        {
            var request = Stage(hasBackup: false);
            Guid ticket = sameOperation ? _operation.OperationId : Guid.NewGuid();
            var copy = StorageFileId.RotationCopy(ticket);
            string path = Path.Combine(Slot, CopyName(ticket));
            File.WriteAllBytes(path, Original);
            var inventory = GameplayModelTestData.Valid(_store.Observe(_operation));

            CollectionAssert.Contains(inventory.Files, copy);
            CollectionAssert.DoesNotContain(inventory.Files, StorageFileId.Quarantine(ticket));
            Assert.That(copy, Is.Not.EqualTo(StorageFileId.Temporary(ticket)));
            Assert.That(inventory.HasUnclassifiedEntries, Is.False);
            AssertRejected(_store.Publish(_lease, request), "StorageRecoveryEvidenceHeld");
            Assert.That(_adapter.Dispatches, Is.Zero);
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(path));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConfirmForPublication_EvidenceAppearsAfterStaging_HoldsTheWrite(bool publicationHistory)
        {
            var test = new ProgressSaveWriteStagingTests.Fixture(rotate: true);
            var staged = test.Writer.Stage(test.Prepared);
            Assert.That(staged.Verified, Is.Not.Null);
            var operation = test.Test.Operation;
            var copy = StorageFileId.RotationCopy(operation.OperationId);
            if (publicationHistory)
            {
                var current = test.Prepared.Publication.Current;
                test.Test.Port.PublicationEvidence.Add(new StoragePublicationEvidence(current, current, StorageFileState.Absent));
            }
            else
            {
                test.Test.Port.Put(copy, Original);
            }

            var result = test.Writer.ConfirmForPublication(staged.Verified, _ => new ProgressSaveWritePreparation.WriteContext(
                test.Test, operation.Owner, test.Test.Source, true, ProgressSaveRecovery.EvidenceState.Clear));

            Assert.That(result.Ready, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            if (publicationHistory)
            {
                Assert.That(test.Test.Port.PublicationEvidence.Count, Is.EqualTo(1));
            }
            else
            {
                CollectionAssert.AreEqual(Original, test.Test.Port.Stored(copy).CopyBytes());
            }
        }

        [TestCase("current", "StorageVersionChanged")]
        [TestCase("backup-appeared", "StorageVersionChanged")]
        [TestCase("backup-changed", "StorageVersionChanged")]
        [TestCase("temporary", "StorageVersionChanged")]
        [TestCase("copy", "StorageRecoveryEvidenceHeld")]
        [TestCase("history", "StorageVersionChanged")]
        public void Publish_FileChangesAfterInitialChecks_StopTheFinalAdmission(string fault, string code)
        {
            var request = Stage(hasBackup: fault == "backup-changed", retainHistory: fault == "history");
            _adapter.BeforeCheck = context =>
            {
                switch (fault)
                {
                    case "current": File.WriteAllBytes(Path.Combine(Slot, Current), Other); break;
                    case "backup-appeared":
                    case "backup-changed": File.WriteAllBytes(Path.Combine(Slot, Backup), Candidate); break;
                    case "temporary": File.WriteAllBytes(Path.Combine(Slot, context.TemporaryName), Other); break;
                    case "copy": File.WriteAllBytes(Path.Combine(Slot, context.RotationCopyName), Original); break;
                    case "history": File.Delete(Directory.GetFiles(Slot, "publication-v1.*")[0]); break;
                }
            };

            var result = _store.Publish(_lease, request);

            AssertRejected(result, code);
            Assert.That(_adapter.Dispatches, Is.EqualTo(1));
            Assert.That(_adapter.Admissions, Is.Zero);
            Assert.That(_adapter.Context.CheckBeforeMutation().Code, Is.EqualTo("StorageLeaseNotOwned"));
        }

        [Test]
        public void Observe_RotationCopyWithoutCurrentOrBackup_BlocksRecovery()
        {
            var test = new ProgressSaveRecoveryTests.Scenario();
            test.Port.Put(StorageFileId.RotationCopy(test.Operation.OperationId), Original);

            var recovery = test.Decide();

            Assert.That(recovery.Status, Is.EqualTo(ProgressSaveRecovery.Decision.Held));
            Assert.That(recovery.Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
        }

        private StoragePublishRequest Stage(bool hasBackup, bool retainHistory = false)
        {
            File.WriteAllBytes(Path.Combine(Slot, Current), Original);
            if (hasBackup)
            {
                File.WriteAllBytes(Path.Combine(Slot, Backup), Other);
            }

            Assert.That(_store.CreateTemporary(_lease, Candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
            return new StoragePublishRequest(_operation, StoragePublishMode.Rotate, ReadState(StorageFileId.Current),
                ReadState(StorageFileId.PreviousNormal), ReadState(StorageFileId.Temporary(_operation.OperationId)),
                retainHistoryEvidence: retainHistory);
        }

        private StorageFileState ReadState(StorageFileId file) => GameplayModelTestData.Valid(_store.Read(_operation, file)).State;
        private string Slot => Path.Combine(_root, "saves", _operation.Owner.GameId, _operation.Owner.SlotId);
        private static string CopyName(Guid ticket) => "progress." + ticket.ToString("N") + ".rotation-copy";

        private static void AssertRejected(StorageMutationResult result, string code)
        {
            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private sealed class RotationDouble : IContextualProgressSaveFilePublication
        {
            internal Action<ProgressSaveFilePublicationContext> BeforeCheck { get; set; }
            internal ProgressSaveFilePublicationContext Context { get; private set; }
            internal int Dispatches { get; private set; }
            internal int Admissions { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) => StorageGuarantees.AtomicReplaceWithBackup;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Context = context;
                Dispatches++;
                if (BeforeCheck != null)
                {
                    BeforeCheck(context);
                }
                var diagnostic = context.CheckBeforeMutation();
                if (diagnostic != null)
                {
                    return StorageMutationResult.NotApplied(diagnostic);
                }

                Admissions++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("TestRotationAdmitted", "storage.publish"));
            }
        }
    }
}
