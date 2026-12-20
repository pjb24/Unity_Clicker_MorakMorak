using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Pure aggregation of a proposed transition. Does not grant a command or settle time.
    public sealed class ProgressRecordModel
    {
        private readonly GameplayStateValidator _states;

        public ProgressRecordModel(GameplayStateValidator states)
        {
            if (states == null)
            {
                throw new ArgumentNullException(nameof(states));
            }

            _states = states;
        }

        public FeatureValidationResult<GameplaySnapshot> Apply(GameplaySnapshot before, GameStateSnapshot after, FactDelta delta, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                NumericPolicy numbers = new NumericPolicy(budget);
                GameplayModelRules.Require(before != null && after != null && delta != null, "InvalidFactDelta", "delta");
                GameplaySnapshot source = _states.CheckPair(before.State, before.Facts, numbers);
                GameplayModelRules.Require(source.State.Stamp.Matches(delta.Before) && after.Stamp != null && after.Stamp.Matches(delta.After),
                    "StaleSessionRevision", "delta.stamp");
                GameplayModelRules.Require(delta.Before.SameExecution(delta.After), "SessionOwnerMismatch", "delta.owner");
                GameplayModelRules.Require(delta.Before.Revision < long.MaxValue, "SessionRevisionExhausted", "delta.revision");
                GameplayModelRules.Require(delta.After.Revision == delta.Before.Revision + 1, "StaleSessionRevision", "delta.revision");

                bool timeDelta = delta.FirstReceipt > 0 && delta.LastReceipt >= delta.FirstReceipt;
                GameplayModelRules.Require(timeDelta || delta.FirstReceipt == 0 && delta.LastReceipt == 0, "InvalidTimeSequence", "delta.receipts");
                if (timeDelta)
                {
                    GameplayModelRules.Require(delta.LastReceipt - delta.FirstReceipt < TimePolicy.MaximumSegments,
                        "TimeBatchLimitExceeded", "delta.receipts");
                }

                GameplayFactKind kind = delta.Entries.Count == 0 ? GameplayFactKind.AutomaticProduction : delta.Entries[0] == null
                    ? (GameplayFactKind)(-1) : delta.Entries[0].Kind;
                GameplayModelRules.Require(kind == GameplayFactKind.AutomaticProduction ? timeDelta : !timeDelta && delta.Entries.Count == 1,
                    "InvalidFactDelta", "delta.kind");
                FactSnapshot old = source.Facts;
                BigInteger taps = old.TapCount;
                ExactValue tapAmount = old.TapAcquired;
                ExactValue productionAmount = old.ProductionAcquired;
                ExactValue spent = old.PurchaseSpent;
                Dictionary<string, AutomationFacts> records = new Dictionary<string, AutomationFacts>(StringComparer.Ordinal);
                Dictionary<string, AutomationState> owned = new Dictionary<string, AutomationState>(StringComparer.Ordinal);
                foreach (AutomationFacts row in old.Automations)
                {
                    records.Add(row.ContentId, row);
                }

                foreach (AutomationState row in source.State.Automations)
                {
                    owned.Add(row.ContentId, row);
                }

                HashSet<string> seenProduction = new HashSet<string>(StringComparer.Ordinal);
                Dictionary<string, BigInteger> quantities = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
                long previousReceipt = delta.FirstReceipt;
                foreach (GameplayFact entry in delta.Entries)
                {
                    GameplayModelRules.Require(entry != null && entry.Kind == kind && entry.ResourceId == _states.Policy.ResourceId,
                        "InvalidFactDelta", "delta.entries");
                    GameplayModelRules.Amount(entry.Amount, numbers, "delta.amount");
                    if (entry.Kind == GameplayFactKind.Tap)
                    {
                        GameplayModelRules.Require(entry.Amount.Equals(_states.Policy.TapAmount), "InvalidFactDelta", "delta.tapAmount");
                        taps = GameplayModelRules.AddCounts(taps, 1, numbers);
                        tapAmount = numbers.Add(tapAmount, entry.Amount);
                        continue;
                    }

                    GameplayModelRules.Require(entry.AutomationId != null && records.ContainsKey(entry.AutomationId), "UnknownContentReference", "delta.automationId", entry.AutomationId);
                    AutomationFacts record = records[entry.AutomationId];
                    AutomationState state = owned[entry.AutomationId];
                    if (entry.Kind == GameplayFactKind.AutomationPurchase)
                    {
                        GameplayModelRules.Amount(entry.Amount, numbers, "delta.price", true);
                        GameplayModelRules.Require(entry.OwnedBefore == state.Owned && entry.IndexBefore == state.PurchaseIndex,
                            "InvalidFactDelta", "delta.purchase.before", entry.AutomationId);
                        GameplayModelRules.Require(entry.OwnedAfter == GameplayModelRules.AddCounts(state.Owned, 1, numbers)
                            && entry.IndexAfter == GameplayModelRules.AddCounts(state.PurchaseIndex, 1, numbers),
                            "InvalidFactDelta", "delta.purchase.after", entry.AutomationId);
                        record = new AutomationFacts(record.ContentId, GameplayModelRules.AddCounts(record.Purchases, 1, numbers),
                            numbers.Add(record.Spent, entry.Amount), record.Produced, record.CompletedUnitCycles);
                        spent = numbers.Add(spent, entry.Amount);
                    }
                    else
                    {
                        GameplayModelRules.Require(entry.Kind == GameplayFactKind.AutomaticProduction && entry.ReceiptSequence >= previousReceipt
                            && entry.ReceiptSequence >= delta.FirstReceipt && entry.ReceiptSequence <= delta.LastReceipt,
                            "InvalidFactDelta", "delta.production.receipt", entry.AutomationId);
                        previousReceipt = entry.ReceiptSequence;
                        _states.CheckGroup(entry.Group, entry.AutomationId, numbers);
                        GameplayModelRules.CountValue(entry.Completed, numbers);
                        string prefix = entry.ReceiptSequence.ToString(CultureInfo.InvariantCulture) + ":" + entry.AutomationId;
                        string key = prefix + ":" + entry.Group.Progress.ToString();
                        GameplayModelRules.Require(seenProduction.Add(key), "InvalidFactDelta", "delta.production.duplicate", entry.AutomationId);
                        BigInteger previousQuantity;
                        quantities.TryGetValue(prefix, out previousQuantity);
                        BigInteger quantity = GameplayModelRules.AddCounts(previousQuantity, entry.Group.Quantity, numbers);
                        GameplayModelRules.Require(quantity <= state.Owned, "InvalidFactDelta", "delta.production.quantity", entry.AutomationId);
                        quantities[prefix] = quantity;
                        BigInteger cycles = numbers.RequireCount(numbers.Multiply(GameplayModelRules.CountValue(entry.Completed, numbers),
                            GameplayModelRules.CountValue(entry.Group.Quantity, numbers)));
                        GameplayModelRules.Equal(entry.Amount, numbers.Multiply(GameplayModelRules.CountValue(cycles, numbers), entry.Group.Production), numbers, "delta.production.amount");
                        record = new AutomationFacts(record.ContentId, record.Purchases, record.Spent, numbers.Add(record.Produced, entry.Amount),
                            GameplayModelRules.AddCounts(record.CompletedUnitCycles, cycles, numbers));
                        productionAmount = numbers.Add(productionAmount, entry.Amount);
                    }

                    records[record.ContentId] = record;
                }

                FactSnapshot candidate = new FactSnapshot(after.Stamp, old.ResourceId, taps, tapAmount, productionAmount,
                    numbers.Add(tapAmount, productionAmount), spent, records.Values, old.RestoreEvidence);
                return _states.CheckPair(after, candidate, numbers);
            });
        }
    }
}
