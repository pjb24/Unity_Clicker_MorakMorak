using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSavePublicationEvidencePreparationTests
    {
        private const string RootPrefix = "mm-pe-";
        private const string Current = "progress.json";
        private const string Previous = "progress.last-good.json";
        private static readonly byte[] Original = { 1, 2, 3, 4 };
        private static readonly byte[] Backup = { 5, 6, 7, 8, 9 };
        private static readonly byte[] Candidate = { 10, 11, 12 };

        [TestCase("success", "TestPreparationComplete", 1, true)]
        [TestCase("write", "StoragePublicationEvidenceWriteFailed", 0, true)]
        [TestCase("flush", "StoragePublicationEvidenceWriteFailed", 0, true)]
        [TestCase("close", "StoragePublicationEvidenceWriteFailed", 0, true)]
        [TestCase("changed-bytes", "CompatibilityReviewRequired", 0, true)]
        [TestCase("budget", "SaveIoBudgetExceeded", 0, false)]
        [TestCase("collision", "StorageRecoveryEvidenceHeld", 0, true)]
        [TestCase("late-missing", "StorageVersionChanged", 1, false)]
        [TestCase("late-changed", "CompatibilityReviewRequired", 1, true)]
        public void PreparationFailuresPreserveCurrentAndBackup(string fault, string code, int dispatches, bool hasRecord)
        {
            string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.Combine(parent, RootPrefix + Guid.NewGuid().ToString("N"));
            var owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var operation = new StorageOperation(owner, Guid.NewGuid());
            var adapter = new PreparationDouble(fault);
            var store = ProgressSaveFileStore.CreateWithPublicationContext(root, adapter, file =>
                Path.GetFileName(file.Name).StartsWith("publication-v1.", StringComparison.Ordinal)
                    ? new AndroidSaveRotationCopyTests.CopyStream(file, fault) : (Stream)file);
            var lease = Valid(store.AcquireLease(operation));
            string slot = Path.Combine(root, "saves", owner.GameId, owner.SlotId);
            try
            {
                string current = Path.Combine(slot, Current);
                string previous = Path.Combine(slot, Previous);
                File.WriteAllBytes(current, Original);
                File.WriteAllBytes(previous, Backup);
                Assert.That(store.CreateTemporary(lease, Candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var temporary = StorageFileId.Temporary(operation.OperationId);
                var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate,
                    Valid(store.Read(operation, StorageFileId.Current)).State,
                    Valid(store.Read(operation, StorageFileId.PreviousNormal)).State,
                    Valid(store.Read(operation, temporary)).State, retainHistoryEvidence: true);
                if (fault == "budget")
                {
                    var budget = operation.Budget;
                    long remaining = Original.Length + Backup.Length + 4L * Candidate.Length - 1;
                    Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes - remaining), Is.Null);
                }
                if (fault == "collision")
                {
                    string name = "publication-v1." + NameVersion(request.Temporary) + "." + NameVersion(request.Current)
                        + "." + NameVersion(request.PreviousNormal);
                    File.WriteAllBytes(Path.Combine(slot, name), Candidate);
                }

                var result = store.Publish(lease, request);

                Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
                Assert.That(adapter.Dispatches, Is.EqualTo(dispatches));
                CollectionAssert.AreEqual(Original, File.ReadAllBytes(current));
                CollectionAssert.AreEqual(Backup, File.ReadAllBytes(previous));
                CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(Path.Combine(slot, "progress." + operation.OperationId.ToString("N") + ".tmp")));
                var records = Directory.GetFiles(slot, "publication-v1.*");
                Assert.That(records.Length, Is.EqualTo(hasRecord ? 1 : 0));
                if (fault == "success" || fault == "collision")
                {
                    CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(records[0]));
                }
                if (fault == "write")
                {
                    CollectionAssert.AreEqual(new[] { Candidate[0] }, File.ReadAllBytes(records[0]));
                    Assert.That(store.RemoveTemporary(lease, request.Temporary).Diagnostic.Code, Is.EqualTo("StorageTemporaryOwnershipUnverified"));
                }
            }
            finally
            {
                store.ReleaseLease(lease);
                if (Directory.Exists(root))
                {
                    Assert.That(Path.GetDirectoryName(Path.GetFullPath(root)), Is.EqualTo(parent).IgnoreCase);
                    Assert.That(Path.GetFileName(root), Does.StartWith(RootPrefix));
                    Directory.Delete(root, recursive: true);
                }
            }
        }

        [TestCase("success", null)]
        [TestCase("sync", "StorageDirectorySyncFailed")]
        [TestCase("missing-at-sync", "StorageVersionChanged")]
        [TestCase("replaced-at-sync", "StorageVersionChanged")]
        [TestCase("budget-after-sync", "SaveIoBudgetExceeded")]
        [TestCase("aliased-to-temporary", "StoragePublicationEvidenceIdentityConflict")]
        public void AndroidChecksTheSameRecordAcrossTheLastSyncBeforeCurrentRename(string fault, string expected)
        {
            const string Record = "publication-v1.record";
            const string Copy = "work.rotation-copy";
            var template = AndroidProgressSavePublicationTests.Context();
            var operation = template.Operation;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate, state, state, state, retainHistoryEvidence: true);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { FailSlotSyncNumber = fault == "sync" ? 3 : 0 };
            native.PutFile(template.CurrentName);
            native.PutFile(template.PreviousNormalName);
            if (fault == "aliased-to-temporary") { native.AliasSlotFile(template.TemporaryName, Record); }
            else { native.PutFile(Record); }
            ulong current = native.SlotFileIdentity(template.CurrentName);
            ulong previous = native.SlotFileIdentity(template.PreviousNormalName);
            ulong record = native.SlotFileIdentity(Record);
            native.OnSlotSync = count =>
            {
                if (count != 3) { return; }
                if (fault == "missing-at-sync") { native.RemoveFile(Record); }
                if (fault == "replaced-at-sync") { native.PutFile(Record); }
                if (fault == "budget-after-sync")
                {
                    while (operation.Budget.DirectoryEntriesExamined < StorageIoBudget.MaximumDirectoryEntries)
                    {
                        Assert.That(operation.Budget.ExamineDirectoryEntry(), Is.Null);
                    }
                }
            };
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null, confirmationEntries: 7,
                checkBeforeMutation: () => null, rotationCopyName: Copy, prepareRotationCopy: () =>
                {
                    native.PutFile(Copy);
                    return FeatureValidationResult<StorageFileState>.Success(state);
                }, checkRotationCurrent: _ => null, checkRotationBackup: _ => null, publicationEvidenceName: Record);

            var result = new AndroidProgressSavePublication(native, new AndroidSaveRotationCurrentTests.RotationDouble()).Publish(context);

            Assert.That(result.Status, Is.EqualTo(expected == null ? StorageMutationStatus.Applied : StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic == null ? null : result.Diagnostic.Code, Is.EqualTo(expected));
            if (expected == null)
            {
                Assert.That(native.SlotSyncsAtFirstChange, Is.EqualTo(3));
                Assert.That(native.SlotFileIdentity(Record), Is.EqualTo(record));
                Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename", "rename" }));
            }
            else
            {
                Assert.That(native.SlotChanges, Is.Empty);
                Assert.That(native.SlotFileIdentity(template.CurrentName), Is.EqualTo(current));
                Assert.That(native.SlotFileIdentity(template.PreviousNormalName), Is.EqualTo(previous));
                Assert.That(native.HasFile(template.TemporaryName), Is.True);
                Assert.That(native.HasFile(Copy), Is.True);
                Assert.That(native.HasFile(Record), Is.EqualTo(fault != "missing-at-sync"));
            }
        }

        private static string NameVersion(StorageFileState state) =>
            state.Version.TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private sealed class PreparationDouble : IContextualProgressSaveFilePublication
        {
            private readonly string _fault;

            internal PreparationDouble(string fault) { _fault = fault; }
            internal int Dispatches { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) =>
                StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.DirectorySync;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Dispatches++;
                var error = context.CheckBeforeMutation() ?? context.PrepareRotationCopy().Error;
                if (error == null)
                {
                    string record = Path.Combine(context.OwnerDirectory, context.PublicationEvidenceName);
                    if (_fault == "late-missing") { File.Delete(record); }
                    if (_fault == "late-changed") { File.WriteAllBytes(record, Backup); }
                    error = context.CheckRotationCurrent(false);
                }
                return StorageMutationResult.NotApplied(error ?? new FeatureDiagnostic("TestPreparationComplete", "storage.publish"));
            }
        }
    }
}
