using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementRestartTests
    {
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, false)]
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        public void RestartRestoresConfirmedProgressAndRejectsTheOldRange(bool adoptedBeforeStop, bool completed, bool releaseFailed)
        {
            var original = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var game = original.Game;
            var before = game.Session.Current;
            var stamp = before.Gameplay.State.Stamp;
            var predecessor = game.Port.Stored(StorageFileId.Current);
            int originalPublications = 0;
            game.Session.Published += _ => originalPublications++;
            var duration = completed ? original.Allocation.Approved : ExactValue.One;
            var settlement = Valid(game.Save.PrepareOfflineSettlement(game.Binding, stamp, original.Allocation, ExactValue.Zero, duration));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, settlement));
            if (releaseFailed) { game.Port.Fault = "release"; }
            var confirmed = Publish(game, write);
            game.Port.Fault = null;
            string releaseCode = confirmed.ReleaseDiagnostic == null ? null : confirmed.ReleaseDiagnostic.Code;
            Assert.That(releaseCode, Is.EqualTo(releaseFailed ? "StorageLeaseReleaseFailed" : null));
            Assert.That(confirmed.AwaitingAdoption, Is.True);
            Assert.That(game.Session.Current, Is.SameAs(before));
            Assert.That(originalPublications, Is.Zero);
            if (adoptedBeforeStop) { Valid(game.Save.AdoptOfflineWrite(confirmed)); }
            Assert.That(originalPublications, Is.EqualTo(adoptedBeforeStop ? 1 : 0));
            Assert.That(game.Session.Close().IsSuccessful, Is.True);

            var restarted = Restart(game, confirmed.ConfirmedEnvelope, write.Queue.Boundary.Basis.File.Original);
            var live = restarted.Game.Session.Current;
            var saved = confirmed.ConfirmedEnvelope.Payload;
            var ledger = restarted.Basis.Candidate.Payload.Ledger;
            var receipt = ledger.Receipts.Single();
            var confirmedReceipt = confirmed.ConfirmedReceipt;
            Assert.That(restarted.Basis.ReadVersion, Is.EqualTo(confirmed.ConfirmedVersion));
            Assert.That(ledger.GenerationId, Is.EqualTo(saved.Ledger.GenerationId));
            Assert.That(ledger.GenerationSequence, Is.EqualTo(saved.Ledger.GenerationSequence));
            Assert.That(ledger.ParentGenerationId, Is.EqualTo(saved.Ledger.ParentGenerationId));
            Assert.That(receipt.GenerationId, Is.EqualTo(confirmedReceipt.GenerationId));
            Assert.That(receipt.GameplayRevision, Is.EqualTo(confirmedReceipt.GameplayRevision));
            Assert.That(receipt.Span.IntervalOrdinal, Is.EqualTo(confirmedReceipt.Span.IntervalOrdinal));
            Assert.That(receipt.Span.From, Is.EqualTo(confirmedReceipt.Span.From));
            Assert.That(receipt.Span.To, Is.EqualTo(confirmedReceipt.Span.To));
            Assert.That(ledger.Intervals.Single().Consumed, Is.EqualTo(duration));
            Assert.That(live.Gameplay.State.Stamp.SameExecution(stamp), Is.False);
            Assert.That(live.Gameplay.State.Balance, Is.EqualTo(saved.State.Balance));
            Assert.That(live.Gameplay.Facts.ProductionAcquired, Is.EqualTo(saved.Facts.ProductionAcquired));
            Assert.That(live.ActivePlay, Is.EqualTo(saved.Time.ActivePlay));
            Assert.That(live.Simulation, Is.EqualTo(saved.Time.Simulation));
            Assert.That(restarted.Basis.Candidate.Payload.Time.Pending.Count, Is.EqualTo(completed ? 0 : 1));
            Assert.That(restarted.Basis.Candidate.Payload.Time.HeadConsumed, Is.EqualTo(completed ? ExactValue.Zero : duration));

            var allocation = ReadAllocation(restarted, receipt.Span.IntervalOrdinal);
            Assert.That(allocation.Consumed, Is.EqualTo(duration));
            int restartedWrites = 0;
            restarted.Game.Port.PublishOverride = (_, _) =>
            {
                restartedWrites++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("UnexpectedReplayWrite", "storage.publish"));
            };
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var replay = restarted.Game.Save.PrepareOfflineSettlement(restarted.Game.Binding, live.Gameplay.State.Stamp,
                    allocation, ExactValue.Zero, duration);
                Assert.That(replay.Error.Code, Is.EqualTo("OutOfOrder"));
            }
            Assert.That(restarted.Game.Session.Current, Is.SameAs(live));
            Assert.That(restarted.Notifications, Is.EqualTo(1));
            Assert.That(restartedWrites, Is.Zero);
            Assert.That(restarted.Game.Port.CleanupCalls, Is.Zero);
            CollectionAssert.AreEqual(write.CopyBytes(), restarted.Game.Port.Stored(StorageFileId.Current).CopyBytes());
            var backup = restarted.Game.Port.Stored(StorageFileId.PreviousNormal);
            Assert.That(backup.State.Version, Is.EqualTo(predecessor.State.Version));
            CollectionAssert.AreEqual(predecessor.CopyBytes(), backup.CopyBytes());
            if (!completed)
            {
                var remainder = Valid(restarted.Game.Save.PrepareOfflineHead(restarted.Game.Binding, live.Gameplay.State.Stamp,
                    allocation, duration, ExactValue.One));
                Assert.That(remainder.Span.From, Is.EqualTo(duration));
                Assert.That(remainder.Receipt, Is.EqualTo(saved.Time.Pending[0].Receipt));
            }
        }

        [Test]
        public void AnotherRestartContinuesNumberedApprovalAfterTheOriginalStartFileRotatesOut()
        {
            var original = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var first = OfflineSettlementWriteTests.Prepare(original);
            var one = Publish(original.Game, first);
            var restarted = Restart(original.Game, one.ConfirmedEnvelope, first.Queue.Boundary.Basis.File.Original);
            var remaining = ReadAllocation(restarted, 1);
            var game = restarted.Game;
            var settlement = Valid(game.Save.PrepareOfflineSettlement(game.Binding, game.Session.Current.Gameplay.State.Stamp,
                remaining, remaining.Consumed, ExactValue.One));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, settlement));
            var two = Publish(game, write);

            var again = Restart(game, two.ConfirmedEnvelope, one.ConfirmedEnvelope);
            var resumed = ReadAllocation(again, 1);
            Assert.That(resumed.Consumed, Is.EqualTo(N("2")));
            var slice = Valid(again.Game.Save.PrepareOfflineHead(again.Game.Binding, again.Game.Session.Current.Gameplay.State.Stamp,
                resumed, N("2"), ExactValue.One));
            Assert.That(slice.Span.To, Is.EqualTo(N("3")));
            Assert.That(slice.Receipt, Is.EqualTo(again.Basis.Candidate.Payload.Time.Pending[0].Receipt));
            Assert.That(again.Basis.Candidate.Payload.Ledger.Receipts.Count, Is.EqualTo(2));
            var mismatched = again.Game.Save.EvaluateOfflineInterval(again.Game.Binding, again.Game.Session.Current.Gameplay.State.Stamp,
                again.Basis, 1, new Scenario(again.Game.Binding.Source).Policy);
            Assert.That(mismatched.Diagnostic.Code, Is.EqualTo("OfflinePolicySourceMismatch"));
        }

        [Test]
        public void RestartWithoutIndependentHistoryLeavesThePublishedFilesAndLiveStateUntouched()
        {
            var original = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var write = OfflineSettlementWriteTests.Prepare(original);
            Publish(original.Game, write);
            var fresh = CopyFiles(original.Game);
            var live = fresh.Session.Current;
            var restore = new SessionProgressRestore(fresh.Admission, fresh.Port, new ProgressSaveDocumentWriter());
            var preparation = Valid(restore.Begin(fresh.Binding, fresh.Binding.Owner, "restart without history"));
            var held = restore.Read(preparation, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(fresh.Binding.Source)));
            Assert.That(held.Error.Code, Is.EqualTo("CompatibilityReviewRequired"));
            Assert.That(fresh.Session.Current, Is.SameAs(live));
            CollectionAssert.AreEqual(write.CopyBytes(), fresh.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(original.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes(),
                fresh.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        private static SessionProgressSave.OfflinePublicationOutcome Publish(Scenario game, OfflineSettlementWriteCandidate write)
        {
            ConfigureStaging(game);
            game.Port.PublishOverride = (lease, request) => Rotate(game, lease, request);
            var result = game.Save.PublishOfflineWrite(game.Save.StageOfflineSettlement(write));
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            return result;
        }

        private static Scenario CopyFiles(Scenario original)
        {
            var fresh = new Scenario(original.Binding.Source, policy: original.Policy);
            fresh.Clock.UtcTicks = original.Clock.UtcTicks;
            fresh.Port.Put(StorageFileId.Current, original.Port.Stored(StorageFileId.Current).CopyBytes());
            fresh.Port.Put(StorageFileId.PreviousNormal, original.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            fresh.Port.AcceptFreshOperation = true;
            return fresh;
        }

        private static Restarted Restart(Scenario original, ProgressSaveEnvelope current, ProgressSaveEnvelope previous)
        {
            var restarted = new Restarted(CopyFiles(original));
            var game = restarted.Game;
            var restore = new SessionProgressRestore(game.Admission, game.Port, new ProgressSaveDocumentWriter());
            var preparation = Valid(restore.Begin(game.Binding, game.Binding.Owner, "restore confirmed files"));
            Valid(restore.Read(preparation, (file, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(game.Binding.Source, file.Role == StorageFileRole.Current ? current : previous))));
            restarted.Basis = Valid(restore.Apply(preparation)).Basis;
            return restarted;
        }

        private static OfflineIntervalAllocation ReadAllocation(Restarted restarted, long ordinal)
        {
            var game = restarted.Game;
            var eligible = game.Save.EvaluateOfflineInterval(game.Binding, game.Session.Current.Gameplay.State.Stamp, restarted.Basis, ordinal, game.Policy);
            return Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(eligible)));
        }

        private sealed class Restarted
        {
            internal Restarted(Scenario game)
            {
                Game = game;
                game.Session.Published += _ => Notifications++;
            }

            internal Scenario Game { get; }
            internal ProgressSaveRecovery.Result Basis { get; set; }
            internal int Notifications { get; private set; }
        }
    }
}
