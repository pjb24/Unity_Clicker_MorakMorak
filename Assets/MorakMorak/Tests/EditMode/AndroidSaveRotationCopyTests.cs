using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationCopyTests
    {
        private const string RootPrefix = "mm-rc-";
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";
        private static readonly byte[] Original = { 32, 123, 10, 125, 10 };
        private static readonly byte[] Previous = { 4 };
        private static readonly byte[] Candidate = { 5, 6 };

        [TestCase("success", "TestPrepared", true)]
        [TestCase("history", "TestPrepared", true)]
        [TestCase("collision", "StorageRotationCopyExists", true)]
        [TestCase("write", "StorageRotationCopyWriteFailed", true)]
        [TestCase("flush", "StorageRotationCopyWriteFailed", true)]
        [TestCase("close", "StorageRotationCopyWriteFailed", true)]
        [TestCase("changed-bytes", "StorageRotationCopyMismatch", true)]
        [TestCase("late-copy-change", "StorageVersionChanged", true)]
        [TestCase("backup-success", "TestPrepared", false)]
        [TestCase("backup-changed", "StorageVersionChanged", true)]
        [TestCase("backup-readback-changed", "StorageVersionChanged", false)]
        [TestCase("backup-absent-success", "TestPrepared", false)]
        [TestCase("backup-appeared", "StorageVersionChanged", true)]
        [TestCase("budget", "SaveIoBudgetExceeded", false)]
        public void Publish_PreparesExactCopyUnderTheLeaseAndPreservesEvidence(string fault, string code, bool hasCopy)
        {
            string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.Combine(parent, RootPrefix + Guid.NewGuid().ToString("N"));
            var owner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var operation = new StorageOperation(owner, Guid.NewGuid());
            var adapter = new PreparationDouble(fault);
            var store = ProgressSaveFileStore.CreateWithPublicationContext(root, adapter, stream =>
                stream.Name.EndsWith(".rotation-copy", StringComparison.Ordinal) ? (Stream)new CopyStream(stream, fault) : stream);
            var lease = GameplayModelTestData.Valid(store.AcquireLease(operation));
            string slot = Path.Combine(root, "saves", owner.GameId, owner.SlotId);
            try
            {
                File.WriteAllBytes(Path.Combine(slot, Current), Original);
                if (fault != "backup-absent-success" && fault != "backup-appeared")
                {
                    File.WriteAllBytes(Path.Combine(slot, Backup), Previous);
                }
                Assert.That(store.CreateTemporary(lease, Candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate,
                    GameplayModelTestData.Valid(store.Read(operation, StorageFileId.Current)).State,
                    GameplayModelTestData.Valid(store.Read(operation, StorageFileId.PreviousNormal)).State,
                    GameplayModelTestData.Valid(store.Read(operation, StorageFileId.Temporary(operation.OperationId))).State,
                    retainHistoryEvidence: fault == "history");

                var result = store.Publish(lease, request);

                Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
                bool reachedBackup = fault.StartsWith("backup-", StringComparison.Ordinal);
                CollectionAssert.AreEqual(reachedBackup ? Candidate : Original, File.ReadAllBytes(Path.Combine(slot, Current)));
                byte[] expectedBackup = fault == "backup-success" || fault == "backup-absent-success"
                    ? Original : reachedBackup ? Candidate : Previous;
                CollectionAssert.AreEqual(expectedBackup, File.ReadAllBytes(Path.Combine(slot, Backup)));
                if (!reachedBackup)
                {
                    Assert.That(store.RemoveTemporary(lease, request.Temporary).Diagnostic.Code, Is.EqualTo("StorageTemporaryOwnershipUnverified"));
                    CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(Path.Combine(slot, adapter.Context.TemporaryName)));
                }
                string copy = Path.Combine(slot, adapter.Context.RotationCopyName);
                Assert.That(File.Exists(copy), Is.EqualTo(hasCopy));
                if (code == "TestPrepared" && hasCopy)
                {
                    CollectionAssert.AreEqual(Original, File.ReadAllBytes(copy));
                    Assert.That(adapter.Copy.Value.Version, Is.EqualTo(request.Current.Version));
                    Assert.That(adapter.Context.PrepareRotationCopy().Error.Code, Is.EqualTo("StorageLeaseNotOwned"));
                }
                if (fault == "history")
                {
                    CollectionAssert.AreEqual(Candidate, File.ReadAllBytes(Directory.GetFiles(slot, "publication-v1.*")[0]));
                }
                if (fault == "collision")
                {
                    CollectionAssert.AreEqual(Previous, File.ReadAllBytes(copy));
                }
                if (fault == "write")
                {
                    CollectionAssert.AreEqual(new[] { Original[0] }, File.ReadAllBytes(copy));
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

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_AndroidSyncsPreparedCopyBeforeReplacingCurrent(bool syncFails)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var operation = template.Operation;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate, state, StorageFileState.Absent, state);
            const string Copy = "work.rotation-copy";
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { FailSlotSyncNumber = syncFails ? 3 : 0 };
            native.PutFile(template.CurrentName);
            var mode = new AndroidSaveRotationCurrentTests.RotationDouble();
            int preparations = 0;
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null, confirmationEntries: 7,
                checkBeforeMutation: () => null, rotationCopyName: Copy, prepareRotationCopy: () =>
                {
                    preparations++;
                    native.PutFile(Copy);
                    return FeatureValidationResult<StorageFileState>.Success(state);
                }, checkRotationCurrent: _ => null, checkRotationBackup: _ => null);

            var result = new AndroidProgressSavePublication(native, mode).Publish(context);

            Assert.That(result.Status, Is.EqualTo(syncFails ? StorageMutationStatus.NotApplied : StorageMutationStatus.Applied));
            Assert.That(result.Diagnostic == null ? null : result.Diagnostic.Code, Is.EqualTo(syncFails ? "StorageDirectorySyncFailed" : null));
            Assert.That(preparations, Is.EqualTo(1));
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.SlotChanges, Is.EqualTo(syncFails ? Array.Empty<string>() : new[] { "rename", "rename-no-replace" }));
            Assert.That(native.SlotFiles, Is.EquivalentTo(syncFails
                ? new[] { context.CurrentName, context.TemporaryName, Copy } : new[] { context.CurrentName, context.PreviousNormalName }));
        }

        private sealed class PreparationDouble : IContextualProgressSaveFilePublication
        {
            private readonly string _fault;

            internal PreparationDouble(string fault) { _fault = fault; }

            internal ProgressSaveFilePublicationContext Context { get; private set; }
            internal FeatureValidationResult<StorageFileState> Copy { get; private set; }
            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) => StorageGuarantees.AtomicReplaceWithBackup;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Context = context;
                var checkedSlot = context.CheckBeforeMutation();
                if (checkedSlot != null)
                {
                    return StorageMutationResult.NotApplied(checkedSlot);
                }

                if (_fault == "collision")
                {
                    File.WriteAllBytes(Path.Combine(context.OwnerDirectory, context.RotationCopyName), Previous);
                }
                if (_fault == "budget")
                {
                    var budget = context.Operation.Budget;
                    budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes - Candidate.Length - Original.Length);
                }

                Copy = context.PrepareRotationCopy();
                if (!Copy.IsValid)
                {
                    return StorageMutationResult.NotApplied(Copy.Error);
                }
                if (_fault == "late-copy-change")
                {
                    File.WriteAllBytes(Path.Combine(context.OwnerDirectory, context.RotationCopyName), Previous);
                }
                var diagnostic = context.CheckRotationCurrent(false);
                if (diagnostic == null && _fault.StartsWith("backup-", StringComparison.Ordinal))
                {
                    string current = Path.Combine(context.OwnerDirectory, context.CurrentName);
                    string backup = Path.Combine(context.OwnerDirectory, context.PreviousNormalName);
                    string temporary = Path.Combine(context.OwnerDirectory, context.TemporaryName);
                    string copy = Path.Combine(context.OwnerDirectory, context.RotationCopyName);
                    File.WriteAllBytes(current, File.ReadAllBytes(temporary));
                    File.Delete(temporary);
                    diagnostic = context.CheckRotationCurrent(true);
                    if (diagnostic == null)
                    {
                        if (_fault == "backup-changed" || _fault == "backup-appeared") { File.WriteAllBytes(backup, Candidate); }
                        diagnostic = context.CheckRotationBackup(false);
                        if (diagnostic == null)
                        {
                            File.WriteAllBytes(backup, _fault == "backup-readback-changed" ? Candidate : File.ReadAllBytes(copy));
                            File.Delete(copy);
                            diagnostic = context.CheckRotationBackup(true);
                        }
                    }
                }
                return StorageMutationResult.NotApplied(diagnostic ?? new FeatureDiagnostic("TestPrepared", "storage.rotationCopy"));
            }
        }

        internal sealed class CopyStream : Stream
        {
            private readonly FileStream _file;
            private readonly string _fault;

            internal CopyStream(FileStream file, string fault) { _file = file; _fault = fault; }
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => _file.Length;
            public override long Position { get => _file.Position; set => throw new NotSupportedException(); }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (_fault == "write")
                {
                    _file.WriteByte(buffer[offset]);
                    throw new IOException("Interrupted copy.");
                }
                if (_fault == "changed-bytes")
                {
                    var changed = (byte[])buffer.Clone();
                    changed[offset] ^= 1;
                    _file.Write(changed, offset, count);
                    return;
                }
                _file.Write(buffer, offset, count);
            }

            public override void Flush()
            {
                if (_fault == "flush") { throw new IOException("Interrupted copy flush."); }
                _file.Flush();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _fault == "close") { throw new IOException("Interrupted copy close."); }
                base.Dispose(disposing);
            }
        }
    }
}
