using System.IO;
using System.Linq;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using static MorakMorak.Tests.EditMode.PrototypeProductRestartTests;
using PublicationBackend = MorakMorak.Tests.EditMode.ProgressSavePublicationHistoryRetentionTests.PublicationBackend;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductSettlementPublicationIntegrationTests
    {
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void AfterSubsequentRotationsColdStartupUsesOnlyTheRetainedSettlementEvidence(bool android, bool removeCurrentRecord)
        {
            var files = new PrototypeProductRestartTests();
            var backend = android ? new PublicationBackend() : null;
            try
            {
                files.SetUpStorage(backend);
                var settled = files.SaveAndSettlePrimaryProgress();
                var owner = settled.Candidate.Header.Owner;
                var firstRecord = files.EvidenceFiles(owner).Single();
                var latest = settled.Candidate;
                for (int index = 0; index < 3; index++) { latest = files.RotatePaidProgress(index); }

                Assert.That(File.Exists(firstRecord), Is.False);
                Assert.That(files.EvidenceFiles(owner).Count(), Is.EqualTo(3));
                if (backend != null) { Assert.That(backend.HistoryRotations, Is.GreaterThanOrEqualTo(4)); }

                string currentPath = files.FilePath(owner, CurrentFile);
                string previousPath = files.FilePath(owner, BackupFile);
                byte[] current = File.ReadAllBytes(currentPath);
                byte[] previous = File.ReadAllBytes(previousPath);
                string currentRecord = files.EvidenceFiles(owner).Single(path => File.ReadAllBytes(path).SequenceEqual(current));
                if (removeCurrentRecord) { File.Delete(currentRecord); }
                var remainingRecords = files.EvidenceFiles(owner).ToDictionary(path => path, File.ReadAllBytes);

                var restart = files.NewProduct(PrimaryGame, PrimarySlot, "integrated-cold-restart");
                restart.Clock.Utc = SettlementUtc;
                using (restart.Controller)
                {
                    var inspected = Inspect(restart);
                    CollectionAssert.AreEqual(current, File.ReadAllBytes(currentPath));
                    CollectionAssert.AreEqual(previous, File.ReadAllBytes(previousPath));
                    CollectionAssert.AreEquivalent(remainingRecords.Keys, files.EvidenceFiles(owner));
                    foreach (var record in remainingRecords) { CollectionAssert.AreEqual(record.Value, File.ReadAllBytes(record.Key)); }
                    if (removeCurrentRecord)
                    {
                        ConfigurationTestData.Error(inspected, "CompatibilityReviewRequired");
                        Assert.That(restart.Controller.Current, Is.Null);
                        Assert.That(restart.Controller.PendingStartup, Is.Null);
                        Assert.That(restart.Target.Calls, Is.Zero);
                    }
                    else
                    {
                        var product = Valid(inspected);
                        var ledger = product.StartupProgress.Basis.Candidate.Payload.Ledger;
                        var expected = settled.Candidate.Payload.Ledger.Receipts.Single();
                        var restored = ledger.Receipts.Single();
                        Assert.That(ledger.GenerationId, Is.EqualTo(latest.Payload.Ledger.GenerationId));
                        Assert.That(restored.GenerationId, Is.EqualTo(expected.GenerationId));
                        Assert.That(restored.Span.IntervalOrdinal, Is.EqualTo(expected.Span.IntervalOrdinal));
                        Assert.That(restored.Span.From, Is.EqualTo(expected.Span.From));
                        Assert.That(restored.Span.To, Is.EqualTo(expected.Span.To));
                        Assert.That(ledger.Intervals.Single(row => row.Ordinal == restored.Span.IntervalOrdinal).Consumed, Is.EqualTo(restored.Span.To));
                        int payments = 0;
                        product.Binding.OfflineSettled += _ => payments++;
                        Success(product.Binding.Tick());
                        Success(product.Binding.Tick());
                        Assert.That(payments, Is.Zero);
                        Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(latest.Payload.State.Balance));
                    }
                }
            }
            finally
            {
                files.TearDown();
            }
        }
    }
}
