using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Checks domain values only. Full policy parsing/binding and live session permission are separate.
    public sealed class GameplayStateValidator
    {
        private readonly FeatureCatalog _catalog;
        private readonly PrototypePolicySnapshot _policy;
        private readonly string _identity;
        private readonly ConditionalWeakTable<NumericBudget, ValidationCache> _validated = new ConditionalWeakTable<NumericBudget, ValidationCache>();

        // Snapshots and nested values are immutable. Reuse only successful checks of the exact pair,
        // within this validator AND this request budget. Query/notification budgets cannot replace it.
        private sealed class ValidationCache
        {
            private const int MaximumEntries = 32;
            private readonly List<Entry> _entries = new List<Entry>();
            private sealed class Entry
            {
                internal GameStateSnapshot State;
                internal FactSnapshot Facts;
                internal GameplaySnapshot Result;
            }
            internal GameplaySnapshot Find(GameStateSnapshot state, FactSnapshot facts)
            {
                foreach (var entry in _entries)
                {
                    if (ReferenceEquals(entry.State, state) && ReferenceEquals(entry.Facts, facts)) { return entry.Result; }
                }
                return null;
            }
            internal void Remember(GameStateSnapshot state, FactSnapshot facts, GameplaySnapshot result)
            {
                // This is an optimization bound, never permission to omit uncached validation.
                if (_entries.Count < MaximumEntries) { _entries.Add(new Entry { State = state, Facts = facts, Result = result }); }
            }
        }

        public GameplayStateValidator(FeatureCatalog catalog, PrototypePolicySnapshot policy, string definitionIdentity)
        {
            if (catalog == null || policy == null || string.IsNullOrWhiteSpace(definitionIdentity)
                || definitionIdentity.Length > GameplayStateLimits.MaximumIdentityCharacters)
            {
                throw new ArgumentException("A gameplay model requires a catalog, policy and bound identity.");
            }

            _catalog = catalog;
            _policy = policy;
            _identity = definitionIdentity;
        }

        public FeatureValidationResult<GameplaySnapshot> CreateInitial(GameplayStamp stamp, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                NumericPolicy numbers = new NumericPolicy(budget);
                CheckPolicy(numbers);
                CheckStamp(stamp);
                GameplayModelRules.Require(stamp.Revision == 0, "StaleSessionRevision", "initial.revision");
                List<AutomationState> automations = new List<AutomationState>();
                List<AutomationFacts> facts = new List<AutomationFacts>();
                foreach (PrototypePolicySnapshot.Automation row in _policy.Automations.Values)
                {
                    List<ProductionGroup> groups = new List<ProductionGroup>();
                    if (row.InitialCount.Sign > 0)
                    {
                        groups.Add(new ProductionGroup(row.Id, row.ResourceId, _identity, row.InitialCount,
                            row.PeriodSeconds, row.Production, ExactValue.Zero));
                    }

                    automations.Add(new AutomationState(row.Id, row.InitialCount, 0, groups));
                    facts.Add(new AutomationFacts(row.Id, 0, ExactValue.Zero, ExactValue.Zero, 0));
                }

                return CheckPair(new GameStateSnapshot(stamp, _policy.ResourceId, _policy.InitialAmount, automations),
                    new FactSnapshot(stamp, _policy.ResourceId, 0, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero, facts), numbers);
            });
        }

        public FeatureValidationResult<GameplaySnapshot> Validate(GameStateSnapshot state, FactSnapshot facts, NumericBudget budget)
        {
            return GameplayModelRules.Result(() => CheckPair(state, facts, new NumericPolicy(budget)));
        }

        public FeatureValidationResult<AutomationState> CreateAutomation(string id, ExactValue owned, ExactValue purchaseIndex,
            IEnumerable<ProductionGroup> groups, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(owned != null && purchaseIndex != null && groups != null, "InvalidGameplayInput", "automation");
                NumericPolicy numbers = new NumericPolicy(budget);
                return new AutomationState(id, numbers.RequireCount(owned), numbers.RequireCount(purchaseIndex), groups);
            });
        }

        internal PrototypePolicySnapshot Policy { get { return _policy; } }

        internal GameplaySnapshot CheckPair(GameStateSnapshot state, FactSnapshot facts, NumericPolicy numbers)
        {
            ValidationCache cache = _validated.GetValue(numbers.Budget, ignored => new ValidationCache());
            GameplaySnapshot known = cache.Find(state, facts);
            if (known != null)
            {
                numbers.Budget.Consume(); // Cached proof checks still obey exhaustion of the one shared request budget.
                return known;
            }
            CheckPolicy(numbers);
            GameStateSnapshot normalized = CheckState(state, numbers);
            GameplayModelRules.Require(facts != null && facts.Stamp != null && state.Stamp.Matches(facts.Stamp),
                "StaleSessionRevision", "facts.stamp");
            GameplayModelRules.Require(facts.ResourceId == _policy.ResourceId, "UnknownContentReference", "facts.resourceId", facts.ResourceId);
            GameplayModelRules.CountValue(facts.TapCount, numbers);
            GameplayModelRules.Amount(facts.TapAcquired, numbers, "facts.tapAcquired");
            GameplayModelRules.Amount(facts.ProductionAcquired, numbers, "facts.productionAcquired");
            GameplayModelRules.Amount(facts.TotalAcquired, numbers, "facts.totalAcquired");
            GameplayModelRules.Amount(facts.PurchaseSpent, numbers, "facts.purchaseSpent");
            GameplayModelRules.Equal(facts.TapAcquired, numbers.Multiply(GameplayModelRules.CountValue(facts.TapCount, numbers), _policy.TapAmount), numbers, "facts.tapCount");
            GameplayModelRules.Equal(facts.TotalAcquired, numbers.Add(facts.TapAcquired, facts.ProductionAcquired), numbers, "facts.totalAcquired");
            ExactValue funded = numbers.Add(_policy.InitialAmount, facts.TotalAcquired);
            GameplayModelRules.Require(numbers.Compare(funded, facts.PurchaseSpent) >= 0, "InconsistentGameState", "facts.purchaseSpent");
            GameplayModelRules.Equal(normalized.Balance, numbers.Subtract(funded, facts.PurchaseSpent), numbers, "state.balance");

            SortedDictionary<string, AutomationFacts> records = new SortedDictionary<string, AutomationFacts>(StringComparer.Ordinal);
            foreach (AutomationFacts record in facts.Automations)
            {
                GameplayModelRules.Require(record != null && record.ContentId != null && _policy.Automations.ContainsKey(record.ContentId),
                    "UnknownContentReference", "facts.automations");
                GameplayModelRules.Require(!records.ContainsKey(record.ContentId), "DuplicateGameplayContent", "facts.automations", record.ContentId);
                records.Add(record.ContentId, record);
            }

            GameplayModelRules.Require(records.Count == _policy.Automations.Count, "InconsistentGameState", "facts.automations");
            ExactValue spent = ExactValue.Zero;
            ExactValue produced = ExactValue.Zero;
            foreach (AutomationState row in normalized.Automations)
            {
                AutomationFacts record = records[row.ContentId];
                PrototypePolicySnapshot.Automation definition = _policy.Automations[row.ContentId];
                GameplayModelRules.CountValue(record.Purchases, numbers);
                GameplayModelRules.CountValue(record.CompletedUnitCycles, numbers);
                GameplayModelRules.Amount(record.Spent, numbers, "facts.spent");
                GameplayModelRules.Amount(record.Produced, numbers, "facts.produced");
                GameplayModelRules.Require(record.Purchases.IsZero == record.Spent.Numerator.IsZero,
                    "InconsistentGameState", "facts.spent", row.ContentId);
                GameplayModelRules.Require(row.PurchaseIndex == record.Purchases, "InconsistentGameState", "facts.purchases", row.ContentId);
                GameplayModelRules.Require(row.Owned == GameplayModelRules.AddCounts(definition.InitialCount, record.Purchases, numbers),
                    "InconsistentGameState", "state.owned", row.ContentId);
                GameplayModelRules.Equal(record.Produced, numbers.Multiply(GameplayModelRules.CountValue(record.CompletedUnitCycles, numbers), definition.Production), numbers, "facts.completedUnitCycles");
                spent = numbers.Add(spent, record.Spent);
                produced = numbers.Add(produced, record.Produced);
            }

            GameplayModelRules.Equal(spent, facts.PurchaseSpent, numbers, "facts.purchaseSpent");
            GameplayModelRules.Equal(produced, facts.ProductionAcquired, numbers, "facts.productionAcquired");
            var result = new GameplaySnapshot(normalized, new FactSnapshot(facts.Stamp, facts.ResourceId, facts.TapCount,
                facts.TapAcquired, facts.ProductionAcquired, facts.TotalAcquired, facts.PurchaseSpent, records.Values));
            cache.Remember(state, facts, result);
            cache.Remember(result.State, result.Facts, result);
            return result;
        }

        internal GameStateSnapshot CheckState(GameStateSnapshot state, NumericPolicy numbers)
        {
            GameplayModelRules.Require(state != null, "InvalidGameplayInput", "state");
            CheckStamp(state.Stamp);
            GameplayModelRules.Require(state.ResourceId == _policy.ResourceId, "UnknownContentReference", "state.resourceId", state.ResourceId);
            GameplayModelRules.Amount(state.Balance, numbers, "state.balance");
            SortedDictionary<string, AutomationState> result = new SortedDictionary<string, AutomationState>(StringComparer.Ordinal);
            int groupCount = 0;
            foreach (AutomationState row in state.Automations)
            {
                GameplayModelRules.Require(row != null, "InvalidGameplayInput", "state.automations");
                groupCount += row.Groups.Count;
                GameplayModelRules.Require(groupCount <= GameplayStateLimits.MaximumGroups, "ProductionGroupLimitExceeded", "state.groups");
            }

            foreach (AutomationState row in state.Automations)
            {
                GameplayModelRules.Require(row != null && row.ContentId != null && _policy.Automations.ContainsKey(row.ContentId),
                    "UnknownContentReference", "state.automations");
                GameplayModelRules.Require(!result.ContainsKey(row.ContentId), "DuplicateGameplayContent", "state.automations", row.ContentId);
                GameplayModelRules.CountValue(row.Owned, numbers);
                GameplayModelRules.CountValue(row.PurchaseIndex, numbers);
                GameplayModelRules.Require(row.Groups.Count == (row.Owned.IsZero ? 0 : 1),
                    "InconsistentGameState", "state.automationCycle", row.ContentId);
                BigInteger owned = BigInteger.Zero;
                List<ProductionGroup> groups = new List<ProductionGroup>();
                foreach (ProductionGroup group in row.Groups)
                {
                    CheckGroup(group, row.ContentId, numbers);
                    owned = GameplayModelRules.AddCounts(owned, group.Quantity, numbers);
                    groups.Add(group);
                }

                GameplayModelRules.Require(owned == row.Owned, "InconsistentGameState", "state.groups.quantity", row.ContentId);
                result.Add(row.ContentId, new AutomationState(row.ContentId, row.Owned, row.PurchaseIndex, groups));
            }

            GameplayModelRules.Require(result.Count == _policy.Automations.Count, "InconsistentGameState", "state.automations");
            return new GameStateSnapshot(state.Stamp, state.ResourceId, state.Balance, result.Values);
        }

        internal void CheckGroup(ProductionGroup group, string automationId, NumericPolicy numbers)
        {
            GameplayModelRules.Require(group != null && automationId != null && _policy.Automations.ContainsKey(automationId), "InvalidGameplayInput", "group");
            PrototypePolicySnapshot.Automation definition = _policy.Automations[automationId];
            GameplayModelRules.Require(group.AutomationId == automationId && group.ResourceId == _policy.ResourceId,
                "UnknownContentReference", "group.reference", automationId);
            GameplayModelRules.Require(group.DefinitionIdentity == _identity, "StaleGameplayDefinition", "group.definitionIdentity", automationId);
            GameplayModelRules.CountValue(group.Quantity, numbers);
            GameplayModelRules.Require(group.Quantity.Sign > 0, "InvalidCount", "group.quantity", automationId);
            GameplayModelRules.Amount(group.Period, numbers, "group.period", true);
            GameplayModelRules.Amount(group.Production, numbers, "group.production", true);
            GameplayModelRules.Amount(group.Progress, numbers, "group.progress");
            GameplayModelRules.Require(group.Period.Equals(definition.PeriodSeconds), "UnsupportedPeriodTransition", "group.period", automationId);
            GameplayModelRules.Require(group.Production.Equals(definition.Production), "StaleGameplayDefinition", "group.production", automationId);
            GameplayModelRules.Require(numbers.Compare(group.Progress, group.Period) < 0, "InvalidProgress", "group.progress", automationId);
        }

        private void CheckStamp(GameplayStamp stamp)
        {
            GameplayModelRules.Require(stamp != null, "InvalidGameplayInput", "state.stamp");
            FeatureInputReader.Identifier(stamp.Evaluation.Configuration.GameId, "game", "state.gameId", _catalog.IdentifierRules);
            GameplayModelRules.Require(stamp.DefinitionIdentity == _identity, "StaleGameplayDefinition", "state.definitionIdentity");
        }

        private void CheckPolicy(NumericPolicy numbers)
        {
            GameplayModelRules.Require(_policy.Revision > 0 && _policy.Automations.Count > 0
                && _policy.Automations.Count <= PrototypePolicyLimits.MaximumAutomations, "InvalidGameplayDefinition", "policy");
            FeatureInputReader.Identifier(_policy.ResourceId, "content", "policy.resourceId", _catalog.IdentifierRules);
            GameplayModelRules.Require(_catalog.IdentifierRules.ContentKind(_policy.ResourceId) == "resource", "ReferenceKindMismatch", "policy.resourceId");
            GameplayModelRules.Amount(_policy.InitialAmount, numbers, "policy.initialAmount");
            GameplayModelRules.Amount(_policy.TapAmount, numbers, "policy.tapAmount", true);
            GameplayModelRules.Require(_policy.InitialAmount.Equals(ExactValue.Zero) && _policy.TapAmount.Equals(ExactValue.One),
                "InvalidPrototypeInitialState", "policy.resource");
            foreach (PrototypePolicySnapshot.Automation row in _policy.Automations.Values)
            {
                FeatureInputReader.Identifier(row.Id, "content", "policy.automation.id", _catalog.IdentifierRules);
                GameplayModelRules.Require(_catalog.IdentifierRules.ContentKind(row.Id) == "automation" && row.ResourceId == _policy.ResourceId,
                    "ReferenceKindMismatch", "policy.automation.reference", row.Id);
                GameplayModelRules.Amount(row.BasePrice, numbers, "policy.basePrice", true);
                GameplayModelRules.Amount(row.GrowthRatio, numbers, "policy.growthRatio", true);
                GameplayModelRules.Require(numbers.Compare(row.GrowthRatio, ExactValue.One) > 0, "InvalidPricePolicy", "policy.growthRatio", row.Id);
                GameplayModelRules.Amount(row.PeriodSeconds, numbers, "policy.period", true);
                GameplayModelRules.Amount(row.Production, numbers, "policy.production", true);
                GameplayModelRules.CountValue(row.InitialCount, numbers);
            }
        }
    }
}
