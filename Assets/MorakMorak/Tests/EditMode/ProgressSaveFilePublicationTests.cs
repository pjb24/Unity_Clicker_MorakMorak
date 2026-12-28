using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveFilePublicationTests
    {
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";
        private const StorageGuarantees AllPublication = StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup |
            StorageGuarantees.AtomicRepairPreservingBackup;
        private static readonly byte[] Candidate = { 0xEF, 0xBB, 0xBF, 6 };
        private static readonly byte[] Original = { 9, 0, 255, 3 };
        private static readonly byte[] Previous = { 2, 0, 8 };
        private string _root;
        private StorageOperation _operation;
        private StorageLease _lease;
        private ProgressSaveFileStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "MorakMorak-Publish-" + Guid.NewGuid().ToString("N"));
            _operation = new StorageOperation(GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001")), Guid.NewGuid());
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
                string expectedParent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(Path.GetDirectoryName(fullPath), Is.EqualTo(expectedParent).IgnoreCase);
                Assert.That(Path.GetFileName(fullPath), Does.StartWith("MorakMorak-Publish-"));
                Directory.Delete(fullPath, recursive: true);
            }
        }

        [Test]
        public void NativeCreateMovesOnlyTheStagedFile()
        {
            StartNative();
            var request = Prepare(StoragePublishMode.Create);
            var result = _store.Publish(_lease, request);

            AssertApplied(result, StorageGuarantees.AtomicCreate);
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(Current)));
            Assert.That(File.Exists(SlotPath(Backup)), Is.False);
            Assert.That(File.Exists(SlotPath(TemporaryName)), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NativeRotationPreservesExactOldCurrentAsBackup(bool hasBackup)
        {
            StartNative();
            Put(Current, Original);
            if (hasBackup)
            {
                Put(Backup, Previous);
            }

            var result = _store.Publish(_lease, Prepare(StoragePublishMode.Rotate));

            AssertApplied(result, StorageGuarantees.AtomicReplaceWithBackup);
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(Current)));
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(Backup)));
            Assert.That(File.Exists(SlotPath(TemporaryName)), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NativeRepairKeepsExistingBackupAndQuarantine(bool hasCurrent)
        {
            StartNative();
            Put(Backup, Previous);
            if (hasCurrent)
            {
                Put(Current, Original);
            }

            var result = _store.Publish(_lease, Prepare(StoragePublishMode.Repair, expectQuarantine: hasCurrent));

            AssertApplied(result, hasCurrent ? StorageGuarantees.AtomicRepairPreservingBackup : StorageGuarantees.AtomicCreate);
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(Current)));
            CollectionAssert.AreEqual(Previous, File.ReadAllBytes(SlotPath(Backup)));
            if (hasCurrent)
            {
                CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(QuarantineName)));
            }
        }

        [TestCase("create-conflict")]
        [TestCase("changed-current")]
        [TestCase("changed-backup")]
        [TestCase("changed-temporary")]
        [TestCase("changed-quarantine")]
        public void VersionOrAbsenceConflictPreventsEnteringPublication(string change)
        {
            var backend = new PublicationDouble(AllPublication);
            Start(new ProgressSaveFileStore(_root, backend));
            bool create = change == "create-conflict";
            bool repair = change == "changed-quarantine";
            if (!create)
            {
                Put(Current, Original);
                Put(Backup, Previous);
            }

            var request = Prepare(create ? StoragePublishMode.Create : repair ? StoragePublishMode.Repair : StoragePublishMode.Rotate, repair);
            string changed = change == "changed-backup" ? Backup
                : change == "changed-temporary" ? TemporaryName
                : repair ? QuarantineName : Current;
            Put(changed, new byte[] { 42 });

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "StorageVersionChanged");
            Assert.That(result.Diagnostic.Field, Is.EqualTo("storage/" + changed));
            Assert.That(backend.Calls, Is.Zero);
            CollectionAssert.AreEqual(new byte[] { 42 }, File.ReadAllBytes(SlotPath(changed)));
        }

        [Test]
        public void RepairWithoutTheRequiredCapabilityDoesNotFallBackToOtherOperations()
        {
            var backend = new PublicationDouble(StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup);
            Start(new ProgressSaveFileStore(_root, backend));
            Put(Current, Original);
            Put(Backup, Previous);
            var request = Prepare(StoragePublishMode.Repair, expectQuarantine: true);

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
            Assert.That(backend.Calls, Is.Zero);
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(Current)));
            CollectionAssert.AreEqual(Previous, File.ReadAllBytes(SlotPath(Backup)));
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(TemporaryName)));
        }

        [Test]
        public void RepairDoesNotAcceptQuarantineCreatedOutsideItsLease()
        {
            var backend = new PublicationDouble(AllPublication);
            Start(new ProgressSaveFileStore(_root, backend));
            Put(Current, Original);
            Put(Backup, Previous);
            Put(QuarantineName, Original);
            var staged = Prepare(StoragePublishMode.Rotate);
            var request = new StoragePublishRequest(StoragePublishMode.Repair, staged.Current, staged.PreviousNormal, staged.Temporary, staged.Current);

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "StorageQuarantineOwnershipUnverified");
            Assert.That(backend.Calls, Is.Zero);
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(QuarantineName)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PublicationExceptionLeavesObservedEffectsAndBlocksASecondAttempt(bool movedBeforeError)
        {
            var backend = new PublicationDouble(StorageGuarantees.AtomicCreate, (temporary, current) =>
            {
                if (movedBeforeError)
                {
                    File.Move(temporary, current);
                }

                throw new IOException("Publication response lost.");
            });
            Start(new ProgressSaveFileStore(_root, backend));
            var request = Prepare(StoragePublishMode.Create);

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown");
            Assert.That(File.Exists(SlotPath(Current)), Is.EqualTo(movedBeforeError));
            Assert.That(File.Exists(SlotPath(TemporaryName)), Is.EqualTo(!movedBeforeError));
            Assert.That(File.Exists(SlotPath(Backup)), Is.False);
            AssertFailure(_store.Publish(_lease, request), StorageMutationStatus.NotApplied, "StorageTemporaryOwnershipUnverified");
            AssertFailure(_store.RemoveTemporary(_lease, request.Temporary), StorageMutationStatus.NotApplied, "StorageTemporaryOwnershipUnverified");
            Assert.That(backend.Calls, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BudgetPreflightIncludesPublicationReadback(bool limitEntries)
        {
            var backend = new PublicationDouble(AllPublication);
            Start(new ProgressSaveFileStore(_root, backend));
            var request = Prepare(StoragePublishMode.Create);
            var budget = _operation.Budget;
            if (limitEntries)
            {
                // W5 examines the marker and T. Four entries then remain for W6.
                int beforePublish = StorageIoBudget.MaximumDirectoryEntries - 6;
                while (budget.DirectoryEntriesExamined < beforePublish)
                {
                    Assert.That(budget.ExamineDirectoryEntry(), Is.Null);
                }
            }
            else
            {
                // Allow the final read of T, leaving no capacity to confirm the new C.
                Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes - Candidate.Length), Is.Null);
            }

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "SaveIoBudgetExceeded");
            Assert.That(result.Diagnostic.Details, Is.EqualTo(limitEntries ? "maxDirectoryEntriesExamined" : "maxReadWriteBytes"));
            Assert.That(backend.Calls, Is.Zero);
            Assert.That(File.Exists(SlotPath(Current)), Is.False);
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(TemporaryName)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RotationBudgetRequiresSpaceForTheSecondReadbackBeforeCallingTheBackend(bool limitEntries)
        {
            var backend = new PublicationDouble(AllPublication);
            Start(new ProgressSaveFileStore(_root, backend));
            Put(Current, Original);
            Put(Backup, Previous);
            var request = Prepare(StoragePublishMode.Rotate);
            var budget = _operation.Budget;
            if (limitEntries)
            {
                // W5 checks the marker and three files. The seven remaining entries fit only the first W6 pass.
                int beforePublish = StorageIoBudget.MaximumDirectoryEntries - 11;
                while (budget.DirectoryEntriesExamined < beforePublish)
                {
                    Assert.That(budget.ExamineDirectoryEntry(), Is.Null);
                }
            }
            else
            {
                long firstPass = Candidate.Length + Original.Length;
                long publication = firstPass + Previous.Length;
                Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes - publication - firstPass),
                    Is.Null);
            }

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "SaveIoBudgetExceeded");
            Assert.That(result.Diagnostic.Details, Is.EqualTo(limitEntries ? "maxDirectoryEntriesExamined" : "maxReadWriteBytes"));
            Assert.That(backend.Calls, Is.Zero);
            CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(Current)));
            CollectionAssert.AreEqual(Previous, File.ReadAllBytes(SlotPath(Backup)));
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(TemporaryName)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepairBudgetReservesBothPreservedHistoryReadbacksBeforePublishing(bool damaged)
        {
            var backend = new PublicationDouble(AllPublication);
            Start(new ProgressSaveFileStore(_root, backend));
            if (damaged) { Put(Current, Original); }
            Put(Backup, Previous);
            var staged = Prepare(StoragePublishMode.Repair, expectQuarantine: damaged);
            var record = new StoragePublicationEvidence(staged.PreviousNormal, staged.PreviousNormal, StorageFileState.Absent);
            string token = staged.PreviousNormal.Version.TrimEnd('=').Replace('+', '-').Replace('/', '_');
            string history = "publication-v1." + token + "." + token + ".none";
            Put(history, Previous);
            var request = new StoragePublishRequest(_operation, StoragePublishMode.Repair, staged.Current,
                staged.PreviousNormal, staged.Temporary, staged.Quarantine, expectedRepairHistory: new[] { record });
            var budget = _operation.Budget;
            int quarantineLength = damaged ? Original.Length : 0;
            long onePass = Candidate.Length + Previous.Length + quarantineLength;
            long publication = onePass + quarantineLength + Previous.Length;
            long remaining = publication + 2 * onePass + Previous.Length;
            Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes - remaining), Is.Null);

            var result = _store.Publish(_lease, request);

            AssertFailure(result, StorageMutationStatus.NotApplied, "SaveIoBudgetExceeded");
            Assert.That(result.Diagnostic.Details, Is.EqualTo("maxReadWriteBytes"));
            Assert.That(backend.Calls, Is.Zero);
            Assert.That(File.Exists(SlotPath(Current)), Is.EqualTo(damaged));
            if (damaged)
            {
                CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(Current)));
                CollectionAssert.AreEqual(Original, File.ReadAllBytes(SlotPath(QuarantineName)));
            }
            CollectionAssert.AreEqual(Previous, File.ReadAllBytes(SlotPath(Backup)));
            CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(SlotPath(TemporaryName)));
            CollectionAssert.AreEqual(Previous, File.ReadAllBytes(SlotPath(history)));
        }

        private StoragePublishRequest Prepare(StoragePublishMode mode, bool expectQuarantine = false)
        {
            if (expectQuarantine)
            {
                AssertApplied(_store.CreateQuarantine(_lease, File.ReadAllBytes(SlotPath(Current))), StorageGuarantees.FileFlush);
            }

            AssertApplied(_store.CreateTemporary(_lease, Candidate), StorageGuarantees.FileFlush);
            var current = ReadState(StorageFileId.Current);
            var previous = ReadState(StorageFileId.PreviousNormal);
            var temporary = ReadState(StorageFileId.Temporary(_operation.OperationId));
            var quarantine = expectQuarantine ? ReadState(StorageFileId.Quarantine(_operation.OperationId)) : null;
            return new StoragePublishRequest(mode, current, previous, temporary, quarantine);
        }

        private StorageFileState ReadState(StorageFileId file)
        {
            return GameplayModelTestData.Valid(_store.Read(_operation, file)).State;
        }

        private void StartNative()
        {
            var store = new ProgressSaveFileStore(_root);
            if ((store.GetCapabilities(_operation.Owner) & AllPublication) != AllPublication)
            {
                Assert.Ignore("Native publication requires a local NTFS directory on Windows.");
            }

            Start(store);
        }

        private void Start(ProgressSaveFileStore store)
        {
            _store = store;
            _lease = GameplayModelTestData.Valid(_store.AcquireLease(_operation));
        }

        private void Put(string name, byte[] bytes) => File.WriteAllBytes(SlotPath(name), bytes);
        private string SlotPath(string name) => Path.Combine(_root, "saves", _operation.Owner.GameId, _operation.Owner.SlotId, name);
        private string TemporaryName => "progress." + _operation.OperationId.ToString("N") + ".tmp";
        private string QuarantineName => "progress." + _operation.OperationId.ToString("N") + ".quarantine";

        private static void AssertApplied(StorageMutationResult result, StorageGuarantees guarantee)
        {
            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied), result.Diagnostic == null ? "" : result.Diagnostic.Code);
            Assert.That(result.ObservedGuarantees, Is.EqualTo(guarantee));
        }

        private static void AssertFailure(StorageMutationResult result, StorageMutationStatus status, string code)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private sealed class PublicationDouble : IProgressSaveFilePublication
        {
            private readonly StorageGuarantees _capabilities;
            private readonly Action<string, string> _move;
            internal int Calls { get; private set; }

            internal PublicationDouble(StorageGuarantees capabilities, Action<string, string> move = null)
            {
                _capabilities = capabilities;
                _move = move;
            }

            public StorageGuarantees GetCapabilities(string directory) => _capabilities;

            public void MoveNew(string temporary, string current)
            {
                Calls++;
                _move(temporary, current);
            }

            public void ReplaceExisting(string temporary, string current, string backup)
            {
                Calls++;
                throw new InvalidOperationException("Unexpected publication.");
            }
        }
    }
}
