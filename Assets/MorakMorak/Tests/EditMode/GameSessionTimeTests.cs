using System.Numerics;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameSessionTimeTests
    {
        [Test]
        public void ObserveOnly_LeavesPublishedRootUnchangedAndAdvanceCommitsWholePrefixOnce()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            var before = data.Session.Current;
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 2000;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Observe());
            Assert.That(data.Session.Current, Is.SameAs(before));
            Assert.That(before.Simulation, Is.EqualTo(ExactValue.Zero));
            int publications = 0;
            data.Session.Published += current => publications++;
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(publications, Is.EqualTo(1));
            Assert.That(data.Session.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
            Assert.That(data.Session.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo("2/1"));
            Assert.That(data.Session.Current.Simulation.ToString(), Is.EqualTo("2/1"));
            Assert.That(data.Session.Current.LastCompletedReceipt, Is.EqualTo(2));
            var done = data.Session.Current;
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current, Is.SameAs(done));
            Assert.That(publications, Is.EqualTo(1));
        }

        [Test]
        public void FailedSettlement_DoesNotReobserveOldElapsedAndFreshRetryPaysExactlyOnce()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 2000;
            GameSessionTestData.Success(data.Session.Observe());
            var before = data.Session.Current;
            var exhausted = new NumericBudget();
            for (int count = 0; count < NumericBudget.MaximumOperations; count++) { exhausted.Consume(); }
            GameSessionTestData.Error(data.Session.Advance(budget: exhausted), "OperationBudgetExceeded");
            Assert.That(data.Session.Current, Is.SameAs(before));
            data.Source.Counter = 3000;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("3/1"));
            Assert.That(data.Session.Current.Simulation.ToString(), Is.EqualTo("3/1"));
            Assert.That(data.Session.Current.LastCompletedReceipt, Is.EqualTo(2));
        }

        [Test]
        public void InputSettlesProductionThenPublishesTap_WithOnlyInternalRevisionContinuation()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            GameSessionTestData.Success(data.Session.Observe());
            var admitted = data.Session.Current.Gameplay.State.Stamp;
            data.Source.Counter = 1000;
            var result = data.Session.Tap(admitted, 0);
            GameSessionTestData.Success(result);
            Assert.That(result.EntryRevision, Is.EqualTo(0));
            Assert.That(result.SettlementRevision, Is.EqualTo(1));
            Assert.That(result.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(2));
            Assert.That(result.InputPublished, Is.True);
            Assert.That(result.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
            Assert.That(result.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.One));
            Assert.That(result.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.One));
            GameSessionTestData.Error(data.Session.Tap(admitted, 1), "StaleSessionRevision");
        }

        [Test]
        public void FailedPurchase_DoesNotUndoSeparatelyPublishedProduction()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 1000;
            int publications = 0;
            data.Session.Published += current => publications++;
            var result = data.Buy(0);
            GameSessionTestData.Error(result, "InsufficientResource");
            Assert.That(result.EntryRevision, Is.EqualTo(0));
            Assert.That(result.SettlementRevision, Is.EqualTo(1));
            Assert.That(result.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(1));
            Assert.That(result.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(result.Current.Gameplay.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.Zero));
            Assert.That(publications, Is.EqualTo(1));
            GameSessionTestData.Error(data.Buy(0), "DuplicateGameCommand");
        }

        [Test]
        public void FailedProduction_BlocksInputAndAllowsExactPartialAdvance()
        {
            var data = new GameSessionTestData(firstOwned: 1, yield: new string('9', 4096));
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 2000;
            var before = data.Session.Current;
            GameSessionTestData.Error(data.Tap(0), "NumericLimitExceeded");
            Assert.That(data.Session.Current, Is.SameAs(before));
            Assert.That(data.Session.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            GameSessionTestData.Success(data.Session.Advance(1, GameplayModelTestData.N("1/2")));
            Assert.That(data.Session.Current.Simulation.ToString(), Is.EqualTo("1/2"));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Session.Current.LastCompletedReceipt, Is.EqualTo(0));
            var partial = data.Session.Current;
            GameSessionTestData.Error(data.Session.Advance(1), "NumericLimitExceeded");
            Assert.That(data.Session.Current, Is.SameAs(partial));
            GameSessionTestData.Error(data.Tap(0), "DuplicateGameCommand");
        }

        [TestCase("regression", "CounterRegression")]
        [TestCase("epoch", "ClockDomainMismatch")]
        [TestCase("frequency", "FrequencyChanged")]
        [TestCase("zero-frequency", "InvalidFrequency")]
        [TestCase("port", "InjectedClockFailure")]
        [TestCase("throw", "TimeSourceUnavailable")]
        public void ObservationFailure_PreservesAnchorAndOriginalDiagnostic(string kind, string code)
        {
            var data = new GameSessionTestData(firstOwned: 1);
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            if (kind == "regression") { data.Source.Counter = 500; }
            if (kind == "epoch") { data.Source.Epoch = "other"; }
            if (kind == "frequency") { data.Source.Frequency = 2000; }
            if (kind == "zero-frequency") { data.Source.Frequency = 0; }
            if (kind == "port") { data.Source.Failure = "InjectedClockFailure"; }
            if (kind == "throw") { data.Source.Throw = true; }
            var before = data.Session.Current;
            GameSessionTestData.Error(data.Session.Observe(), code);
            Assert.That(data.Session.Current, Is.SameAs(before));
            data.Source.Counter = 2000; data.Source.Epoch = "session-test"; data.Source.Frequency = 1000; data.Source.Failure = null; data.Source.Throw = false;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ExcessPendingPrefix_BlocksInputUntilExplicitAdvance()
        {
            var data = new GameSessionTestData();
            GameSessionTestData.Success(data.Session.Observe());
            for (int index = 1; index <= 129; index++)
            {
                data.Source.Counter = index;
                GameSessionTestData.Success(data.Session.Observe());
            }
            GameSessionTestData.Error(data.Tap(0), "PendingTimeNotSettled");
            Assert.That(data.Session.Current.Gameplay.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            GameSessionTestData.Success(data.Session.Advance(1));
            // Consume bounded exact prefixes without automatically replaying the failed input.
            for (int index = 0; index < 128; index++) { GameSessionTestData.Success(data.Session.Advance(1)); }
            Assert.That(data.Session.Current.Simulation.ToString(), Is.EqualTo("129/1000"));
            GameSessionTestData.Error(data.Tap(0), "DuplicateGameCommand");
            GameSessionTestData.Success(data.Tap(1));
        }

        [Test]
        public void PausedInterval_IsExcludedWithoutDeletingEarlierRunningPending()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 400;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(true));
            data.Source.Counter = 100400;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(false));
            data.Source.Counter = 101000;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void FailedPauseBoundary_LeavesExistingPendingSettleableAndBlocksNewTime()
        {
            var data = new GameSessionTestData(firstOwned: 1);
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Failure = "BoundaryClockFailure";
            GameSessionTestData.Error(data.Session.SetGameplayPaused(true), "BoundaryClockFailure");
            data.Source.Failure = null;
            GameSessionTestData.Error(data.Session.Observe(), "TimeSourceFaulted");
            GameSessionTestData.Error(data.Tap(0), "GameplayPaused");
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ProductionOff_AdvancesTimeWithoutPayingOrChangingProgress()
        {
            var data = new GameSessionTestData(firstOwned: 1, production: false);
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 2000;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Simulation.ToString(), Is.EqualTo("2/1"));
            Assert.That(data.Session.Current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Session.Current.Gameplay.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
        }
    }
}
