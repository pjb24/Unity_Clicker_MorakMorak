using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameplayQueryTests
    {
        [Test]
        public void BasicQuery_UsesSameRevisionAndExactPricesWithoutStatisticsFeature()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            GameplayQuerySnapshot result = GameplayModelTestData.Valid(new GameplayQuery(data.States, data.Catalog).Read(data.Initial, data.Availability, new NumericBudget()));
            Assert.That(result.Source.State.Stamp, Is.SameAs(data.Stamp));
            Assert.That(result.Source.Facts.Stamp, Is.SameAs(data.Stamp));
            Assert.That(result.Automations[0].Price.Value.ToString(), Is.EqualTo("10/1"));
            Assert.That(result.Automations[1].Price.Value.ToString(), Is.EqualTo("100/1"));
            Assert.That(result.Automations[2].Price.Value.ToString(), Is.EqualTo("1000/1"));
            Assert.That(result.DefinitionProductionRate.Value.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Availability.Features[data.Feature("GrowthStatistics")].IsAvailable, Is.False);
        }

        [TestCase(true, true, "37/1")]
        [TestCase(false, true, "0/1")]
        [TestCase(true, false, "37/1")]
        public void DefinitionRateAndAllowedRate_AreDifferentFromPurchasingPermission(bool production, bool purchase, string allowed)
        {
            GameplayModelTestData data = new GameplayModelTestData(2, 3, 1, production, purchase);
            GameplayQuerySnapshot result = GameplayModelTestData.Valid(new GameplayQuery(data.States, data.Catalog).Read(data.Initial, data.Availability, new NumericBudget()));
            Assert.That(result.DefinitionProductionRate.Value.ToString(), Is.EqualTo("37/1"));
            Assert.That(result.AllowedProductionRate.Value.ToString(), Is.EqualTo(allowed));
            Assert.That(result.Automations[0].PurchaseAccess.IsAvailable, Is.EqualTo(purchase && production));
            Assert.That(result.Automations[0].ProductionAccess.IsAvailable, Is.EqualTo(production));
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("0/1"));
        }

        [Test]
        public void PriceIndexOutsideApiRange_IsAnExplicitRowErrorAndDoesNotInvalidateBalance()
        {
            GameplayModelTestData data = new GameplayModelTestData();
            BigInteger n = new BigInteger(2147483648L);
            GameStateSnapshot state = data.State(data.Stamp, ExactValue.Zero, new AutomationState("automation-0001", n, n, new[] { data.Group(n) }));
            FactSnapshot facts = data.Facts(data.Stamp, 1, spent: ExactValue.One,
                replacements: new[] { new AutomationFacts("automation-0001", n, ExactValue.One, ExactValue.Zero, 0) });
            GameplaySnapshot source = GameplayModelTestData.Valid(data.States.Validate(state, facts, new NumericBudget()));
            GameplayQuerySnapshot result = GameplayModelTestData.Valid(new GameplayQuery(data.States, data.Catalog).Read(source, data.Availability, new NumericBudget()));
            ConfigurationTestData.Error(result.Automations[0].Price, "InvalidPurchaseIndex");
            Assert.That(result.Automations[1].Price.Value.ToString(), Is.EqualTo("100/1"));
            Assert.That(result.Source.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(result.Source.State.Automations[0].PurchaseIndex, Is.EqualTo(n));
        }

        [Test]
        public void RateOverflow_IsNotDisplayedAsZeroOrContinuousPayout()
        {
            string count = "1" + new string('0', 4095);
            GameplayModelTestData data = new GameplayModelTestData(firstYield: "10", initialCount: count);
            GameplayQuerySnapshot result = GameplayModelTestData.Valid(new GameplayQuery(data.States, data.Catalog).Read(data.Initial, data.Availability, new NumericBudget()));
            ConfigurationTestData.Error(result.Automations[0].ProductionRate, "NumericLimitExceeded");
            ConfigurationTestData.Error(result.DefinitionProductionRate, "NumericLimitExceeded");
            ConfigurationTestData.Error(result.AllowedProductionRate, "NumericLimitExceeded");
            Assert.That(data.Initial.State.Balance.ToString(), Is.EqualTo("0/1"));
            Assert.That(data.Initial.Facts.ProductionAcquired.ToString(), Is.EqualTo("0/1"));
        }

        [Test]
        public void DifferentEvaluationOrMissingItem_CannotProduceMixedQuery()
        {
            GameplayModelTestData first = new GameplayModelTestData();
            GameplayModelTestData second = new GameplayModelTestData();
            GameplayQuery query = new GameplayQuery(first.States, first.Catalog);
            ConfigurationTestData.Error(query.Read(first.Initial, second.Availability, new NumericBudget()), "StaleFeatureEvaluation");
            FeatureAvailabilitySnapshot missing = new FeatureAvailabilitySnapshot(first.Availability.Stamp, true,
                new Dictionary<string, FeatureAvailabilityState>(first.Availability.Features), 0, new FeatureItemAvailabilityState[0]);
            ConfigurationTestData.Error(query.Read(first.Initial, missing, new NumericBudget()), "UnknownItemRequirement");
            Dictionary<string, FeatureAvailabilityState> brokenFeatures = new Dictionary<string, FeatureAvailabilityState>(first.Availability.Features);
            brokenFeatures[first.Feature("AutomaticProduction")] = null;
            var broken = new FeatureAvailabilitySnapshot(first.Availability.Stamp, true, brokenFeatures, 0, first.Availability.Items);
            ConfigurationTestData.Error(query.Read(first.Initial, broken, new NumericBudget()), "UnknownFeature");
        }
    }
}
