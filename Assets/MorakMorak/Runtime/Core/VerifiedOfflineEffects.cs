using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Core.GameplayModelRules;

namespace MorakMorak.Core
{
    public sealed class VerifiedOfflineEffects
    {
        internal const int MaximumEffects = (TimePolicy.MaximumSegments - 1) / 2;
        internal const string Field = "offline.effects";
        private readonly GameplayStamp _stamp;
        private readonly ExactValue _simulation;
        private readonly Dictionary<string, List<OfflineProductionEffect>> _byAutomation;

        private VerifiedOfflineEffects(GameplayStamp stamp, ExactValue simulation, List<OfflineProductionEffect> records,
            Dictionary<string, List<OfflineProductionEffect>> byAutomation)
        {
            _stamp = stamp;
            _simulation = simulation;
            Records = records.AsReadOnly();
            _byAutomation = byAutomation;
        }

        internal IReadOnlyList<OfflineProductionEffect> Records { get; }

        // The feature that owns the effect supplies the independently confirmed timeline and its original evaluation.
        public static FeatureValidationResult<VerifiedOfflineEffects> Verify(GameplayStamp stamp, ExactValue simulation,
            IReadOnlyList<OfflineProductionEffect> recorded, IReadOnlyList<OfflineProductionEffect> confirmed,
            FeatureAvailabilitySnapshot original, FeatureAvailabilitySnapshot current, FeatureCatalog catalog, NumericBudget budget)
        {
            return Result(() =>
            {
                Require(stamp != null && simulation != null && simulation.Numerator.Sign >= 0
                    && recorded != null && confirmed != null && !ReferenceEquals(recorded, confirmed)
                    && original != null && current != null && catalog != null && ReferenceEquals(stamp.Evaluation, current.Stamp)
                    && original.Stamp.Configuration.GameId == current.Stamp.Configuration.GameId,
                    "OfflineEffectEvidenceMismatch", Field);
                Require(recorded.Count <= MaximumEffects && confirmed.Count <= MaximumEffects, "TimeBatchLimitExceeded", Field);
                Require(recorded.Count == confirmed.Count, "OfflineEffectEvidenceMismatch", Field);
                var witnesses = new Dictionary<string, OfflineProductionEffect>(StringComparer.Ordinal);
                foreach (var effect in confirmed)
                {
                    Require(effect != null && !string.IsNullOrWhiteSpace(effect.Id) && !witnesses.ContainsKey(effect.Id),
                        "OfflineEffectEvidenceMismatch", Field);
                    witnesses.Add(effect.Id, effect);
                }

                var numbers = new NumericPolicy(budget);
                var records = new List<OfflineProductionEffect>();
                var schedules = new Dictionary<string, List<OfflineProductionEffect>>(StringComparer.Ordinal);
                foreach (var effect in recorded)
                {
                    Require(effect != null && !string.IsNullOrWhiteSpace(effect.Id), "OfflineEffectEvidenceMismatch", Field);
                    Require(!string.IsNullOrWhiteSpace(effect.SourceVersion) && effect.DefinitionIdentity == stamp.DefinitionIdentity
                        && !string.IsNullOrWhiteSpace(effect.AutomationId),
                        "OfflineEffectEvidenceMismatch", Field, effect.Id);
                    Require(witnesses.TryGetValue(effect.Id, out var witness) && MatchesRecord(effect, witness),
                        "OfflineEffectEvidenceMismatch", Field, effect.Id);
                    witnesses.Remove(effect.Id);
                    Require(effect.FeatureId != null && catalog.Definitions.TryGetValue(effect.FeatureId, out var feature)
                        && feature.DocumentName == "ProductionBoost" && IsAvailable(original, effect.FeatureId)
                        && IsAvailable(current, effect.FeatureId), "UnsupportedOfflineEffect", Field, effect.Id);
                    Require(effect.Start != null && effect.Start.Numerator.Sign >= 0 && effect.Expires != null
                        && numbers.Compare(effect.Expires, effect.Start) > 0 && effect.Multiplier != null
                        && numbers.Compare(effect.Multiplier, ExactValue.One) > 0,
                        "InvalidOfflineEffect", Field, effect.Id);
                    if (!schedules.TryGetValue(effect.AutomationId, out var schedule))
                    {
                        schedule = new List<OfflineProductionEffect>();
                        schedules.Add(effect.AutomationId, schedule);
                    }
                    Require(schedule.Count == 0 || numbers.Compare(schedule[schedule.Count - 1].Expires, effect.Start) <= 0,
                        "UnsupportedOfflineEffectOverlap", Field, effect.Id);
                    schedule.Add(effect);
                    records.Add(effect);
                }
                return new VerifiedOfflineEffects(stamp, simulation, records, schedules);
            });
        }

        internal bool Matches(GameplayStamp stamp, ExactValue simulation) => _stamp.Matches(stamp) && _simulation.Equals(simulation);
        internal IReadOnlyList<OfflineProductionEffect> ForAutomation(string id) =>
            _byAutomation.TryGetValue(id, out var schedule) ? (IReadOnlyList<OfflineProductionEffect>)schedule : Array.Empty<OfflineProductionEffect>();

        private static bool IsAvailable(FeatureAvailabilitySnapshot availability, string featureId) =>
            availability.Features.TryGetValue(featureId, out var state) && state.IsAvailable;

        private static bool MatchesRecord(OfflineProductionEffect effect, OfflineProductionEffect witness) =>
            !ReferenceEquals(effect, witness) && effect.FeatureId == witness.FeatureId && effect.SourceVersion == witness.SourceVersion
            && effect.DefinitionIdentity == witness.DefinitionIdentity && effect.AutomationId == witness.AutomationId && Equals(effect.Start, witness.Start)
            && Equals(effect.Expires, witness.Expires) && Equals(effect.Multiplier, witness.Multiplier);
    }
}
