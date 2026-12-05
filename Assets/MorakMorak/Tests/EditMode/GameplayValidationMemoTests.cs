using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameplayValidationMemoTests
    {
        [Test]
        public void SameRequestProof_SurvivesObserverBudgetAndStillRejectsExhaustion()
        {
            var data = new GameplayModelTestData(); var budget = new NumericBudget();
            var valid = GameplayModelTestData.Valid(data.States.Validate(data.Initial.State, data.Initial.Facts, budget));
            while (budget.Operations < NumericBudget.MaximumOperations - 1) { budget.Consume(); }
            // A UI publication observer reads the same values with its own independent query budget.
            GameplayModelTestData.Valid(data.States.Validate(valid.State, valid.Facts, new NumericBudget()));
            GameplayModelTestData.Valid(data.States.Validate(valid.State, valid.Facts, budget));
            Assert.That(budget.Operations, Is.EqualTo(NumericBudget.MaximumOperations));
            ConfigurationTestData.Error(data.States.Validate(data.Initial.State, data.Initial.Facts, budget), "OperationBudgetExceeded");
        }
        [Test]
        public void ChangedStateOrFacts_NeverBorrowTheOtherPairsProof()
        {
            var data = new GameplayModelTestData(); var budget = new NumericBudget();
            var valid = GameplayModelTestData.Valid(data.States.Validate(data.Initial.State, data.Initial.Facts, budget));
            var badState = new GameStateSnapshot(valid.State.Stamp, valid.State.ResourceId, ExactValue.One, valid.State.Automations);
            ConfigurationTestData.Error(data.States.Validate(badState, valid.Facts, budget), "InconsistentGameState");
            var facts = valid.Facts;
            var badFacts = new FactSnapshot(facts.Stamp, facts.ResourceId, 1, facts.TapAcquired, facts.ProductionAcquired,
                facts.TotalAcquired, facts.PurchaseSpent, facts.Automations);
            ConfigurationTestData.Error(data.States.Validate(valid.State, badFacts, budget), "InconsistentGameState");
            GameplayModelTestData.Valid(data.States.Validate(valid.State, valid.Facts, budget));
        }
        [Test]
        public void AnotherBudgetOrDefinition_MustValidateIndependently()
        {
            var data = new GameplayModelTestData(); var budget = new NumericBudget();
            var valid = GameplayModelTestData.Valid(data.States.Validate(data.Initial.State, data.Initial.Facts, budget));
            var fresh = new NumericBudget();
            while (fresh.Operations < NumericBudget.MaximumOperations - 1) { fresh.Consume(); }
            ConfigurationTestData.Error(data.States.Validate(valid.State, valid.Facts, fresh), "OperationBudgetExceeded");
            var other = new GameplayStateValidator(data.Catalog, data.Policy, "other-definition");
            ConfigurationTestData.Error(other.Validate(valid.State, valid.Facts, budget), "StaleGameplayDefinition");
        }
    }
}
