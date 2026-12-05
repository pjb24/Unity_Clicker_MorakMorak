using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class GameplayQuery
    {
        private readonly GameplayStateValidator _states;
        private readonly string _purchaseFeature;
        private readonly string _productionFeature;

        public GameplayQuery(GameplayStateValidator states, FeatureCatalog catalog)
        {
            if (states == null || catalog == null)
            {
                throw new ArgumentNullException("query dependencies");
            }

            _states = states;
            _purchaseFeature = Feature(catalog, "AutomationPurchase");
            _productionFeature = Feature(catalog, "AutomaticProduction");
        }

        public FeatureValidationResult<GameplayQuerySnapshot> Read(GameplaySnapshot snapshot, FeatureAvailabilitySnapshot availability, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                NumericPolicy numbers = new NumericPolicy(budget);
                GameplayModelRules.Require(snapshot != null && availability != null, "InvalidGameplayInput", "query");
                GameplaySnapshot source = _states.CheckPair(snapshot.State, snapshot.Facts, numbers);
                GameplayModelRules.Require(ReferenceEquals(source.State.Stamp.Evaluation, availability.Stamp), "StaleFeatureEvaluation", "query.availability");
                GameplayModelRules.Require(availability.Features.ContainsKey(_purchaseFeature) && availability.Features[_purchaseFeature] != null
                    && availability.Features.ContainsKey(_productionFeature) && availability.Features[_productionFeature] != null,
                    "UnknownFeature", "query.availability");
                List<AutomationQuery> rows = new List<AutomationQuery>();
                FeatureValidationResult<ExactValue> all = FeatureValidationResult<ExactValue>.Success(ExactValue.Zero);
                FeatureValidationResult<ExactValue> allowed = FeatureValidationResult<ExactValue>.Success(ExactValue.Zero);
                foreach (AutomationState row in source.State.Automations)
                {
                    PrototypePolicySnapshot.Automation definition = _states.Policy.Automations[row.ContentId];
                    FeatureItemAvailabilityState purchase = Item(availability, _purchaseFeature, row.ContentId);
                    FeatureItemAvailabilityState production = Item(availability, _productionFeature, row.ContentId);
                    FeatureValidationResult<ExactValue> price = GameplayModelRules.Result(() => PrototypePolicyMath.Price(definition, row.PurchaseIndex, budget));
                    FeatureValidationResult<ExactValue> rate = GameplayModelRules.Result(() => numbers.Divide(numbers.Multiply(
                        GameplayModelRules.CountValue(row.Owned, numbers), definition.Production), definition.PeriodSeconds));
                    all = Add(all, rate, numbers);
                    if (production.IsAvailable && availability.Features[_productionFeature].IsAvailable)
                    {
                        allowed = Add(allowed, rate, numbers);
                    }

                    rows.Add(new AutomationQuery(row.ContentId, row.Owned, row.PurchaseIndex, definition.Production, definition.PeriodSeconds,
                        price, rate, purchase, production));
                }

                return new GameplayQuerySnapshot(source, availability, rows, all, allowed);
            });
        }

        private static FeatureValidationResult<ExactValue> Add(FeatureValidationResult<ExactValue> total, FeatureValidationResult<ExactValue> value, NumericPolicy numbers)
        {
            if (!total.IsValid)
            {
                return total;
            }

            if (!value.IsValid)
            {
                return value;
            }

            return GameplayModelRules.Result(() => numbers.Add(total.Value, value.Value));
        }

        private static FeatureItemAvailabilityState Item(FeatureAvailabilitySnapshot availability, string owner, string contentId)
        {
            FeatureItemAvailabilityState found = null;
            foreach (FeatureItemAvailabilityState item in availability.Items)
            {
                if (item != null && item.Requirement.OwnerFeatureId == owner && item.Requirement.ContentId == contentId && item.Requirement.AreaKey == null)
                {
                    GameplayModelRules.Require(found == null, "DuplicateItemRequirement", "query.item", contentId);
                    found = item;
                }
            }

            GameplayModelRules.Require(found != null, "UnknownItemRequirement", "query.item", contentId);
            return found;
        }

        private static string Feature(FeatureCatalog catalog, string role)
        {
            foreach (FeatureDefinition definition in catalog.Definitions.Values)
            {
                if (definition.DocumentName == role)
                {
                    return definition.Id;
                }
            }

            throw new ArgumentException("Missing gameplay feature role: " + role);
        }
    }
}
