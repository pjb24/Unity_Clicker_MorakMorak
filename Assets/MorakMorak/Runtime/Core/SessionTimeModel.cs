using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Pure queue values. The session owns observation anchors and publication.
    public sealed class SessionTimeModel
    {
        private readonly PrototypePolicySnapshot _policy;

        public SessionTimeModel(PrototypePolicySnapshot policy)
        {
            if (policy == null)
            {
                throw new ArgumentNullException(nameof(policy));
            }
            _policy = policy;
        }

        public FeatureValidationResult<SessionTimeState> Append(SessionTimeState before, GameplayTimeSegment segment, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                NumericPolicy numbers = new NumericPolicy(budget);
                Check(before, numbers);
                CheckSegment(before.Stamp, segment);
                GameplayModelRules.Require(segment.Route != GameplayTimeRoute.OfflineAccepted, "OfflineApprovalRequired", "time.pending");
                long last = before.Pending.Count == 0 ? before.LastCompletedReceipt : before.Pending[before.Pending.Count - 1].Receipt;
                GameplayModelRules.Require(last < long.MaxValue, "TimeSequenceExhausted", "time.receipt");
                GameplayModelRules.Require(segment.Receipt == last + 1, segment.Receipt <= last ? "AlreadyApplied" : "OutOfOrder", "time.receipt");
                if (segment.Duration.Equals(ExactValue.Zero))
                {
                    return before;
                }
                GameplayModelRules.Require(before.Pending.Count < SessionTimeState.MaximumPendingSegments, "PendingTimeCapacityExceeded", "time.pending");
                var pending = new List<GameplayTimeSegment>(before.Pending) { segment };
                return new SessionTimeState(before.Stamp, before.ActivePlay, before.Simulation, before.LastCompletedReceipt,
                    before.HeadConsumed, pending, before.RestoreEvidence);
            });
        }

        public FeatureValidationResult<SessionTimeState> Validate(SessionTimeState state, NumericBudget budget)
        {
            return GameplayModelRules.Result(() =>
            {
                Check(state, new NumericPolicy(budget));
                return state;
            });
        }

        internal void Check(SessionTimeState state, NumericPolicy numbers)
        {
            GameplayModelRules.Require(state != null && state.Stamp != null, "InvalidGameplayInput", "time");
            TimePolicy.RequireDuration(state.ActivePlay, "InvalidDuration");
            TimePolicy.RequireDuration(state.Simulation, "InvalidDuration");
            TimePolicy.RequireDuration(state.HeadConsumed, "InvalidDuration");
            GameplayModelRules.Require(state.LastCompletedReceipt >= 0, "InvalidTimeSequence", "time.receipt");
            var evidence = state.RestoreEvidence as VerifiedProgressRestore.BoundProgress;
            GameplayModelRules.Require(state.RestoreEvidence == null || (evidence != null && evidence.Matches(state.Stamp)),
                "SessionOwnerMismatch", "time.evidence");
            var consumed = evidence == null ? ExactValue.Zero : evidence.ConsumedOfflineTime;
            var simulation = consumed.Equals(ExactValue.Zero) ? state.ActivePlay : numbers.Add(state.ActivePlay, consumed);
            GameplayModelRules.Require(numbers.Compare(simulation, state.Simulation) == 0, "InconsistentGameTime", "time.axes");
            long last = state.LastCompletedReceipt;
            int offlineIndex = 0;
            foreach (GameplayTimeSegment segment in state.Pending)
            {
                CheckSegment(state.Stamp, segment);
                GameplayModelRules.Require(last < long.MaxValue && segment.Receipt == last + 1, "OutOfOrder", "time.pending");
                GameplayModelRules.Require(segment.Duration.Numerator.Sign > 0, "InvalidDuration", "time.pending.duration");
                if (segment.Route == GameplayTimeRoute.OfflineAccepted)
                {
                    var headConsumed = last == state.LastCompletedReceipt ? state.HeadConsumed : ExactValue.Zero;
                    GameplayModelRules.Require(evidence != null && evidence.MatchesOffline(offlineIndex, segment, headConsumed),
                        "OfflineApprovalRequired", "time.pending.offlineSpan");
                    offlineIndex++;
                }
                last = segment.Receipt;
            }
            GameplayModelRules.Require(evidence == null || offlineIndex == evidence.OfflineCount,
                "OfflineApprovalRequired", "time.pending");
            GameplayModelRules.Require(state.Pending.Count == 0 ? state.HeadConsumed.Equals(ExactValue.Zero)
                : numbers.Compare(state.HeadConsumed, state.Pending[0].Duration) < 0, "InvalidProgress", "time.headConsumed");
        }

        private void CheckSegment(GameplayStamp stamp, GameplayTimeSegment segment)
        {
            GameplayModelRules.Require(segment != null && segment.Context != null && stamp.SameExecution(segment.Context), "SessionOwnerMismatch", "time.context");
            GameplayModelRules.Require(segment.Context.Revision <= stamp.Revision, "StaleSessionRevision", "time.context");
            GameplayModelRules.Require(segment.Receipt > 0, "InvalidTimeSequence", "time.receipt");
            GameplayModelRules.Require(segment.Route == GameplayTimeRoute.Running || segment.Route == GameplayTimeRoute.GameplayPause
                || segment.Route == GameplayTimeRoute.Suspended || segment.Route == GameplayTimeRoute.OfflineAccepted, "InvalidTimeRoute", "time.route");
            GameplayModelRules.Require((segment.Route == GameplayTimeRoute.OfflineAccepted) == (segment.OfflineSpan != null),
                "InvalidTimeSequence", "time.pending.offlineSpan");
            TimePolicy.RequireDuration(segment.Duration, "InvalidDuration");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in segment.ProductionIds)
            {
                GameplayModelRules.Require(id != null && _policy.Automations.ContainsKey(id), "UnknownContentReference", "time.productionIds", id);
                GameplayModelRules.Require(seen.Add(id), "DuplicateGameplayContent", "time.productionIds", id);
            }
        }
    }
}
