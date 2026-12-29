using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AutomationPurchaseTransitionTests
    {
        [Test]
        public void RepeatedPurchases_UseCurrentIndexAndCommitAllFactsTogether()
        {
            var data = new GameplayTransitionTestData();
            var before = data.History(GameplayTransitionTestData.N("100"), 100);
            var state = before;
            var handler = new AutomationPurchaseTransition(data.States);
            string[] costs = { "10/1", "12/1", "14/1", "17/1" };
            foreach (string cost in costs)
            {
                var candidate = GameplayModelTestData.Valid(handler.CreateCandidate(state, data.Buy(state), new NumericBudget()));
                Assert.That(candidate.Spent.ToString(), Is.EqualTo(cost));
                Assert.That(candidate.Delta.Entries.Count, Is.EqualTo(1));
                Assert.That(candidate.Delta.Entries[0].Kind, Is.EqualTo(GameplayFactKind.AutomationPurchase));
                state = candidate.Snapshot;
            }
            Assert.That(state.State.Balance.ToString(), Is.EqualTo("47/1"));
            Assert.That(state.State.Automations[0].Owned, Is.EqualTo(new BigInteger(4)));
            Assert.That(state.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(4)));
            Assert.That(state.State.Automations[0].Groups.Count, Is.EqualTo(1));
            Assert.That(state.State.Automations[0].Groups[0].Quantity, Is.EqualTo(new BigInteger(4)));
            Assert.That(state.Facts.PurchaseSpent.ToString(), Is.EqualTo("53/1"));
            Assert.That(state.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
            Assert.That(before.State.Balance.ToString(), Is.EqualTo("100/1"));
            Assert.That(before.State.Stamp.Revision, Is.EqualTo(0));
        }

        [TestCase("25", "3/2", 0, "25/1")]
        [TestCase("25", "3/2", 1, "37/1")]
        [TestCase("25", "3/2", 2, "56/1")]
        [TestCase("3/2", "5/4", 0, "1/1")]
        [TestCase("3/2", "5/4", 1, "1/1")]
        [TestCase("3/2", "5/4", 2, "2/1")]
        public void AlternatePolicy_TruncatesTheComputedPrice(string price, string ratio, int n, string expected)
        {
            var data = new GameplayTransitionTestData(price, ratio);
            var before = data.History(GameplayTransitionTestData.N("100"), n == 0 ? 100 : 101, n);
            var candidate = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()));
            Assert.That(candidate.Spent.ToString(), Is.EqualTo(expected));
            Assert.That(candidate.Snapshot.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(n + 1)));
        }

        [TestCase("13999/1000", false, "0")]
        [TestCase("14", true, "0")]
        [TestCase("14001/1000", true, "1/1000")]
        public void ExactBoundary_RejectsOnlyShortage(string balance, bool succeeds, string remaining)
        {
            var data = new GameplayTransitionTestData();
            var before = data.History(GameplayTransitionTestData.N(balance), 15, 2);
            var result = new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget());
            if (succeeds)
            {
                Assert.That(GameplayModelTestData.Valid(result).Snapshot.State.Balance, Is.EqualTo(GameplayTransitionTestData.N(remaining)));
            }
            else
            {
                ConfigurationTestData.Error(result, "InsufficientResource");
            }
            Assert.That(before.State.Balance, Is.EqualTo(GameplayTransitionTestData.N(balance)));
            Assert.That(before.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(2)));
        }

        [Test]
        public void SubUnitPrice_PublishesAZeroCostPurchase()
        {
            var data = new GameplayTransitionTestData("4/5");
            var handler = new AutomationPurchaseTransition(data.States);
            var result = GameplayModelTestData.Valid(handler.CreateCandidate(data.Initial, data.Buy(data.Initial), new NumericBudget()));
            Assert.That(result.Spent, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Snapshot.Facts.PurchaseSpent, Is.EqualTo(ExactValue.Zero));
            Assert.That(result.Snapshot.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            var next = GameplayModelTestData.Valid(handler.CreateCandidate(result.Snapshot, data.Buy(result.Snapshot), new NumericBudget()));
            Assert.That(next.Snapshot.State.Automations[0].Owned, Is.EqualTo(new BigInteger(2)));
        }

        [Test]
        public void IntegerPurchasePrice_PreservesHistoricalFractionalSpend()
        {
            var data = new GameplayTransitionTestData(initialOwned: 2);
            var historicalSpend = ExactValue.Create(45, 2);
            var before = data.History(ExactValue.Create(39, 2), 42, firstN: 2,
                firstSpent: historicalSpend, firstProgress: "1/4");
            var handler = new AutomationPurchaseTransition(data.States);

            var candidate = GameplayModelTestData.Valid(handler.CreateCandidate(before, data.Buy(before), new NumericBudget()));

            Assert.That(candidate.Spent, Is.EqualTo(ExactValue.Create(14, 1)));
            Assert.That(candidate.Snapshot.State.Balance, Is.EqualTo(ExactValue.Create(11, 2)));
            var automation = candidate.Snapshot.State.Automations[0];
            Assert.That(automation.Owned, Is.EqualTo(new BigInteger(5)));
            Assert.That(automation.PurchaseIndex, Is.EqualTo(new BigInteger(3)));
            Assert.That(automation.Groups[0].Progress, Is.EqualTo(ExactValue.Create(1, 4)));
            var facts = candidate.Snapshot.Facts.Automations[0];
            Assert.That(facts.Purchases, Is.EqualTo(new BigInteger(3)));
            Assert.That(facts.Spent, Is.EqualTo(ExactValue.Create(73, 2)));
            Assert.That(candidate.Snapshot.Facts.PurchaseSpent, Is.EqualTo(ExactValue.Create(73, 2)));
            Assert.That(candidate.Delta.Entries.Count, Is.EqualTo(1));
            Assert.That(candidate.Delta.Entries[0].Amount, Is.EqualTo(ExactValue.Create(14, 1)));
            Assert.That(before.Facts.PurchaseSpent, Is.EqualTo(historicalSpend));
            Assert.That(before.State.Balance, Is.EqualTo(ExactValue.Create(39, 2)));
        }

        [Test]
        public void Types_HaveIndependentPurchaseIndices()
        {
            var data = new GameplayTransitionTestData();
            var state = data.History(GameplayTransitionTestData.N("1000"), 1000);
            var handler = new AutomationPurchaseTransition(data.States);
            foreach (string id in new[] { "automation-0001", "automation-0001", "automation-0002" })
            {
                state = GameplayModelTestData.Valid(handler.CreateCandidate(state, data.Buy(state, id), new NumericBudget())).Snapshot;
            }
            Assert.That(state.State.Balance.ToString(), Is.EqualTo("878/1"));
            Assert.That(state.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(2)));
            Assert.That(state.State.Automations[1].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(state.Facts.Automations[1].Spent.ToString(), Is.EqualTo("100/1"));
        }

        [Test]
        public void InitialOwned_IsIndependentOfPurchaseIndex()
        {
            var data = new GameplayTransitionTestData(initialOwned: 99);
            var before = data.History(GameplayTransitionTestData.N("10"), 10);
            var result = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()));
            Assert.That(result.Spent.ToString(), Is.EqualTo("10/1"));
            Assert.That(result.Snapshot.State.Automations[0].Owned, Is.EqualTo(new BigInteger(100)));
            Assert.That(result.Snapshot.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(result.Snapshot.State.Automations[0].Groups[0].Quantity, Is.EqualTo(new BigInteger(100)));
        }

        [TestCase("0")]
        [TestCase("2/5")]
        [TestCase("999/1000")]
        public void AdditionalPurchase_JoinsTheExistingKindCycleWithoutPayout(string progress)
        {
            var data = new GameplayTransitionTestData(initialOwned: 1);
            var before = data.History(GameplayTransitionTestData.N("10"), 10, firstProgress: progress);
            var result = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()));
            var groups = result.Snapshot.State.Automations[0].Groups;
            Assert.That(groups.Count, Is.EqualTo(1));
            Assert.That(groups[0].Progress, Is.EqualTo(GameplayTransitionTestData.N(progress)));
            Assert.That(groups[0].Quantity, Is.EqualTo(new BigInteger(2)));
            Assert.That(before.State.Automations[0].Groups[0].Progress, Is.EqualTo(GameplayTransitionTestData.N(progress)));
            Assert.That(result.Snapshot.Facts.ProductionAcquired, Is.EqualTo(ExactValue.Zero));
        }

        [TestCase(null, "InvalidPurchaseRequest")]
        [TestCase("0", "InvalidPurchaseRequest")]
        [TestCase("2", "InvalidPurchaseRequest")]
        [TestCase("-1", "InvalidCount")]
        [TestCase("1/2", "InvalidCount")]
        public void InvalidQuantity_ReturnsNoCandidate(string quantity, string error)
        {
            var data = new GameplayTransitionTestData();
            ExactValue amount = quantity == null ? null : quantity == "-1" ? ExactValue.Create(-1, 1) : GameplayTransitionTestData.N(quantity);
            var command = new PurchaseAutomationCommand(data.Stamp, "automation-0001", amount);
            ConfigurationTestData.Error(new AutomationPurchaseTransition(data.States).CreateCandidate(data.Initial, command, new NumericBudget()), error);
            Assert.That(data.Initial.State.Balance, Is.EqualTo(ExactValue.Zero));
        }

        [TestCase("2147483648", "InvalidPurchaseIndex")]
        [TestCase("5264", "NumericLimitExceeded")]
        public void InvalidPrice_FailsBeforeBalanceComparison(string index, string error)
        {
            var data = new GameplayTransitionTestData();
            var before = data.History(ExactValue.One, 2, BigInteger.Parse(index));
            ConfigurationTestData.Error(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()), error);
            Assert.That(before.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void NextPriceOverflow_DoesNotInvalidateSuccessfulCurrentPurchase()
        {
            var data = new GameplayTransitionTestData();
            BigInteger price = 10 * BigInteger.Pow(6, 5263) / BigInteger.Pow(5, 5263);
            BigInteger fund = price + 1;
            var before = data.History(ExactValue.Create(fund, 1), fund + 1, 5263, firstSpent: ExactValue.One);
            var result = GameplayModelTestData.Valid(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()));
            Assert.That(result.Spent, Is.EqualTo(ExactValue.Create(price, 1)));
            Assert.That(result.Snapshot.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(result.Snapshot.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(5264)));
            Assert.Throws<PolicyException>(() => PrototypePolicyMath.Price(data.Policy.Automations["automation-0001"], 5264, new NumericBudget()));
            Assert.That(result.Snapshot.State.Stamp.Revision, Is.EqualTo(1));
            Assert.That(before.State.Automations[0].PurchaseIndex, Is.EqualTo(new BigInteger(5263)));
        }

        [Test]
        public void LateFactOverflow_ReturnsNoPartialPurchase()
        {
            var data = new GameplayTransitionTestData("1");
            BigInteger maximum = BigInteger.Pow(10, 4096) - 1;
            var firstSpent = ExactValue.Create(maximum - 1, maximum);
            var secondSpent = ExactValue.Create(1, maximum);
            var before = data.History(ExactValue.One, 2, 1, 1, firstSpent, secondSpent);
            ConfigurationTestData.Error(new AutomationPurchaseTransition(data.States).CreateCandidate(before, data.Buy(before), new NumericBudget()), "NumericLimitExceeded");
            Assert.That(before.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(before.State.Automations[0].Owned, Is.EqualTo(BigInteger.One));
            Assert.That(before.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(before.Facts.Automations[0].Spent, Is.EqualTo(firstSpent));
            Assert.That(before.Facts.PurchaseSpent, Is.EqualTo(ExactValue.One));
            Assert.That(before.State.Stamp.Revision, Is.EqualTo(0));
        }

        [Test]
        public void WholePurchase_ConsumesOneSharedBudget()
        {
            var data = new GameplayTransitionTestData();
            var before = data.History(GameplayTransitionTestData.N("10"), 10);
            var handler = new AutomationPurchaseTransition(data.States);
            var probe = new NumericBudget();
            GameplayModelTestData.Valid(handler.CreateCandidate(before, data.Buy(before), probe));
            var exact = Prefilled(NumericBudget.MaximumOperations - probe.Operations);
            GameplayModelTestData.Valid(handler.CreateCandidate(before, data.Buy(before), exact));
            Assert.That(exact.Operations, Is.EqualTo(NumericBudget.MaximumOperations));
            var shortBudget = Prefilled(NumericBudget.MaximumOperations - probe.Operations + 1);
            ConfigurationTestData.Error(handler.CreateCandidate(before, data.Buy(before), shortBudget), "OperationBudgetExceeded");
            Assert.That(before.State.Balance.ToString(), Is.EqualTo("10/1"));
            Assert.That(before.Facts.PurchaseSpent, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void InvalidCommandAndRevision_ReturnNoCandidate()
        {
            var data = new GameplayTransitionTestData();
            var handler = new AutomationPurchaseTransition(data.States);
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, null, new NumericBudget()), "InvalidPurchaseRequest");
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, data.Buy(data.Initial, "automation-9999"), new NumericBudget()), "InvalidPurchaseRequest");
            ConfigurationTestData.Error(handler.CreateCandidate(data.Initial, new PurchaseAutomationCommand(data.At(1), "automation-0001", ExactValue.One), new NumericBudget()), "StaleSessionRevision");
            var last = data.History(GameplayTransitionTestData.N("10"), 10, revision: long.MaxValue);
            ConfigurationTestData.Error(handler.CreateCandidate(last, data.Buy(last), new NumericBudget()), "SessionRevisionExhausted");
            Assert.That(last.State.Balance.ToString(), Is.EqualTo("10/1"));
        }

        private static NumericBudget Prefilled(int operations)
        {
            var result = new NumericBudget();
            for (int index = 0; index < operations; index++)
            {
                result.Consume();
            }
            return result;
        }
    }
}
