using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflinePublicationEvidenceAdmissionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void OfflineRotationRequestsHistoryForItsOwnSealedCandidate(bool compaction)
        {
            var settlement = compaction ? null : new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var source = Source();
            var game = compaction ? new Scenario(source) : settlement.Game;
            byte[] sealedBytes;
            string sealedVersion;
            string expectedCurrent;
            SessionProgressSave.OfflineStagingOutcome staged;
            ConfigureStaging(game);
            StorageOperation operation = null;
            StoragePublishRequest publication = null;
            StorageFileRead temporary = null;
            game.Port.PublishOverride = (lease, request) =>
            {
                operation = lease.Operation;
                publication = request;
                temporary = game.Port.Stored(StorageFileId.Temporary(operation.OperationId));
                return Rotate(game, lease, request);
            };

            if (compaction)
            {
                var basis = SessionOfflineQueueTests.Restore(game, source, OfflineHistoryCompactionTests.Completed(game, source));
                var candidate = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis));
                sealedBytes = candidate.CopyBytes();
                sealedVersion = candidate.Version;
                expectedCurrent = candidate.ExpectedCurrentVersion;
                staged = game.Save.StageOfflineHistoryCompaction(candidate);
            }
            else
            {
                var candidate = OfflineSettlementWriteTests.Prepare(settlement);
                sealedBytes = candidate.CopyBytes();
                sealedVersion = candidate.Version;
                expectedCurrent = candidate.ExpectedCurrentVersion;
                staged = game.Save.StageOfflineSettlement(candidate);
            }

            var outcome = game.Save.PublishOfflineWrite(staged);

            Assert.That(outcome.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
            Assert.That(publication, Is.Not.Null);
            Assert.That(publication.Mode, Is.EqualTo(StoragePublishMode.Rotate));
            Assert.That(publication.Operation, Is.SameAs(operation));
            Assert.That(operation.OperationId, Is.EqualTo(staged.TemporaryFile.OperationId));
            Assert.That(operation.Owner, Is.SameAs(game.Binding.Owner));
            var evidence = publication.ExpectedPublicationEvidence;
            Assert.That(evidence, Is.Not.Null);
            Assert.That(evidence.Candidate.Version, Is.EqualTo(sealedVersion));
            Assert.That(temporary.State.Version, Is.EqualTo(sealedVersion));
            CollectionAssert.AreEqual(sealedBytes, temporary.CopyBytes());
            Assert.That(evidence.Current.Version, Is.EqualTo(expectedCurrent));
            Assert.That(evidence.Previous.Exists, Is.False);
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.True);
        }

        [Test]
        public void RotationRejectsDifferentCurrentBytesEvenWhenThePortReturnsTheExpectedVersion()
        {
            var settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var game = settlement.Game;
            var candidate = OfflineSettlementWriteTests.Prepare(settlement);
            var current = game.Port.Stored(StorageFileId.Current);
            ConfigureStaging(game);
            var stage = game.Port.StageTemporary;
            game.Port.StageTemporary = (lease, bytes) =>
            {
                var result = stage(lease, bytes);
                game.Port.ReadOverride = file => file.Equals(StorageFileId.Current)
                    ? FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(new byte[] { 1 }, current.State.Version))
                    : null;
                return result;
            };

            var outcome = game.Save.StageOfflineSettlement(candidate);

            Assert.That(outcome.IsReady, Is.False);
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo("StorageVersionChanged"));
            Assert.That(game.Port.Stored(StorageFileId.Current).HasSameBytes(current), Is.True);
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.False);
            Assert.That(game.Port.PublicationEvidence, Is.Empty);
        }
    }
}
