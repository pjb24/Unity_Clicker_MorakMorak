using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveFileLeaseTests
    {
        private const string LeaseName = "progress.lock";
        private string _root;
        private ProgressSaveFileStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "MorakMorak-SaveLease-" + Guid.NewGuid().ToString("N"));
            _store = new ProgressSaveFileStore(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                string fullPath = Path.GetFullPath(_root);
                string expectedParent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(Path.GetDirectoryName(fullPath), Is.EqualTo(expectedParent).IgnoreCase);
                Assert.That(Path.GetFileName(fullPath), Does.StartWith("MorakMorak-SaveLease-"));
                Directory.Delete(fullPath, recursive: true);
            }
        }

        [Test]
        public void SameSlotContendsAcrossAdaptersAndAnotherSlotCanAcquire()
        {
            var otherStore = new ProgressSaveFileStore(_root);
            var first = Acquire(_store, Operation());
            try
            {
                Assert.That(_store.CheckLease(first), Is.Null);
                Assert.That(otherStore.CheckLease(first).Code, Is.EqualTo("StorageLeaseNotOwned"));
                Assert.That(otherStore.AcquireLease(Operation()).Error.Code, Is.EqualTo("StorageLeaseUnavailable"));
                var otherSlot = Acquire(otherStore, Operation("slot-0002"));
                Assert.That(otherStore.ReleaseLease(otherSlot).Status, Is.EqualTo(StorageMutationStatus.Applied));
                AssertFailure(otherStore.ReleaseLease(first), StorageMutationStatus.NotApplied, "StorageLeaseNotOwned");
                Assert.That(_store.AcquireLease(Operation()).Error.Code, Is.EqualTo("StorageLeaseUnavailable"));
            }
            finally
            {
                _store.ReleaseLease(first);
            }

            Assert.That(_store.CheckLease(first).Code, Is.EqualTo("StorageLeaseNotOwned"));
            var next = Acquire(otherStore, Operation());
            try
            {
                AssertFailure(_store.ReleaseLease(first), StorageMutationStatus.NotApplied, "StorageLeaseNotOwned");
                Assert.That(_store.AcquireLease(Operation()).Error.Code, Is.EqualTo("StorageLeaseUnavailable"));
            }
            finally
            {
                otherStore.ReleaseLease(next);
            }
        }

        [Test]
        public void ExistingMarkerRequiresExclusiveAccessAndItsBytesArePreserved()
        {
            var operation = Operation();
            string marker = Put(operation, LeaseName, new byte[] { 5, 6 });
            using (var held = new FileStream(marker, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.That(_store.AcquireLease(operation).Error.Code, Is.EqualTo("StorageLeaseUnavailable"));
            }

            var lease = Acquire(_store, operation);
            try
            {
                var observed = _store.Observe(operation).Value;
                Assert.That(observed.Files, Is.Empty);
                Assert.That(observed.HasUnclassifiedEntries, Is.False);
            }
            finally
            {
                Assert.That(_store.ReleaseLease(lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
            }

            CollectionAssert.AreEqual(new byte[] { 5, 6 }, File.ReadAllBytes(marker));
        }

        [Test]
        public void ClosedTemporaryCanBeVerifiedAndRemovedOnlyByCreatingLease()
        {
            var operation = Operation();
            string current = Put(operation, "progress.json", new byte[] { 6 });
            string previous = Put(operation, "progress.last-good.json", new byte[] { 7 });
            string other = Put(operation, "progress." + Guid.NewGuid().ToString("N") + ".tmp", new byte[] { 9 });
            var lease = Acquire(_store, operation);
            try
            {
                byte[] bytes = { 2, 3 };
                var written = _store.CreateTemporary(lease, bytes);
                Assert.That(written.Status, Is.EqualTo(StorageMutationStatus.Applied));
                Assert.That(written.ObservedGuarantees, Is.EqualTo(StorageGuarantees.FileFlush));
                Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(bytes.Length));
                var read = ReadTemporary(_store, operation);
                CollectionAssert.AreEqual(bytes, read.CopyBytes());
                var otherStore = new ProgressSaveFileStore(_root);
                Assert.That(_store.CheckTemporaryOwnership(lease, read.State), Is.Null);
                Assert.That(otherStore.CheckTemporaryOwnership(lease, read.State).Code, Is.EqualTo("StorageLeaseNotOwned"));
                Assert.That(_store.CheckTemporaryOwnership(lease, StorageFileState.Absent).Code, Is.EqualTo("StorageTemporaryOwnershipUnverified"));
                AssertFailure(otherStore.RemoveTemporary(lease, read.State), StorageMutationStatus.NotApplied, "StorageLeaseNotOwned");
                Assert.That(_store.RemoveTemporary(lease, read.State).Status, Is.EqualTo(StorageMutationStatus.Applied));
                Assert.That(ReadTemporary(_store, operation).State.Exists, Is.False);
                AssertFailure(_store.CreateTemporary(lease, bytes), StorageMutationStatus.NotApplied, "StorageTemporaryAlreadyAttempted");
                CollectionAssert.AreEqual(new byte[] { 6 }, File.ReadAllBytes(current));
                CollectionAssert.AreEqual(new byte[] { 7 }, File.ReadAllBytes(previous));
                CollectionAssert.AreEqual(new byte[] { 9 }, File.ReadAllBytes(other));
            }
            finally
            {
                _store.ReleaseLease(lease);
            }
        }

        [Test]
        public void ExistingSameTicketTemporaryCannotBeTruncatedOrClaimed()
        {
            var operation = Operation();
            string path = Put(operation, TemporaryName(operation), new byte[] { 5, 8 });
            var lease = Acquire(_store, operation);
            try
            {
                AssertFailure(_store.CreateTemporary(lease, new byte[] { 3 }), StorageMutationStatus.NotApplied, "StorageTemporaryExists");
                var old = ReadTemporary(_store, operation);
                AssertFailure(_store.RemoveTemporary(lease, old.State), StorageMutationStatus.NotApplied, "StorageTemporaryOwnershipUnverified");
                CollectionAssert.AreEqual(new byte[] { 5, 8 }, File.ReadAllBytes(path));
            }
            finally
            {
                _store.ReleaseLease(lease);
            }
        }

        [Test]
        public void ChangedTemporaryIsPreservedEvenWhenTheCallerSuppliesTheOldVersion()
        {
            var operation = Operation();
            var lease = Acquire(_store, operation);
            try
            {
                Assert.That(_store.CreateTemporary(lease, new byte[] { 1 }).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var before = ReadTemporary(_store, operation);
                string path = Put(operation, TemporaryName(operation), new byte[] { 2 });
                AssertFailure(_store.RemoveTemporary(lease, before.State), StorageMutationStatus.NotApplied, "StorageVersionChanged");
                CollectionAssert.AreEqual(new byte[] { 2 }, File.ReadAllBytes(path));
            }
            finally
            {
                _store.ReleaseLease(lease);
            }
        }

        [TestCase("write", 1, StorageGuarantees.None)]
        [TestCase("flush", 3, StorageGuarantees.None)]
        [TestCase("close", 3, StorageGuarantees.FileFlush)]
        public void WriteFlushOrCloseFailurePreservesResidualAndOriginals(string phase, int length, StorageGuarantees observed)
        {
            var operation = Operation();
            string current = Put(operation, "progress.json", new byte[] { 6 });
            string previous = Put(operation, "progress.last-good.json", new byte[] { 7 });
            var store = new ProgressSaveFileStore(_root, stream => new InterruptedStream(stream, phase));
            var lease = Acquire(store, operation);
            try
            {
                var result = store.CreateTemporary(lease, new byte[] { 1, 2, 3 });
                AssertFailure(result, StorageMutationStatus.PartiallyApplied, "StorageTemporaryWriteFailed");
                Assert.That(result.Diagnostic.Field, Is.EqualTo("storage.temporary/" + phase));
                Assert.That(result.ObservedGuarantees, Is.EqualTo(observed));
                Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(length));
                var residual = ReadTemporary(store, operation);
                Assert.That(residual.Length, Is.EqualTo(length));
                AssertFailure(store.RemoveTemporary(lease, residual.State), StorageMutationStatus.NotApplied, "StorageTemporaryOwnershipUnverified");
                CollectionAssert.AreEqual(new byte[] { 6 }, File.ReadAllBytes(current));
                CollectionAssert.AreEqual(new byte[] { 7 }, File.ReadAllBytes(previous));
            }
            finally
            {
                store.ReleaseLease(lease);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EvidenceAndTransferLimitsAreCheckedBeforeCreateNew(bool evidenceLimit)
        {
            var operation = Operation();
            if (evidenceLimit)
            {
                for (int index = 0; index < StorageDirectoryContents.MaximumEvidenceFilesForNewWrites; index++)
                {
                    Put(operation, "progress." + Guid.NewGuid().ToString("N") + ".quarantine", Array.Empty<byte>());
                }
            }
            else
            {
                Assert.That(operation.Budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes), Is.Null);
            }

            var lease = Acquire(_store, operation);
            try
            {
                AssertFailure(_store.CreateTemporary(lease, new byte[] { 3 }), StorageMutationStatus.NotApplied,
                    evidenceLimit ? "SaveHistoryBudgetExceeded" : "SaveIoBudgetExceeded");
                Assert.That(File.Exists(Path.Combine(DirectoryFor(operation), TemporaryName(operation))), Is.False);
            }
            finally
            {
                _store.ReleaseLease(lease);
            }
        }

        private static StorageOperation Operation(string slot = "slot-0001")
        {
            return new StorageOperation(GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", slot)), Guid.NewGuid());
        }

        private static StorageLease Acquire(IStoragePort store, StorageOperation operation)
        {
            return GameplayModelTestData.Valid(store.AcquireLease(operation));
        }

        private static StorageFileRead ReadTemporary(IStoragePort store, StorageOperation operation)
        {
            return GameplayModelTestData.Valid(store.Read(operation, StorageFileId.Temporary(operation.OperationId)));
        }

        private static void AssertFailure(StorageMutationResult result, StorageMutationStatus status, string code)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private string Put(StorageOperation operation, string name, byte[] bytes)
        {
            string directory = DirectoryFor(operation);
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private string DirectoryFor(StorageOperation operation) => Path.Combine(_root, "saves", operation.Owner.GameId, operation.Owner.SlotId);
        private static string TemporaryName(StorageOperation operation) => "progress." + operation.OperationId.ToString("N") + ".tmp";

        private sealed class InterruptedStream : Stream
        {
            private readonly FileStream _file;
            private readonly string _phase;

            internal InterruptedStream(FileStream file, string phase)
            {
                _file = file;
                _phase = phase;
            }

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
                if (_phase == "write")
                {
                    _file.Write(buffer, offset, 1);
                    throw new IOException("Injected partial write.");
                }

                _file.Write(buffer, offset, count);
            }

            public override void Flush()
            {
                if (_phase == "flush")
                {
                    throw new IOException("Injected flush failure.");
                }

                _file.Flush();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _phase == "close")
                {
                    throw new IOException("Injected handle close failure.");
                }

                base.Dispose(disposing);
            }
        }
    }
}
