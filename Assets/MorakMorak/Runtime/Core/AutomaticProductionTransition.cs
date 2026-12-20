using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class AutomaticProductionTransition
    {
        private readonly GameplayStateValidator _states;
        private readonly ProgressRecordModel _records;
        private readonly SessionTimeModel _time;

        public AutomaticProductionTransition(GameplayStateValidator states)
        {
            if (states == null)
            {
                throw new ArgumentNullException("production model");
            }
            _states = states;
            _records = new ProgressRecordModel(states);
            _time = new SessionTimeModel(states.Policy);
        }

        public FeatureValidationResult<ProductionTransitionCandidate> CreateCandidate(GameplaySnapshot before, SessionTimeState time,
            ProductionAdvanceCommand command, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(command != null, "InvalidProductionRequest", "command");
                GameplayModelRules.Require(before != null && before.State != null && before.State.Stamp != null && time != null
                    && time.Stamp != null && before.State.Stamp.Matches(time.Stamp), "StaleSessionRevision", "time.stamp");
                GameplayModelRules.Require(command.Expected != null && time.Stamp.SameExecution(command.Expected), "SessionOwnerMismatch", "command.owner");
                NumericPolicy numbers = new NumericPolicy(budget);
                _time.Check(time, numbers);
                GameplayModelRules.Require(command.FirstReceipt > 0, "InvalidTimeSequence", "command.receipt");
                GameplayModelRules.Require(command.FirstReceipt > time.LastCompletedReceipt, "AlreadyApplied", "command.receipt");
                GameplayModelRules.Require(time.Pending.Count > 0 && command.FirstReceipt == time.Pending[0].Receipt, "OutOfOrder", "command.receipt");
                TimePolicy.RequireDuration(command.HeadConsumed, "InvalidDuration");
                int offset = numbers.Compare(command.HeadConsumed, time.HeadConsumed);
                GameplayModelRules.Require(offset == 0, offset < 0 ? "AlreadyApplied" : "OutOfOrder", "command.headConsumed");
                GameplayTransitionRules.CheckExpected(before, command.Expected);
                GameplayModelRules.Require(command.SegmentCount > 0 && command.SegmentCount <= TimePolicy.MaximumSegments, "TimeBatchLimitExceeded", "command.segmentCount");
                GameplayModelRules.Require(command.SegmentCount <= time.Pending.Count, "OutOfOrder", "command.segmentCount");
                GameplaySnapshot source = _states.CheckPair(before.State, before.Facts, numbers);
                GameplayModelRules.Require(ReferenceEquals(time.RestoreEvidence, source.Facts.RestoreEvidence),
                    "InconsistentGameTime", "time.evidence");
                GameplayStamp next = GameplayTransitionRules.Next(source.State.Stamp);
                var automations = new List<AutomationState>(source.State.Automations);
                var entries = new List<GameplayFact>();
                ExactValue acquired = ExactValue.Zero;
                ExactValue active = time.ActivePlay;
                ExactValue simulation = time.Simulation;
                ExactValue head = ExactValue.Zero;
                long completed = time.LastCompletedReceipt;
                int removed = 0;
                for (int index = 0; index < command.SegmentCount; index++)
                {
                    GameplayTimeSegment segment = time.Pending[index];
                    GameplayModelRules.Require(segment.Route != GameplayTimeRoute.OfflineAccepted,
                        "OfflineSettlementRequired", "time.pending");
                    ExactValue consumed = index == 0 ? time.HeadConsumed : ExactValue.Zero;
                    ExactValue available = numbers.Subtract(segment.Duration, consumed);
                    ExactValue duration = index == command.SegmentCount - 1 && command.LastDuration != null ? command.LastDuration : available;
                    TimePolicy.RequireDuration(duration, "InvalidDuration");
                    GameplayModelRules.Require(numbers.Compare(duration, ExactValue.Zero) > 0 && numbers.Compare(duration, available) <= 0,
                        "InvalidDuration", "command.lastDuration");
                    var allocation = new TimePolicy(numbers).Allocate(segment.Route == GameplayTimeRoute.Running ? "Running" : "GameplayPause", duration, null, null);
                    active = numbers.Add(active, allocation.ActivePlay);
                    simulation = numbers.Add(simulation, allocation.Simulation);
                    if (segment.Route == GameplayTimeRoute.Running)
                    {
                        var permitted = new HashSet<string>(segment.ProductionIds, StringComparer.Ordinal);
                        for (int rowIndex = 0; rowIndex < automations.Count; rowIndex++)
                        {
                            AutomationState row = automations[rowIndex];
                            if (!permitted.Contains(row.ContentId) || row.Owned.IsZero)
                            {
                                continue;
                            }
                            ProductionGroup group = row.Groups[0];
                            PrototypeProductionProjection projection = PrototypePolicyMath.Production(_states.Policy.Automations[row.ContentId],
                                group.Progress, duration, row.Owned, budget, group.Period);
                            acquired = numbers.Add(acquired, projection.Production);
                            var groups = new[] { new ProductionGroup(group.AutomationId, group.ResourceId, group.DefinitionIdentity, row.Owned,
                                group.Period, group.Production, projection.Progress) };
                            GameplayModelRules.Require(entries.Count < GameplayStateLimits.MaximumFactsPerDelta, "GameplayCollectionLimitExceeded", "production.facts");
                            entries.Add(GameplayFact.Production(group, projection.Completed, projection.Production, segment.Receipt));
                            automations[rowIndex] = new AutomationState(row.ContentId, row.Owned, row.PurchaseIndex, groups);
                        }
                    }
                    if (duration.Equals(available))
                    {
                        completed = segment.Receipt;
                        removed++;
                    }
                    else
                    {
                        head = numbers.Add(consumed, duration);
                    }
                }
                var pending = new List<GameplayTimeSegment>();
                for (int index = removed; index < time.Pending.Count; index++)
                {
                    pending.Add(time.Pending[index]);
                }
                GameStateSnapshot after = new GameStateSnapshot(next, source.State.ResourceId, numbers.Add(source.State.Balance, acquired), automations);
                FactDelta delta = new FactDelta(source.State.Stamp, next, entries, command.FirstReceipt, time.Pending[command.SegmentCount - 1].Receipt);
                GameTransitionCandidate gameplay = GameplayTransitionRules.Complete(_records, source, after, delta, acquired, ExactValue.Zero, budget);
                var afterTime = new SessionTimeState(next, active, simulation, completed, head, pending, time.RestoreEvidence);
                _time.Check(afterTime, numbers);
                return new ProductionTransitionCandidate(gameplay, time, afterTime);
            });
        }
    }
}
