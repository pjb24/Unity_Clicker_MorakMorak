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

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateSaved(ProgressSaveEnvelope envelope, FeatureEvaluationStamp originalEvaluation,
            ProgressSaveValidationWork work)
        {
            if (envelope == null || originalEvaluation == null || work == null)
            {
                throw new ArgumentNullException("saved gameplay validation input");
            }

            return GameplayModelRules.Result(() =>
            {
                ProgressSavePayload payload = envelope.Payload;
                work.Visit("#/payload", 4); // Payload, provenance and the two definition/owner relationships.
                GameplayModelRules.Require(payload.Provenance.DefinitionIdentity == _identity,
                    "InconsistentSaveProvenance", "#/payload/provenance/definitionIdentity");
                GameplayModelRules.Require(envelope.Header.Owner.GameId == originalEvaluation.Configuration.GameId,
                    "SaveOwnerMismatch", "#/gameId");

                // A private context lets the existing state/fact rules run without
                // creating or publishing a new session or interpreting capture revisions.
                var stamp = new GameplayStamp(new GameplayStamp.Scope(), originalEvaluation, _identity, 0);
                var state = new GameStateSnapshot(stamp, payload.State.ResourceId, payload.State.Balance, payload.State.Automations);
                ProgressSaveFacts savedFacts = payload.Facts;
                var facts = new FactSnapshot(stamp, savedFacts.ResourceId, savedFacts.TapCount, savedFacts.TapAcquired,
                    savedFacts.ProductionAcquired, savedFacts.TotalAcquired, savedFacts.PurchaseSpent, savedFacts.Automations);
                var numbers = new NumericPolicy(work, "#/payload");
                CheckPolicy(numbers, work);
                CheckPairValues(state, facts, numbers, work, OfflineProductionReferences(payload.Ledger, work));
                return envelope;
            });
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
            GameplaySnapshot result = CheckPairValues(state, facts, numbers);
            cache.Remember(state, facts, result);
            cache.Remember(result.State, result.Facts, result);
            return result;
        }

        internal GameplaySnapshot CheckOfflineSettlement(GameStateSnapshot state, FactSnapshot facts,
            IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> newOffline, NumericPolicy numbers) =>
            CheckPairValues(state, facts, numbers, newOffline: newOffline);

        private GameplaySnapshot CheckPairValues(GameStateSnapshot state, FactSnapshot facts, NumericPolicy numbers,
            ProgressSaveValidationWork work = null, HashSet<string> offlineProduction = null,
            IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> newOffline = null)
        {
            GameStateSnapshot normalized = CheckState(state, numbers, work);
            VisitSaved(work, "#/payload/facts", 8); // Object, resource and five scalar fields, and the automation array.
            GameplayModelRules.Require(facts != null && facts.Stamp != null && state.Stamp.Matches(facts.Stamp),
                "StaleSessionRevision", "facts.stamp");
            var restore = facts.RestoreEvidence as VerifiedProgressRestore.BoundProgress;
            GameplayModelRules.Require(facts.RestoreEvidence == null || (restore != null && restore.Matches(facts.Stamp)),
                "SessionOwnerMismatch", "facts.evidence");
            VisitSaved(work, "#/payload/facts", 5); // Resource, tap, acquired total, funded amount and balance relationships.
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
                VisitSaved(work, "#/payload/facts/automations", 4); // Row, ID, policy lookup and uniqueness check.
                GameplayModelRules.Require(record != null && record.ContentId != null && _policy.Automations.ContainsKey(record.ContentId),
                    "UnknownContentReference", "facts.automations");
                GameplayModelRules.Require(!records.ContainsKey(record.ContentId), "DuplicateGameplayContent", "facts.automations", record.ContentId);
                records.Add(record.ContentId, record);
            }

            VisitSaved(work, "#/payload/facts/automations", 1);
            GameplayModelRules.Require(records.Count == _policy.Automations.Count, "InconsistentGameState", "facts.automations");
            ExactValue spent = ExactValue.Zero;
            ExactValue produced = ExactValue.Zero;
            foreach (AutomationState row in normalized.Automations)
            {
                VisitSaved(work, "#/payload/facts/automations", 3); // State row revisited plus fact and policy lookups.
                AutomationFacts record = records[row.ContentId];
                PrototypePolicySnapshot.Automation definition = _policy.Automations[row.ContentId];
                VisitSaved(work, "#/payload/facts/automations", 5); // Fact row and the four scalar fields.
                GameplayModelRules.CountValue(record.Purchases, numbers);
                GameplayModelRules.CountValue(record.CompletedUnitCycles, numbers);
                GameplayModelRules.Amount(record.Spent, numbers, "facts.spent");
                GameplayModelRules.Amount(record.Produced, numbers, "facts.produced");
                VisitSaved(work, "#/payload/facts/automations", 5); // Spend, index, ownership and the two aggregate relationships.
                GameplayModelRules.Require(!record.Purchases.IsZero || record.Spent.Numerator.IsZero,
                    "InconsistentGameState", "facts.spent", row.ContentId);
                GameplayModelRules.Require(row.PurchaseIndex == record.Purchases, "InconsistentGameState", "facts.purchases", row.ContentId);
                GameplayModelRules.Require(row.Owned == GameplayModelRules.AddCounts(definition.InitialCount, record.Purchases, numbers),
                    "InconsistentGameState", "state.owned", row.ContentId);
                VisitSaved(work, "#/payload/facts/automations", 1); // Offline evidence lookup.
                ProgressSaveLedgerValidator.ProductionTotal offline = default;
                bool hasOffline = restore != null && restore.TryGetProduction(row.ContentId, out offline);
                if (newOffline != null && newOffline.TryGetValue(row.ContentId, out var increment))
                {
                    offline = hasOffline ? offline.Add(increment, numbers) : increment;
                    hasOffline = true;
                }
                if (hasOffline)
                {
                    var producedAmount = offline.ExpectedPayout(record.CompletedUnitCycles, definition.Production, numbers,
                        "facts.completedUnitCycles", row.ContentId);
                    GameplayModelRules.Equal(record.Produced, producedAmount, numbers, "facts.produced");
                }
                else if (offlineProduction == null || !offlineProduction.Contains(row.ContentId))
                {
                    VisitSaved(work, "#/payload/facts/automations", 1);
                    GameplayModelRules.Equal(record.Produced, numbers.Multiply(GameplayModelRules.CountValue(record.CompletedUnitCycles, numbers), definition.Production), numbers, "facts.completedUnitCycles");
                }
                spent = numbers.Add(spent, record.Spent);
                produced = numbers.Add(produced, record.Produced);
            }

            VisitSaved(work, "#/payload/facts", 2);
            GameplayModelRules.Equal(spent, facts.PurchaseSpent, numbers, "facts.purchaseSpent");
            GameplayModelRules.Equal(produced, facts.ProductionAcquired, numbers, "facts.productionAcquired");
            return new GameplaySnapshot(normalized, new FactSnapshot(facts.Stamp, facts.ResourceId, facts.TapCount,
                facts.TapAcquired, facts.ProductionAcquired, facts.TotalAcquired, facts.PurchaseSpent, records.Values, facts.RestoreEvidence));
        }

        internal GameStateSnapshot CheckState(GameStateSnapshot state, NumericPolicy numbers, ProgressSaveValidationWork work = null)
        {
            VisitSaved(work, "#/payload/state", 5); // Object, resource ID, resource relationship, balance and automation array.
            GameplayModelRules.Require(state != null, "InvalidGameplayInput", "state");
            CheckStamp(state.Stamp);
            GameplayModelRules.Require(state.ResourceId == _policy.ResourceId, "UnknownContentReference", "state.resourceId", state.ResourceId);
            GameplayModelRules.Amount(state.Balance, numbers, "state.balance");
            SortedDictionary<string, AutomationState> result = new SortedDictionary<string, AutomationState>(StringComparer.Ordinal);
            int groupCount = 0;
            foreach (AutomationState row in state.Automations)
            {
                VisitSaved(work, "#/payload/state/automations", 3); // Row, groups array and total group count.
                GameplayModelRules.Require(row != null, "InvalidGameplayInput", "state.automations");
                groupCount += row.Groups.Count;
                GameplayModelRules.Require(groupCount <= GameplayStateLimits.MaximumGroups, "ProductionGroupLimitExceeded", "state.groups");
            }

            foreach (AutomationState row in state.Automations)
            {
                VisitSaved(work, "#/payload/state/automations", 9); // Row, four fields, policy lookup, uniqueness, group count and sum.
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
                    CheckGroup(group, row.ContentId, numbers, work);
                    VisitSaved(work, "#/payload/state/automations", 1);
                    owned = GameplayModelRules.AddCounts(owned, group.Quantity, numbers);
                    groups.Add(group);
                }

                GameplayModelRules.Require(owned == row.Owned, "InconsistentGameState", "state.groups.quantity", row.ContentId);
                result.Add(row.ContentId, new AutomationState(row.ContentId, row.Owned, row.PurchaseIndex, groups));
            }

            VisitSaved(work, "#/payload/state/automations", 1);
            GameplayModelRules.Require(result.Count == _policy.Automations.Count, "InconsistentGameState", "state.automations");
            return new GameStateSnapshot(state.Stamp, state.ResourceId, state.Balance, result.Values);
        }

        internal void CheckGroup(ProductionGroup group, string automationId, NumericPolicy numbers, ProgressSaveValidationWork work = null)
        {
            VisitSaved(work, "#/payload/state/automations", 15); // Group, seven fields, policy lookup and six relationships.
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

        // A paid offline effect can differ from base production. The next validation
        // stage verifies the evidence and the combined total for these IDs.
        private static HashSet<string> OfflineProductionReferences(ProgressSaveLedger ledger, ProgressSaveValidationWork work)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            work.Visit("#/payload/ledger", 4); // Ledger, checkpoint and the totals and receipts arrays.
            foreach (var delta in ledger.Checkpoint.AutomationTotals)
            {
                RegisterOfflineProduction(ids, delta, "#/payload/ledger/checkpoint/automationTotals", work);
            }

            foreach (var receipt in ledger.Receipts)
            {
                work.Visit("#/payload/ledger/receipts", 2);
                foreach (var delta in receipt.AutomationDeltas)
                {
                    RegisterOfflineProduction(ids, delta, "#/payload/ledger/receipts", work);
                }
            }

            return ids;
        }

        private static void RegisterOfflineProduction(HashSet<string> ids, ProgressSaveLedger.ProductionDelta delta, string field,
            ProgressSaveValidationWork work)
        {
            work.Visit(field, 5); // Row, three fields and the effect check.
            GameplayModelRules.Require(delta != null && delta.ContentId != null && delta.Produced != null, "InvalidShape", field);
            if (!delta.CompletedUnitCycles.IsZero || !delta.Produced.Numerator.IsZero)
            {
                work.Visit(field);
                ids.Add(delta.ContentId);
            }
        }

        private static void VisitSaved(ProgressSaveValidationWork work, string field, int count)
        {
            if (work != null)
            {
                work.Visit(field, count);
            }
        }

        private void CheckStamp(GameplayStamp stamp)
        {
            GameplayModelRules.Require(stamp != null, "InvalidGameplayInput", "state.stamp");
            FeatureInputReader.Identifier(stamp.Evaluation.Configuration.GameId, "game", "state.gameId", _catalog.IdentifierRules);
            GameplayModelRules.Require(stamp.DefinitionIdentity == _identity, "StaleGameplayDefinition", "state.definitionIdentity");
        }

        private void CheckPolicy(NumericPolicy numbers, ProgressSaveValidationWork work = null)
        {
            VisitSaved(work, "#/payload/provenance", 11);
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
                VisitSaved(work, "#/payload/provenance", 13);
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
