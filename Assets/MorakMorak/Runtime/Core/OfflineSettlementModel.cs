using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Core.GameplayModelRules;
using static MorakMorak.Core.ProgressSaveLedgerValidator;

namespace MorakMorak.Core
{
    public sealed class OfflineSettlementModel
    {
        private readonly GameplayStateValidator _states;
        private readonly OfflineProductionModel _production;
        private readonly SessionTimeModel _time;

        public OfflineSettlementModel(GameplayStateValidator states)
        {
            _states = states ?? throw new ArgumentNullException(nameof(states));
            _production = new OfflineProductionModel(states);
            _time = new SessionTimeModel(states.Policy);
        }

        public FeatureValidationResult<Projection> Calculate(GameplaySnapshot before, SessionTimeState time, IReadOnlyList<string> approvedIds,
            ExactValue duration, ExactValue rate, ProgressSaveEnvelope original, VerifiedProgressRestore history,
            FeatureValidationResult<VerifiedOfflineEffects> effects, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                const string field = "offline.settlement";
                Require(before != null && before.State != null && before.State.Stamp != null && time != null
                    && before.State.Stamp.Matches(time.Stamp), "StaleSessionRevision", field);
                Require(duration != null && duration.Numerator.Sign > 0, "InvalidDuration", field);
                Require(original != null && history != null, "InconsistentSaveHistory", "#/payload/ledger");
                var numbers = new NumericPolicy(budget);
                _time.Check(time, numbers);
                var source = _states.CheckPair(before.State, before.Facts, numbers);
                var oldFacts = source.Facts;
                Require(ReferenceEquals(time.RestoreEvidence, oldFacts.RestoreEvidence), "InconsistentSaveHistory", "#/payload/ledger");
                var confirmed = history.CheckSettlementHistory(original, oldFacts);
                var next = GameplayTransitionRules.Next(source.State.Stamp);

                var calculation = _production.CalculateAtSimulation(source, approvedIds, duration, rate, time.Simulation, effects, budget);
                if (!calculation.IsValid)
                {
                    FeatureInputReader.Fail(calculation.Error.Code, calculation.Error.Field, calculation.Error.TargetId, calculation.Error.CauseId);
                }
                var production = calculation.Value;
                var consumed = numbers.Add(confirmed, duration);
                Require(numbers.Add(time.ActivePlay, consumed).Equals(production.Simulation), "InconsistentGameTime", "time.axes");

                var deltas = new List<ProgressSaveLedger.ProductionDelta>(production.Items.Count);
                var totals = new Dictionary<string, ProductionTotal>(StringComparer.Ordinal);
                foreach (var item in production.Items)
                {
                    var delta = item.Delta;
                    deltas.Add(delta);
                    totals.Add(delta.ContentId, new ProductionTotal(CountValue(delta.CompletedUnitCycles, numbers), delta.Produced));
                }

                var rows = new List<AutomationFacts>(oldFacts.Automations.Count);
                foreach (var row in oldFacts.Automations)
                {
                    if (totals.TryGetValue(row.ContentId, out var delta))
                    {
                        var cycles = numbers.RequireCount(numbers.Add(CountValue(row.CompletedUnitCycles, numbers), delta.Cycles));
                        rows.Add(new AutomationFacts(row.ContentId, row.Purchases, row.Spent, numbers.Add(row.Produced, delta.Amount), cycles));
                    }
                    else
                    {
                        rows.Add(row);
                    }
                }

                var after = new GameStateSnapshot(next, source.State.ResourceId, production.Balance, production.Automations);
                var facts = new FactSnapshot(next, oldFacts.ResourceId, oldFacts.TapCount, oldFacts.TapAcquired,
                    numbers.Add(oldFacts.ProductionAcquired, production.Acquired), numbers.Add(oldFacts.TotalAcquired, production.Acquired),
                    oldFacts.PurchaseSpent, rows, oldFacts.RestoreEvidence);
                var checkedAfter = _states.CheckOfflineSettlement(after, facts, totals, numbers);
                return new Projection(checkedAfter, production, deltas.AsReadOnly(), confirmed, consumed);
            });
        }

        public sealed class Projection
        {
            internal Projection(GameplaySnapshot after, OfflineProductionProjection production,
                IReadOnlyList<ProgressSaveLedger.ProductionDelta> deltas, ExactValue confirmedOfflineSeconds, ExactValue consumedOfflineSeconds)
            {
                var state = after.State;
                var facts = after.Facts;
                State = new ProgressSaveState(state.ResourceId, state.Balance, state.Automations);
                Facts = new ProgressSaveFacts(facts.ResourceId, facts.TapCount, facts.TapAcquired, facts.ProductionAcquired,
                    facts.TotalAcquired, facts.PurchaseSpent, facts.Automations);
                GameplayRevision = state.Stamp.Revision;
                Production = production;
                Deltas = deltas;
                ConfirmedOfflineSeconds = confirmedOfflineSeconds;
                ConsumedOfflineSeconds = consumedOfflineSeconds;
            }

            public long GameplayRevision { get; }
            public ProgressSaveState State { get; }
            public ProgressSaveFacts Facts { get; }
            public OfflineProductionProjection Production { get; }
            public IReadOnlyList<ProgressSaveLedger.ProductionDelta> Deltas { get; }
            public ExactValue ConfirmedOfflineSeconds { get; }
            public ExactValue ConsumedOfflineSeconds { get; }
        }
    }
}
