using System;
using System.IO;
using System.Security.Cryptography;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveFileStoreTests
    {
        private string _root;
        private IStoragePort _port;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "MorakMorak-SaveStore-" + Guid.NewGuid().ToString("N"));
            _port = new ProgressSaveFileStore(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                string fullPath = Path.GetFullPath(_root);
                string parent = Path.GetDirectoryName(fullPath);
                string expectedParent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(parent, Is.EqualTo(expectedParent).IgnoreCase);
                Assert.That(Path.GetFileName(fullPath), Does.StartWith("MorakMorak-SaveStore-"));
                Directory.Delete(fullPath, recursive: true);
            }
        }

        [Test]
        public void MissingSlotAndFileAreAbsentWithoutCreatingDirectories()
        {
            var operation = Operation();
            var first = _port.Observe(operation);
            Assert.That(first.IsValid, Is.True);
            Assert.That(first.Value.Files, Is.Empty);
            Assert.That(first.Value.HasUnclassifiedEntries, Is.False);
            Assert.That(_port.Read(operation, StorageFileId.Current).Value.State.Exists, Is.False);
            Assert.That(Directory.Exists(_root), Is.False);

            Directory.CreateDirectory(DirectoryFor(operation));
            Assert.That(_port.Read(operation, StorageFileId.Current).Value.State.Exists, Is.False);
            Assert.That(_port.Read(operation, StorageFileId.PreviousNormal).Value.State.Exists, Is.False);
        }

        [Test]
        public void InventoryAndReadUseTheRequestedSlotAndRecognizeOnlyCanonicalRoles()
        {
            var operation = Operation();
            var otherSlot = Operation("slot-0002");
            var target = Operation("slot-0001", "game-0004");
            var temporary = StorageFileId.Temporary(operation.OperationId);
            var quarantine = StorageFileId.Quarantine(operation.OperationId);
            WriteFile(operation, "progress.json", new byte[] { 1 });
            WriteFile(operation, "progress.last-good.json", new byte[] { 2 });
            WriteFile(operation, "progress." + operation.OperationId.ToString("N") + ".tmp", new byte[] { 3 });
            WriteFile(operation, "progress." + operation.OperationId.ToString("N") + ".quarantine", new byte[] { 4 });
            WriteFile(operation, "progress." + Guid.NewGuid().ToString("N").ToUpperInvariant() + ".TMP", new byte[] { 9 });
            WriteFile(operation, "notes.txt", Array.Empty<byte>());
            WriteFile(otherSlot, "progress.json", new byte[] { 5 });
            WriteFile(target, "progress.json", new byte[] { 6 });

            var observed = _port.Observe(operation);
            Assert.That(observed.IsValid, Is.True);
            CollectionAssert.AreEquivalent(new[] { StorageFileId.Current, StorageFileId.PreviousNormal, temporary, quarantine }, observed.Value.Files);
            Assert.That(observed.Value.HasUnclassifiedEntries, Is.True);
            Assert.That(operation.Budget.DirectoryEntriesExamined, Is.EqualTo(6));
            Assert.That(operation.Budget.FilesObserved, Is.EqualTo(4));
            Assert.That(operation.Budget.ReadWriteBytes, Is.Zero);
            CollectionAssert.AreEqual(new byte[] { 1 }, _port.Read(operation, StorageFileId.Current).Value.CopyBytes());
            CollectionAssert.AreEqual(new byte[] { 2 }, _port.Read(operation, StorageFileId.PreviousNormal).Value.CopyBytes());
            CollectionAssert.AreEqual(new byte[] { 3 }, _port.Read(operation, temporary).Value.CopyBytes());
            CollectionAssert.AreEqual(new byte[] { 4 }, _port.Read(operation, quarantine).Value.CopyBytes());
            CollectionAssert.AreEqual(new byte[] { 5 }, _port.Read(otherSlot, StorageFileId.Current).Value.CopyBytes());
            CollectionAssert.AreEqual(new byte[] { 6 }, _port.Read(target, StorageFileId.Current).Value.CopyBytes());
            Assert.That(_port.Read(otherSlot, temporary).Value.State.Exists, Is.False);
        }

        [Test]
        public void ReadVersionTracksExactBytesAcrossRereadsAndEmptyFiles()
        {
            var operation = Operation();
            var firstBytes = new byte[] { 0xEF, 0xBB, 0xBF, 0x31, 0x0D, 0x0A };
            WriteFile(operation, "progress.json", firstBytes);
            var first = _port.Read(operation, StorageFileId.Current).Value;
            var unchanged = _port.Read(operation, StorageFileId.Current).Value;
            Assert.That(first.State.Version, Is.EqualTo(Hash(firstBytes)));
            Assert.That(unchanged.State.Version, Is.EqualTo(first.State.Version));
            Assert.That(operation.Budget.FilesObserved, Is.EqualTo(1));
            Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(firstBytes.Length * 2));

            var secondBytes = (byte[])firstBytes.Clone();
            secondBytes[3] = 0x32;
            WriteFile(operation, "progress.json", secondBytes);
            var changed = _port.Read(operation, StorageFileId.Current).Value;
            Assert.That(changed.State.Version, Is.EqualTo(Hash(secondBytes)));
            Assert.That(changed.State.Version, Is.Not.EqualTo(first.State.Version));
            CollectionAssert.AreEqual(firstBytes, first.CopyBytes());
            WriteFile(operation, "progress.json", Array.Empty<byte>());
            var empty = _port.Read(operation, StorageFileId.Current).Value;
            Assert.That(empty.State.Exists, Is.True);
            Assert.That(empty.State.Version, Is.EqualTo(Hash(Array.Empty<byte>())));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WrongEntryKindFailsBothObservationAndRead(bool fileInOwnerPath)
        {
            var operation = Operation();
            if (fileInOwnerPath)
            {
                Directory.CreateDirectory(_root);
                File.WriteAllBytes(Path.Combine(_root, "saves"), Array.Empty<byte>());
            }
            else
            {
                Directory.CreateDirectory(Path.Combine(DirectoryFor(operation), "progress.json"));
            }

            AssertFailure(_port.Observe(operation), "StoragePathRejected");
            AssertFailure(_port.Read(operation, StorageFileId.Current), "StoragePathRejected");
        }

        [Test]
        public void LockedFileReadReturnsFailureRatherThanAbsence()
        {
            var operation = Operation();
            string path = WriteFile(operation, "progress.json", new byte[] { 8 });
            using (var lease = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                AssertFailure(_port.Read(operation, StorageFileId.Current), "StorageReadFailed");
                Assert.That(operation.Budget.ReadWriteBytes, Is.Zero);
            }

            Assert.That(_port.Read(operation, StorageFileId.Current).Value.State.Exists, Is.True);
        }

        [TestCase(StorageIoBudget.MaximumDirectoryEntries, true)]
        [TestCase(StorageIoBudget.MaximumDirectoryEntries + 1, false)]
        public void EnumerationChargesUnknownEntriesAndHoldsAtItsLimit(int count, bool valid)
        {
            var operation = Operation();
            for (int index = 0; index < count; index++)
            {
                WriteFile(operation, "unknown-" + index, Array.Empty<byte>());
            }

            var observed = _port.Observe(operation);
            Assert.That(operation.Budget.DirectoryEntriesExamined, Is.EqualTo(StorageIoBudget.MaximumDirectoryEntries));
            Assert.That(operation.Budget.FilesObserved, Is.Zero);
            if (valid)
            {
                Assert.That(observed.Value.HasUnclassifiedEntries, Is.True);
                Assert.That(observed.Value.Files, Is.Empty);
            }
            else
            {
                AssertFailure(observed, "SaveIoBudgetExceeded", "maxDirectoryEntriesExamined");
            }
        }

        [TestCase(StorageIoBudget.MaximumFiles, true)]
        [TestCase(StorageIoBudget.MaximumFiles + 1, false)]
        public void EnumerationChargesRecognizedFileMetadata(int count, bool valid)
        {
            var operation = Operation();
            for (int index = 0; index < count; index++)
            {
                WriteFile(operation, "progress." + Guid.NewGuid().ToString("N") + ".tmp", Array.Empty<byte>());
            }

            var observed = _port.Observe(operation);
            Assert.That(operation.Budget.FilesObserved, Is.EqualTo(StorageIoBudget.MaximumFiles));
            if (valid)
            {
                Assert.That(observed.Value.Files.Count, Is.EqualTo(count));
            }
            else
            {
                AssertFailure(observed, "SaveIoBudgetExceeded", "maxFilesObserved");
            }
        }

        [Test]
        public void RereadChecksTheSameOperationByteBudget()
        {
            var operation = Operation();
            WriteFile(operation, "progress.json", new byte[] { 1, 2, 3 });
            Assert.That(operation.Budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - 3), Is.Null);
            Assert.That(_port.Read(operation, StorageFileId.Current).IsValid, Is.True);
            Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(StorageIoBudget.MaximumReadWriteBytes));
            AssertFailure(_port.Read(operation, StorageFileId.Current), "SaveIoBudgetExceeded", "maxReadWriteBytes");
            Assert.That(operation.Budget.FilesObserved, Is.EqualTo(1));
        }

        [Test]
        public void OversizeDocumentReturnsInputBudgetFailureBeforeTransferringBytes()
        {
            var operation = Operation();
            string path = WriteFile(operation, "progress.json", Array.Empty<byte>());
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Write))
            {
                stream.SetLength(SavePolicyDocumentLimits.Progress.MaxUtf8Bytes + 1L);
            }

            AssertFailure(_port.Read(operation, StorageFileId.Current), "SaveInputBudgetExceeded", "maxUtf8Bytes");
            Assert.That(operation.Budget.ReadWriteBytes, Is.Zero);
        }

        [Test]
        public void ReportingCapabilitiesDoesNotCreateSlotDirectories()
        {
            var operation = Operation();
            Assert.That(_port.GetCapabilities(operation.Owner) & (StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush),
                Is.EqualTo(StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush));
            Assert.That(Directory.Exists(_root), Is.False);
        }

        private string WriteFile(StorageOperation operation, string name, byte[] bytes)
        {
            string directory = DirectoryFor(operation);
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private string DirectoryFor(StorageOperation operation) => Path.Combine(_root, "saves", operation.Owner.GameId, operation.Owner.SlotId);

        private static StorageOperation Operation(string slot = "slot-0001", string game = "game-0003")
        {
            return new StorageOperation(GameplayModelTestData.Valid(ProgressSaveKey.Create(game, slot)), Guid.NewGuid());
        }

        private static string Hash(byte[] bytes)
        {
            using (var hash = SHA256.Create())
            {
                return Convert.ToBase64String(hash.ComputeHash(bytes));
            }
        }

        private static void AssertFailure<T>(FeatureValidationResult<T> result, string code, string details = null) where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            if (details != null)
            {
                Assert.That(result.Error.Details, Is.EqualTo(details));
            }
        }
    }
}
