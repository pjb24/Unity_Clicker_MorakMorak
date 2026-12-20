using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class OfflineProductionModel
    {
        private readonly GameplayStateValidator _states;

        public OfflineProductionModel(GameplayStateValidator states)
        {
            _states = states ?? throw new ArgumentNullException(nameof(states));
        }

        public FeatureValidationResult<OfflineProductionProjection> Calculate(GameplaySnapshot before,
            IReadOnlyList<string> approvedIds, ExactValue duration, ExactValue rate, NumericBudget budget)
        {
            return Calculate(before, approvedIds, duration, rate, null, null, budget);
        }

        // A failed effect verification holds the calculation. A null result represents a source with no effect state.
        public FeatureValidationResult<OfflineProductionProjection> CalculateAtSimulation(GameplaySnapshot before,
            IReadOnlyList<string> approvedIds, ExactValue duration, ExactValue rate, ExactValue simulation,
            FeatureValidationResult<VerifiedOfflineEffects> effects, NumericBudget budget)
        {
            if (simulation == null || simulation.Numerator.Sign < 0)
            {
                return FeatureValidationResult<OfflineProductionProjection>.Failure(new FeatureDiagnostic("InvalidDuration", VerifiedOfflineEffects.Field));
            }
            if (effects != null && !effects.IsValid)
            {
                return FeatureValidationResult<OfflineProductionProjection>.Failure(effects.Error);
            }
            return Calculate(before, approvedIds, duration, rate, simulation, effects == null ? null : effects.Value, budget);
        }

        private FeatureValidationResult<OfflineProductionProjection> Calculate(GameplaySnapshot before, IReadOnlyList<string> approvedIds,
            ExactValue duration, ExactValue rate, ExactValue simulation, VerifiedOfflineEffects effects, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                const string field = "offline.production";
                GameplayModelRules.Require(before != null && approvedIds != null, "InvalidProductionRequest", field);
                GameplayModelRules.Require(duration != null && duration.Numerator.Sign >= (simulation == null ? 1 : 0), "InvalidDuration", field);
                GameplayModelRules.Require(rate != null && rate.Numerator.Sign >= 0, "InvalidOfflinePolicy", field);
                GameplayModelRules.Require(approvedIds.Count <= PrototypePolicyLimits.MaximumAutomations,
                    "GameplayCollectionLimitExceeded", field);
                var numbers = new NumericPolicy(budget);
                var source = _states.CheckPair(before.State, before.Facts, numbers);
                GameplayModelRules.Require(effects == null || effects.Matches(source.State.Stamp, simulation),
                    "OfflineEffectEvidenceMismatch", VerifiedOfflineEffects.Field);
                var end = simulation == null ? null : numbers.Add(simulation, duration);
                var timers = ReadTimers(effects, end, numbers);
                var allowed = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in approvedIds)
                {
                    GameplayModelRules.Require(id != null && _states.Policy.Automations.ContainsKey(id), "UnknownContentReference", field, id);
                    GameplayModelRules.Require(allowed.Add(id), "DuplicateGameplayContent", field, id);
                }

                var automations = new List<AutomationState>(source.State.Automations);
                var items = new List<OfflineProductionProjection.Item>();
                var acquired = ExactValue.Zero;
                for (int index = 0; index < automations.Count; index++)
                {
                    var row = automations[index];
                    if (duration.Equals(ExactValue.Zero) || row.Owned.IsZero || !allowed.Contains(row.ContentId)) { continue; }

                    var group = row.Groups[0];
                    var windows = effects == null ? null : effects.ForAutomation(row.ContentId);
                    var item = windows == null || windows.Count == 0
                        ? PrototypePolicyMath.OfflineProduction(_states.Policy.Automations[row.ContentId],
                            group.Progress, duration, row.Owned, budget, rate, group.Period)
                        : OfflineEffectProduction.Calculate(group, simulation, end, windows, rate, numbers);
                    var after = new ProductionGroup(group.AutomationId, group.ResourceId, group.DefinitionIdentity,
                        group.Quantity, group.Period, group.Production, item.Progress);
                    automations[index] = new AutomationState(row.ContentId, row.Owned, row.PurchaseIndex, new[] { after });
                    acquired = numbers.Add(acquired, item.Delta.Produced);
                    items.Add(item);
                }
                return new OfflineProductionProjection(automations, items, acquired, numbers.Add(source.State.Balance, acquired), end, timers);
            });
        }

        private IReadOnlyList<OfflineProductionEffect.Timer> ReadTimers(VerifiedOfflineEffects effects, ExactValue end, NumericPolicy numbers)
        {
            if (effects == null) { return Array.Empty<OfflineProductionEffect.Timer>(); }
            var time = new TimePolicy(numbers);
            var timers = new List<OfflineProductionEffect.Timer>();
            foreach (var effect in effects.Records)
            {
                GameplayModelRules.Require(_states.Policy.Automations.ContainsKey(effect.AutomationId),
                    "UnknownContentReference", VerifiedOfflineEffects.Field, effect.AutomationId);
                var duration = numbers.Subtract(effect.Expires, effect.Start);
                var timer = time.Timer(effect.Start, duration, end);
                timers.Add(new OfflineProductionEffect.Timer(effect, timer.Status, timer.Remaining));
            }
            return timers;
        }
    }
}
