using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.PrototypeProductRestartTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductPublicationHistoryRestartTests
    {
        private readonly PrototypeProductRestartTests _files = new PrototypeProductRestartTests();

        [SetUp]
        public void SetUp() => _files.SetUp();

        [TearDown]
        public void TearDown() => _files.TearDown();

        [TestCase(0)]
        [TestCase(2)]
        public void RestartRestoresThePublishedGenerationAndOriginalPaidCursor(int rotations)
        {
            var settled = _files.SaveAndSettlePrimaryProgress().Candidate;
            var latest = settled;
            for (int index = 0; index < rotations; index++) { latest = _files.RotatePaidProgress(index); }
            var data = Restart();
            using (data.Controller)
            {
                var product = Valid(Inspect(data));
                var restored = product.StartupProgress.Basis.Candidate;
                var expected = settled.Payload.Ledger.Receipts.Single();
                var receipt = restored.Payload.Ledger.Receipts.Single();
                Assert.That(restored.Payload.Ledger.GenerationId, Is.EqualTo(latest.Payload.Ledger.GenerationId));
                Assert.That(restored.Payload.Ledger.LineageId, Is.EqualTo(settled.Payload.Ledger.LineageId));
                Assert.That(receipt.GenerationId, Is.EqualTo(expected.GenerationId));
                Assert.That(receipt.Span.IntervalOrdinal, Is.EqualTo(expected.Span.IntervalOrdinal));
                Assert.That(receipt.Span.From, Is.EqualTo(expected.Span.From));
                Assert.That(receipt.Span.To, Is.EqualTo(expected.Span.To));
                Assert.That(restored.Payload.Ledger.Intervals.Single(row => row.Ordinal == receipt.Span.IntervalOrdinal).Consumed,
                    Is.EqualTo(expected.Span.To));
                Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(latest.Payload.State.Balance));
            }
        }

        [TestCase("foreign", "SaveOwnerMismatch")]
        [TestCase("fork", "CompatibilityReviewRequired")]
        [TestCase("unconfirmed", "CompatibilityReviewRequired")]
        public void RestartChecksTheContentsOfRetainedRecordsOutsideCurrentAndBackup(string fault, string code)
        {
            var settled = _files.SaveAndSettlePrimaryProgress().Candidate;
            var owner = settled.Header.Owner;
            if (fault != "unconfirmed")
            {
                _files.RotatePaidProgress(0);
                _files.RotatePaidProgress(1);
            }
            string current = _files.FilePath(owner, CurrentFile);
            string backup = _files.FilePath(owner, BackupFile);
            byte[] currentBytes = File.ReadAllBytes(current);
            byte[] backupBytes = File.ReadAllBytes(backup);
            string slot = Path.GetDirectoryName(current);
            if (fault == "unconfirmed")
            {
                var candidate = ProgressSaveRecoveryTests.Successor(settled, 'c');
                var bytes = Valid(new ProgressSaveDocumentWriter().Encode(candidate));
                WriteRecord(slot, bytes, Token(currentBytes), Token(backupBytes));
            }
            else
            {
                string backupRecord = FindRecord(owner, Token(backupBytes));
                var backupFields = Path.GetFileName(backupRecord).Split('.');
                string predecessorRecord = FindRecord(owner, backupFields[2]);
                var predecessorFields = Path.GetFileName(predecessorRecord).Split('.');
                var ancestor = Valid(new ProgressSaveDocumentReader().ReadEnvelope(File.ReadAllBytes(predecessorRecord), owner, owner));
                var replacement = fault == "foreign"
                    ? new ProgressSaveEnvelope(ProgressSaveEnvelopeHeader.ForWrite(
                        Valid(ProgressSaveKey.Create(owner.GameId, "slot-0002")), ancestor.Header.ContentRevision), ancestor.Payload)
                    : ChangeLineage(ancestor);
                var bytes = Valid(new ProgressSaveDocumentWriter().Encode(replacement));
                File.Delete(predecessorRecord);
                WriteRecord(slot, bytes, predecessorFields[2], predecessorFields[3]);
                File.Move(backupRecord, Path.Combine(slot, "publication-v1." + backupFields[1] + "." + Token(bytes) + "." + backupFields[3]));
            }
            var records = _files.EvidenceFiles(owner).ToDictionary(path => path, File.ReadAllBytes);
            var data = Restart();
            using (data.Controller)
            {
                ConfigurationTestData.Error(Inspect(data), code);
                Assert.That(data.Controller.Current, Is.Null);
                Assert.That(data.Controller.PendingStartup, Is.Null);
                Assert.That(data.Target.Calls, Is.Zero);
            }
            CollectionAssert.AreEqual(currentBytes, File.ReadAllBytes(current));
            CollectionAssert.AreEqual(backupBytes, File.ReadAllBytes(backup));
            CollectionAssert.AreEquivalent(records.Keys, _files.EvidenceFiles(owner));
            foreach (var record in records) { CollectionAssert.AreEqual(record.Value, File.ReadAllBytes(record.Key)); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepairPreservesThePaidBackupEvidenceAndRestartHoldsTheUnresolvedLineage(bool damaged)
        {
            var settled = _files.SaveAndSettlePrimaryProgress().Candidate;
            var owner = settled.Header.Owner;
            string current = _files.FilePath(owner, CurrentFile);
            string backup = _files.FilePath(owner, BackupFile);
            string record = _files.EvidenceFiles(owner).Single();
            byte[] paid = File.ReadAllBytes(current);
            byte[] damage = { (byte)'{' };
            File.WriteAllBytes(backup, paid);
            if (damaged) { File.WriteAllBytes(current, damage); }
            else { File.Delete(current); }

            var repair = Restart();
            using (repair.Controller)
            {
                ConfigurationTestData.Error(Inspect(repair), "ProductStartupChoiceRequired");
                var product = Valid(repair.Controller.ConfirmStartup(repair.Controller.PendingStartup));
                Assert.That(product.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.BackupReady));
                Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(settled.Payload.State.Balance));
                var result = Valid(repair.Controller.ConfirmRepair(repair.Controller.PendingRepair));
                Assert.That(result.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
                Assert.That(product.Binding.LastSaveDiagnostic.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
            }
            CollectionAssert.AreEqual(paid, File.ReadAllBytes(current));
            CollectionAssert.AreEqual(paid, File.ReadAllBytes(backup));
            CollectionAssert.AreEqual(paid, File.ReadAllBytes(record));
            var quarantines = Directory.GetFiles(Path.GetDirectoryName(record), "*.quarantine");
            Assert.That(quarantines.Length, Is.EqualTo(damaged ? 1 : 0));
            if (damaged) { CollectionAssert.AreEqual(damage, File.ReadAllBytes(quarantines[0])); }

            var restart = Restart();
            using (restart.Controller)
            {
                ConfigurationTestData.Error(Inspect(restart), damaged ? "StorageRecoveryEvidenceHeld" : "CompatibilityReviewRequired");
                Assert.That(restart.Controller.Current, Is.Null);
                Assert.That(restart.Controller.PendingStartup, Is.Null);
                Assert.That(restart.Target.Calls, Is.Zero);
            }
            CollectionAssert.AreEqual(paid, File.ReadAllBytes(record));
        }

        private ProductCompositionTestData Restart()
        {
            var data = _files.NewProduct(PrimaryGame, PrimarySlot, "check-proof");
            data.Clock.Utc = SettlementUtc;
            return data;
        }

        private string FindRecord(ProgressSaveKey owner, string candidate) =>
            _files.EvidenceFiles(owner).Single(path => Path.GetFileName(path).StartsWith("publication-v1." + candidate + ".", StringComparison.Ordinal));

        private static void WriteRecord(string slot, byte[] bytes, string current, string previous) =>
            File.WriteAllBytes(Path.Combine(slot, "publication-v1." + Token(bytes) + "." + current + "." + previous), bytes);

        private static string Token(byte[] bytes)
        {
            using (var hash = SHA256.Create())
            {
                return Convert.ToBase64String(hash.ComputeHash(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            }
        }

        private static ProgressSaveEnvelope ChangeLineage(ProgressSaveEnvelope ancestor)
        {
            var payload = ancestor.Payload;
            var old = payload.Ledger;
            var fork = new ProgressSaveLedger(Guid.NewGuid().ToString("N"), old.GenerationId, old.GenerationSequence, old.ParentGenerationId,
                old.NextIntervalOrdinal, old.Checkpoint, old.PriorGenerations, old.Intervals, old.Receipts);
            return new ProgressSaveEnvelope(ancestor.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts,
                payload.Time, payload.Observation, payload.Lifecycle, payload.Capture, fork));
        }
    }
}
