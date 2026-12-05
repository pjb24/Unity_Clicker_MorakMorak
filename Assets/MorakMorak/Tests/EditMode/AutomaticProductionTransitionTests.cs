using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AutomaticProductionTransitionTests
    {
        [TestCase("999/1000", "0/1", "999/1000", 0)]
        [TestCase("1", "1/1", "0/1", 1)]
        [TestCase("1001/1000", "1/1", "1/1000", 1)]
        [TestCase("1000000000000000000000000000000", "1000000000000000000000000000000/1", "0/1", 0)]
        public void ExactCycleBoundaryAndLongInterval_UseQuotientAndRemainder(string duration, string amount, string progress, int smallCycles)
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, duration));
            var result = data.Advance(data.Initial, time);
            Assert.That(result.Gameplay.Acquired.ToString(), Is.EqualTo(amount));
            Assert.That(result.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo(progress));
            Assert.That(result.Gameplay.Snapshot.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(ProductionTransitionTestData.N(amount).Numerator));
            Assert.That(result.Time.Simulation, Is.EqualTo(ProductionTransitionTestData.N(duration)));
            Assert.That(result.Time.Pending.Count, Is.EqualTo(0));
            Assert.That(result.Time.LastCompletedReceipt, Is.EqualTo(1));
            Assert.That(time.Pending.Count, Is.EqualTo(1));
            Assert.That(data.Initial.State.Balance, Is.EqualTo(ExactValue.Zero));
            if (smallCycles > 0)
            {
                Assert.That(result.Gameplay.Delta.Entries[0].Completed, Is.EqualTo(new BigInteger(smallCycles)));
            }
        }

        [Test]
        public void FractionalPeriodYieldAndQuantity_AreExact()
        {
            var data = new ProductionTransitionTestData(3, period: "3/2", yield: "2/5");
            var result = data.Advance(data.Initial, data.Queue(data.Initial, data.Segment(data.Initial, 1, "19/4")));
            Assert.That(result.Gameplay.Acquired.ToString(), Is.EqualTo("18/5"));
            Assert.That(result.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("1/4"));
            Assert.That(result.Gameplay.Snapshot.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(new BigInteger(9)));
        }

        [Test]
        public void IndependentTypes_SettleTheirOwnPeriodsAndYields()
        {
            var data = new ProductionTransitionTestData(1, 1, 1);
            var result = data.Advance(data.Initial, data.Queue(data.Initial, data.Segment(data.Initial, 1, "11/2")));
            Assert.That(result.Gameplay.Acquired.ToString(), Is.EqualTo("125/1"));
            Assert.That(result.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("1/2"));
            Assert.That(result.Gameplay.Snapshot.State.Automations[1].Groups[0].Progress.ToString(), Is.EqualTo("3/2"));
            Assert.That(result.Gameplay.Snapshot.State.Automations[2].Groups[0].Progress.ToString(), Is.EqualTo("1/2"));
        }

        [Test]
        public void SplitPartialReceipt_EqualsWholeAndPreservesExactPendingRemainder()
        {
            var data = new ProductionTransitionTestData();
            var source = data.Queue(data.Initial, data.Segment(data.Initial, 1, "17/5"));
            var whole = data.Advance(data.Initial, source);
            var first = data.Advance(data.Initial, source, duration: "2/5");
            Assert.That(first.Time.HeadConsumed.ToString(), Is.EqualTo("2/5"));
            Assert.That(first.Time.LastCompletedReceipt, Is.EqualTo(0));
            Assert.That(first.Time.Pending[0].Duration.ToString(), Is.EqualTo("17/5"));
            var second = data.Advance(first.Gameplay.Snapshot, first.Time);
            Assert.That(second.Gameplay.Snapshot.State.Balance, Is.EqualTo(whole.Gameplay.Snapshot.State.Balance));
            Assert.That(second.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress, Is.EqualTo(whole.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress));
            Assert.That(second.Gameplay.Snapshot.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(whole.Gameplay.Snapshot.Facts.Automations[0].CompletedUnitCycles));
            Assert.That(second.Time.Simulation, Is.EqualTo(whole.Time.Simulation));
            Assert.That(second.Time.HeadConsumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(second.Time.Pending.Count, Is.EqualTo(0));
        }

        [Test]
        public void MultipleReceipts_EqualSeparateSettlements()
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "2/5"), data.Segment(data.Initial, 2, "7/5"));
            var batch = data.Advance(data.Initial, time, 2);
            var first = data.Advance(data.Initial, time);
            var second = data.Advance(first.Gameplay.Snapshot, first.Time);
            Assert.That(batch.Gameplay.Snapshot.State.Balance, Is.EqualTo(second.Gameplay.Snapshot.State.Balance));
            Assert.That(batch.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("4/5"));
            Assert.That(batch.Time.LastCompletedReceipt, Is.EqualTo(2));
            Assert.That(second.Time.Simulation, Is.EqualTo(batch.Time.Simulation));
        }

        [Test]
        public void PurchaseBetweenSegments_PreservesKindProgressAndPaysAllUnitsAtNextBoundary()
        {
            var data = new ProductionTransitionTestData();
            var funded = data.Funded("10");
            var first = data.Advance(funded, data.Queue(funded, data.Segment(funded, 1, "2/5")));
            var buy = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(first.Gameplay.Snapshot,
                new PurchaseAutomationCommand(first.Gameplay.Snapshot.State.Stamp, "automation-0001", ExactValue.One), new NumericBudget()));
            Assert.That(buy.Snapshot.State.Balance, Is.EqualTo(ExactValue.Zero));
            var afterTime = new SessionTimeState(buy.Snapshot.State.Stamp, first.Time.ActivePlay, first.Time.Simulation, 1, ExactValue.Zero,
                new[] { data.Segment(buy.Snapshot, 2, "3/5") });
            var second = data.Advance(buy.Snapshot, afterTime);
            Assert.That(second.Gameplay.Acquired.ToString(), Is.EqualTo("2/1"));
            var groups = second.Gameplay.Snapshot.State.Automations[0].Groups;
            Assert.That(groups.Count, Is.EqualTo(1));
            Assert.That(groups[0].Progress, Is.EqualTo(ExactValue.Zero));
            Assert.That(groups[0].Quantity, Is.EqualTo(new BigInteger(2)));
            Assert.That(second.Gameplay.Snapshot.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(new BigInteger(2)));
            var nextTime = GameplayModelTestData.Valid(new SessionTimeModel(data.Policy).Append(second.Time, data.Segment(second.Gameplay.Snapshot, 3, "2/5"), new NumericBudget()));
            var third = data.Advance(second.Gameplay.Snapshot, nextTime);
            Assert.That(third.Gameplay.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(third.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("2/5"));
            Assert.That(third.Gameplay.Snapshot.State.Balance.ToString(), Is.EqualTo("2/1"));
        }

        [Test]
        public void UnownedInterval_DoesNotCreateGroupsOrRetroactiveProduction()
        {
            var data = new ProductionTransitionTestData(0);
            var funded = data.Funded("10");
            var elapsed = data.Advance(funded, data.Queue(funded, data.Segment(funded, 1, "100")));
            Assert.That(elapsed.Gameplay.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(elapsed.Gameplay.Delta.Entries.Count, Is.EqualTo(0));
            Assert.That(elapsed.Gameplay.Snapshot.State.Automations[0].Groups.Count, Is.EqualTo(0));
            var buy = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(elapsed.Gameplay.Snapshot,
                new PurchaseAutomationCommand(elapsed.Gameplay.Snapshot.State.Stamp, "automation-0001", ExactValue.One), new NumericBudget()));
            Assert.That(buy.Snapshot.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
            Assert.That(buy.Snapshot.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
        }

        [TestCase(GameplayTimeRoute.GameplayPause)]
        [TestCase(GameplayTimeRoute.Suspended)]
        public void ExcludedInterval_PreservesProgressAndEarlierPending(GameplayTimeRoute route)
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "2/5"), data.Segment(data.Initial, 2, "100", route), data.Segment(data.Initial, 3, "3/5"));
            var result = data.Advance(data.Initial, time, 3);
            Assert.That(result.Gameplay.Acquired, Is.EqualTo(ExactValue.One));
            Assert.That(result.Time.ActivePlay, Is.EqualTo(ExactValue.One));
            Assert.That(result.Time.Simulation, Is.EqualTo(ExactValue.One));
            Assert.That(result.Time.LastCompletedReceipt, Is.EqualTo(3));
            Assert.That(result.Gameplay.Snapshot.State.Automations[0].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void BlockedConsumer_DoesNotAccrueButOtherTypeAndSimulationContinue()
        {
            var data = new ProductionTransitionTestData(1, 1);
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "2/5"),
                data.Segment(data.Initial, 2, "10", ids: new[] { "automation-0002" }), data.Segment(data.Initial, 3, "3/5"));
            var result = data.Advance(data.Initial, time, 3);
            Assert.That(result.Gameplay.Snapshot.Facts.Automations[0].Produced, Is.EqualTo(ExactValue.One));
            Assert.That(result.Gameplay.Snapshot.Facts.Automations[1].Produced.ToString(), Is.EqualTo("50/1"));
            Assert.That(result.Time.Simulation.ToString(), Is.EqualTo("11/1"));
        }

        [Test]
        public void SmallProduction_IsPreservedAtLargeBalance()
        {
            var data = new ProductionTransitionTestData(yield: "1/1000");
            BigInteger amount = BigInteger.Pow(10, 1000);
            var before = data.Funded(amount.ToString());
            var result = data.Advance(before, data.Queue(before, data.Segment(before, 1, "1")));
            Assert.That(result.Gameplay.Snapshot.State.Balance, Is.EqualTo(ExactValue.Create(amount * 1000 + 1, 1000)));
            Assert.That(result.Gameplay.Snapshot.Facts.ProductionAcquired.ToString(), Is.EqualTo("1/1000"));
        }

        [Test]
        public void ExpiryProductionInput_OrderUsesExistingPolicyAndPurchaseSeesSettledProduction()
        {
            var numbers = new NumericPolicy(new NumericBudget());
            var ordered = new TimePolicy(numbers).OrderEvents(new[] {
                new TimePolicy.TimedEvent(ExactValue.One, "Input", 1, "buy"),
                new TimePolicy.TimedEvent(ExactValue.One, "Production", 3, "production"),
                new TimePolicy.TimedEvent(ExactValue.One, "Expire", 5, "expiry") });
            Assert.That(ordered[0].Kind, Is.EqualTo("Expire"));
            Assert.That(ordered[1].Kind, Is.EqualTo("Production"));
            Assert.That(ordered[2].Kind, Is.EqualTo("Input"));
            var data = new ProductionTransitionTestData();
            var funded = data.Funded("9");
            var production = data.Advance(funded, data.Queue(funded, data.Segment(funded, 1, "1")));
            var buy = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(production.Gameplay.Snapshot,
                new PurchaseAutomationCommand(production.Gameplay.Snapshot.State.Stamp, "automation-0001", ExactValue.One), new NumericBudget()));
            Assert.That(buy.Snapshot.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(buy.Snapshot.State.Automations[0].Groups.Count, Is.EqualTo(1));
            Assert.That(buy.Snapshot.State.Automations[0].Groups[0].Quantity, Is.EqualTo(new BigInteger(2)));
            Assert.That(buy.Snapshot.Facts.ProductionAcquired, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void LaterGroupOverflow_DiscardsWholeCandidateAndCanRetryExactPrefix()
        {
            string maximum = new string('9', 4096);
            var data = new ProductionTransitionTestData(1, 1, secondYield: maximum);
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "2"));
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(data.Initial, time, data.Command(data.Initial, time), new NumericBudget()), "NumericLimitExceeded");
            Assert.That(data.Initial.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Initial.State.Automations[1].Groups[0].Progress, Is.EqualTo(ExactValue.Zero));
            Assert.That(time.LastCompletedReceipt, Is.EqualTo(0));
            var small = data.Advance(data.Initial, time, duration: "1/2");
            Assert.That(small.Gameplay.Acquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(small.Time.HeadConsumed.ToString(), Is.EqualTo("1/2"));
        }

        [Test]
        public void SharedBudgetFailure_PreservesStateFactsAndPendingForRetry()
        {
            var data = new ProductionTransitionTestData();
            var time = data.Queue(data.Initial, data.Segment(data.Initial, 1, "1"));
            var handler = new AutomaticProductionTransition(data.States);
            var command = data.Command(data.Initial, time);
            var probe = new NumericBudget();
            GameplayModelTestData.Valid(handler.CreateCandidate(data.Initial, time, command, probe));
            var exact = Prefilled(NumericBudget.MaximumOperations - probe.Operations);
            GameplayModelTestData.Valid(handler.CreateCandidate(data.Initial, time, command, exact));
            Assert.That(exact.Operations, Is.EqualTo(NumericBudget.MaximumOperations));
            var shortBudget = Prefilled(NumericBudget.MaximumOperations - probe.Operations + 1);
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, time, command, shortBudget), "OperationBudgetExceeded");
            Assert.That(time.Pending.Count, Is.EqualTo(1));
            Assert.That(time.HeadConsumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Initial.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(data.Advance(data.Initial, time).Gameplay.Acquired, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ChangedPeriod_IsRejectedWithoutConsumingTime()
        {
            var data = new ProductionTransitionTestData();
            var rows = new List<AutomationState>(data.Initial.State.Automations);
            var group = rows[0].Groups[0];
            rows[0] = new AutomationState(group.AutomationId, 1, 0, new[] { new ProductionGroup(group.AutomationId, group.ResourceId,
                group.DefinitionIdentity, 1, ProductionTransitionTestData.N("2"), group.Production, group.Progress) });
            var before = new GameplaySnapshot(new GameStateSnapshot(data.Initial.State.Stamp, data.Policy.ResourceId, ExactValue.Zero, rows), data.Initial.Facts);
            var time = data.Queue(before, data.Segment(before, 1, "1"));
            ConfigurationTestData.Error(new AutomaticProductionTransition(data.States).CreateCandidate(before, time, data.Command(before, time), new NumericBudget()), "UnsupportedPeriodTransition");
            Assert.That(time.LastCompletedReceipt, Is.EqualTo(0));
        }

        private static NumericBudget Prefilled(int count)
        {
            var result = new NumericBudget();
            for (int index = 0; index < count; index++)
            {
                result.Consume();
            }
            return result;
        }
    }
}
