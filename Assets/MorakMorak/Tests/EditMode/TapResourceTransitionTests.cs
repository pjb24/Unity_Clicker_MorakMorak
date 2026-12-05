using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class TapResourceTransitionTests
    {
        [Test]
        public void ValidTap_ReturnsStateAndFactTogetherWithoutChangingInput()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            var result = GameplayModelTestData.Valid(new TapResourceTransition(data.States).CreateCandidate(
                data.Initial, new TapCommand(data.Initial.State.Stamp), new NumericBudget()));
            Assert.That(result.Acquired.ToString(), Is.EqualTo("1/1"));
            Assert.That(result.Spent.ToString(), Is.EqualTo("0/1"));
            Assert.That(result.Snapshot.State.Balance.ToString(), Is.EqualTo("1/1"));
            Assert.That(result.Snapshot.Facts.TapCount, Is.EqualTo(BigInteger.One));
            Assert.That(result.Snapshot.Facts.TapAcquired.ToString(), Is.EqualTo("1/1"));
            Assert.That(result.Snapshot.Facts.ProductionAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(result.Snapshot.State.Stamp.Revision, Is.EqualTo(1));
            Assert.That(result.Delta.Entries[0].Kind, Is.EqualTo(GameplayFactKind.Tap));
            Assert.That(result.Delta.After, Is.SameAs(result.Snapshot.State.Stamp));
            Assert.That(result.Input, Is.SameAs(data.Initial.State.Stamp));
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void NineThenTenTaps_ProduceIndependentExactCandidatesForFirstPurchase()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            TapResourceTransition tap = new TapResourceTransition(data.States);
            AutomationPurchaseTransition buy = new AutomationPurchaseTransition(data.States);
            GameplaySnapshot state = data.Initial;
            for (int count = 0; count < 9; count++)
            {
                state = GameplayModelTestData.Valid(tap.CreateCandidate(state, new TapCommand(state.State.Stamp), new NumericBudget())).Snapshot;
            }
            Assert.That(state.State.Balance.ToString(), Is.EqualTo("9/1"));
            ConfigurationTestData.Error(buy.CreateCandidate(state, data.Buy(state), new NumericBudget()), "InsufficientResource");
            Assert.That(state.Facts.TapCount, Is.EqualTo(new BigInteger(9)));
            state = GameplayModelTestData.Valid(tap.CreateCandidate(state, new TapCommand(state.State.Stamp), new NumericBudget())).Snapshot;
            var purchase = GameplayModelTestData.Valid(buy.CreateCandidate(state, data.Buy(state), new NumericBudget()));
            Assert.That(purchase.Snapshot.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(purchase.Snapshot.State.Automations[0].Owned, Is.EqualTo(BigInteger.One));
            Assert.That(purchase.Snapshot.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(purchase.Snapshot.Facts.TapCount, Is.EqualTo(new BigInteger(10)));
            Assert.That(purchase.Snapshot.Facts.PurchaseSpent.ToString(), Is.EqualTo("10/1"));
            Assert.That(purchase.Snapshot.Facts.ProductionAcquired.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.State.Stamp.Revision, Is.EqualTo(0));
        }

        [Test]
        public void LargeBalance_PreservesOneUnitTapExactly()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            BigInteger large = BigInteger.Pow(10, 1000);
            GameplaySnapshot before = data.History(ExactValue.Create(large, 1), large);
            var after = GameplayModelTestData.Valid(new TapResourceTransition(data.States).CreateCandidate(before,
                new TapCommand(before.State.Stamp), new NumericBudget()));
            Assert.That(after.Snapshot.State.Balance.Numerator, Is.EqualTo(large + 1));
            Assert.That(after.Snapshot.State.Balance.Denominator, Is.EqualTo(BigInteger.One));
            Assert.That(after.Snapshot.Facts.TapCount, Is.EqualTo(large + 1));
            Assert.That(before.State.Balance.Numerator, Is.EqualTo(large));
        }

        [TestCase("null-command", "InvalidTapRequest")]
        [TestCase("missing-expected", "StaleSessionRevision")]
        [TestCase("stale", "StaleSessionRevision")]
        [TestCase("foreign", "SessionOwnerMismatch")]
        [TestCase("evaluation", "SessionOwnerMismatch")]
        public void InvalidCommandContext_IsRejectedBeforeNumericWork(string kind, string code)
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            GameplayStamp expected = kind == "missing-expected" ? null : kind == "stale" ? data.At(1)
                : kind == "foreign" ? new GameplayStamp(new GameplayStamp.Scope(), data.Stamp.Evaluation, data.Stamp.DefinitionIdentity, 0)
                : kind == "evaluation" ? new GameplayStamp(data.Stamp.Owner,
                    new FeatureEvaluationStamp(data.Stamp.Evaluation.Configuration, new FeatureEvaluationStamp.Scope(), 1), data.Stamp.DefinitionIdentity, 0) : data.Initial.State.Stamp;
            TapCommand command = kind == "null-command" ? null : new TapCommand(expected);
            NumericBudget budget = new NumericBudget();
            ConfigurationTestData.Error(new TapResourceTransition(data.States).CreateCandidate(data.Initial, command, budget), code);
            Assert.That(budget.Operations, Is.EqualTo(0));
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
        }

        [Test]
        public void PriorCommandAgainstAcceptedCandidate_IsStaleButPureRecalculationHasNoSideEffects()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            TapResourceTransition tap = new TapResourceTransition(data.States);
            TapCommand command = new TapCommand(data.Initial.State.Stamp);
            var first = GameplayModelTestData.Valid(tap.CreateCandidate(data.Initial, command, new NumericBudget()));
            ConfigurationTestData.Error(tap.CreateCandidate(first.Snapshot, command, new NumericBudget()), "StaleSessionRevision");
            var recomputed = GameplayModelTestData.Valid(tap.CreateCandidate(data.Initial, command, new NumericBudget()));
            Assert.That(recomputed.Snapshot.State.Balance.ToString(), Is.EqualTo("1/1"));
            Assert.That(data.Initial.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void MaximumAmountOrRevision_FailsWithoutPartialTapRecord()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            TapResourceTransition tap = new TapResourceTransition(data.States);
            BigInteger maximum = BigInteger.Pow(10, 4096) - 1;
            GameplaySnapshot before = data.History(ExactValue.Create(maximum, 1), maximum);
            ConfigurationTestData.Error(tap.CreateCandidate(before, new TapCommand(before.State.Stamp), new NumericBudget()), "NumericLimitExceeded");
            Assert.That(before.Facts.TapCount, Is.EqualTo(maximum));
            GameplaySnapshot exhausted = data.History(ExactValue.Zero, 0, revision: long.MaxValue);
            ConfigurationTestData.Error(tap.CreateCandidate(exhausted, new TapCommand(exhausted.State.Stamp), new NumericBudget()), "SessionRevisionExhausted");
            Assert.That(exhausted.State.Stamp.Revision, Is.EqualTo(long.MaxValue));
        }

        [Test]
        public void SharedBudget_IsNotResetByStateOrRecordCandidateValidation()
        {
            GameplayTransitionTestData data = new GameplayTransitionTestData();
            TapResourceTransition tap = new TapResourceTransition(data.States);
            TapCommand command = new TapCommand(data.Initial.State.Stamp);
            NumericBudget measured = new NumericBudget();
            GameplayModelTestData.Valid(tap.CreateCandidate(data.Initial, command, measured));
            NumericBudget exact = Prefilled(NumericBudget.MaximumOperations - measured.Operations);
            Assert.That(tap.CreateCandidate(data.Initial, command, exact).IsValid, Is.True);
            Assert.That(exact.Operations, Is.EqualTo(1024));
            NumericBudget shortBudget = Prefilled(NumericBudget.MaximumOperations - measured.Operations + 1);
            ConfigurationTestData.Error(tap.CreateCandidate(data.Initial, command, shortBudget), "OperationBudgetExceeded");
            Assert.That(shortBudget.Operations, Is.EqualTo(1024));
            Assert.That(data.Initial.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
        }

        private static NumericBudget Prefilled(int operations)
        {
            NumericBudget budget = new NumericBudget();
            for (int index = 0; index < operations; index++) { budget.Consume(); }
            return budget;
        }
    }
}
