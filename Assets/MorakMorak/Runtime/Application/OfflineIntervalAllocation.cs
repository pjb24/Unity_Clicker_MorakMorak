using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    // A fixed partition on the raw UTC axis. Consumption is on the approved axis
    // and never changes which raw ranges this allocation granted.
    public sealed partial class OfflineIntervalAllocation
    {
        private const string Field = "offline.allocation";
        private const string Paused = "GameplayPauseExcluded";
        private const string HistoricalBlocked = "HistoricalPolicyBlocked";
        private const string CapExceeded = "CapExceeded";
        private const string CurrentBlocked = "CurrentAvailabilityBlocked";
        private const string ReviewRequired = "CompatibilityReviewRequired";
        private const string EarlierHeld = "UnresolvedEarlierRange";

        private OfflineIntervalAllocation(ExactValue raw, OfflinePolicySource policy, Partition partition, ExactValue consumed,
            OfflineUtcInterval timing = null, SessionAbsence absence = null, FeatureDiagnostic diagnostic = null,
            OfflineIntervalEligibility evidence = null)
        {
            RawDuration = raw;
            Policy = policy;
            Spans = partition.Spans.AsReadOnly();
            Approved = partition.Approved;
            Excluded = partition.Excluded;
            Held = partition.Held;
            Consumed = consumed;
            RemainingApproved = consumed.Equals(ExactValue.Zero) ? Approved : partition.Numbers.Subtract(Approved, consumed);
            Timing = timing;
            Absence = absence;
            Diagnostic = diagnostic;
            Evidence = evidence;
        }

        public ExactValue RawDuration { get; }
        public OfflinePolicySource Policy { get; }
        public IReadOnlyList<DispositionSpan> Spans { get; private set; }
        public ExactValue Approved { get; }
        public ExactValue Excluded { get; }
        public ExactValue Held { get; }
        public ExactValue Consumed { get; }
        public ExactValue RemainingApproved { get; }
        public OfflineUtcInterval Timing { get; }
        public SessionAbsence Absence { get; private set; }
        public FeatureDiagnostic Diagnostic { get; }
        public OfflineIntervalEligibility Evidence { get; private set; }

        internal OfflineIntervalAllocation RebaseCompaction(OfflineIntervalEligibility evidence, SessionAbsence absence)
        {
            var rebased = (OfflineIntervalAllocation)MemberwiseClone();
            rebased.Evidence = evidence;
            rebased.Absence = absence;
            if (evidence.Interval.Spans.Count != 0) { rebased.Spans = evidence.Interval.Spans; }
            return rebased;
        }

        public sealed class EligibilityRange
        {
            public EligibilityRange(ExactValue from, ExactValue to, OfflineEligibilityStatus status, string reason, IEnumerable<string> productionIds)
            {
                From = from;
                To = to;
                Status = status;
                Reason = reason;
                if (productionIds == null) { throw new ArgumentNullException(nameof(productionIds)); }

                var targets = new List<string>();
                foreach (var id in productionIds)
                {
                    if (targets.Count == PrototypePolicyLimits.MaximumAutomations)
                    {
                        throw new PolicyException("GameplayCollectionLimitExceeded");
                    }

                    targets.Add(id);
                }

                ProductionIds = targets.AsReadOnly();
            }

            public ExactValue From { get; }
            public ExactValue To { get; }
            public OfflineEligibilityStatus Status { get; }
            public string Reason { get; }
            public IReadOnlyList<string> ProductionIds { get; }
        }

        // Deterministic calculation for a complete, ordered partition of already
        // classified ranges from one original interval and one policy version.
        public static FeatureValidationResult<OfflineIntervalAllocation> Allocate(ExactValue raw, OfflinePolicySource policy,
            IReadOnlyList<EligibilityRange> ranges, NumericBudget budget = null)
        {
            if (ranges == null) { throw new ArgumentNullException(nameof(ranges)); }
            return Build(raw, policy, ranges, budget, null, null, null);
        }

        private static FeatureValidationResult<OfflineIntervalAllocation> Build(ExactValue raw, OfflinePolicySource policy,
            IReadOnlyList<EligibilityRange> ranges, NumericBudget budget, OfflineUtcInterval timing, SessionAbsence absence,
            FeatureDiagnostic diagnostic, OfflineIntervalEligibility evidence = null)
        {
            return Validate(() =>
            {
                var partition = new Partition(budget);
                if (ranges.Count > SavePolicyDocumentLimits.Progress.MaxItemsPerArray || raw == null || raw.Numerator.Sign < 0)
                {
                    throw new AllocationError("InvalidOfflineAllocation");
                }

                var cap = policy == null ? null : policy.Policy.CapSeconds;
                var numbers = partition.Numbers;
                var cursor = ExactValue.Zero;
                bool unresolved = false;
                foreach (var range in ranges)
                {
                    var width = CheckRange(numbers, cursor, range);
                    cursor = range.To;
                    switch (range.Status)
                    {
                        case OfflineEligibilityStatus.Excluded:
                            partition.Add(range.From, range.To, width, DispositionKind.Excluded, range.Reason);
                            break;
                        case OfflineEligibilityStatus.Held:
                            partition.Add(range.From, range.To, width, DispositionKind.Held, range.Reason);
                            unresolved = true;
                            break;
                        case OfflineEligibilityStatus.Eligible:
                            if (policy == null) { throw new AllocationError("OfflinePolicySourceUnavailable"); }
                            var remaining = cap == null ? width : numbers.Subtract(cap, partition.Approved);
                            if (unresolved && !remaining.Equals(ExactValue.Zero))
                            {
                                partition.Add(range.From, range.To, width, DispositionKind.Held, EarlierHeld);
                                break;
                            }

                            if (numbers.Compare(remaining, width) >= 0)
                            {
                                partition.Add(range.From, range.To, width, DispositionKind.Approved, null, range.ProductionIds);
                                break;
                            }

                            var split = range.From;
                            if (!remaining.Equals(ExactValue.Zero))
                            {
                                split = numbers.Add(range.From, remaining);
                                partition.Add(range.From, split, remaining, DispositionKind.Approved, null, range.ProductionIds);
                            }

                            partition.Add(split, range.To, numbers.Subtract(width, remaining), DispositionKind.Excluded, CapExceeded);
                            break;
                    }
                }

                if (numbers.Compare(cursor, raw) != 0) { throw new AllocationError("InvalidOfflineAllocation"); }
                return new OfflineIntervalAllocation(raw, policy, partition, ExactValue.Zero, timing, absence, diagnostic, evidence);
            });
        }

        private static ExactValue CheckRange(NumericPolicy numbers, ExactValue cursor, EligibilityRange range)
        {
            if (range == null || range.From == null || range.To == null || numbers.Compare(cursor, range.From) != 0
                || numbers.Compare(range.To, range.From) <= 0)
            {
                throw new AllocationError("InvalidOfflineAllocation");
            }

            if (range.Status == OfflineEligibilityStatus.Eligible)
            {
                if (range.Reason != null) { throw new AllocationError("InvalidOfflineAllocation"); }
                var targets = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in range.ProductionIds)
                {
                    if (IdentifierSyntax.ReadPrefix(id) != "automation" || !targets.Add(id))
                    {
                        throw new AllocationError("InvalidOfflineAllocation");
                    }
                }
            }
            else if (range.ProductionIds.Count != 0 || !IsReasonAllowed(range))
            {
                throw new AllocationError("InvalidOfflineAllocation");
            }

            return numbers.Subtract(range.To, range.From);
        }

        private static bool IsReasonAllowed(EligibilityRange range)
        {
            switch (range.Status)
            {
                case OfflineEligibilityStatus.Excluded: return range.Reason == Paused || range.Reason == HistoricalBlocked;
                case OfflineEligibilityStatus.Held: return range.Reason == ReviewRequired || range.Reason == CurrentBlocked
                    || range.Reason == EarlierHeld || range.Reason == "OutcomeUnknown";
                default: return false;
            }
        }

        private static FeatureValidationResult<OfflineIntervalAllocation> Validate(Func<OfflineIntervalAllocation> create)
        {
            try { return FeatureValidationResult<OfflineIntervalAllocation>.Success(create()); }
            catch (AllocationError error)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic(error.Message, Field));
            }
            catch (PolicyException error)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic(error.Code, Field));
            }
        }

        private sealed class AllocationError : Exception
        {
            internal AllocationError(string code) : base(code) { }
        }

        private sealed class Partition
        {
            internal Partition(NumericBudget budget) { Numbers = new NumericPolicy(budget ?? new NumericBudget()); }

            internal NumericPolicy Numbers { get; }
            internal List<DispositionSpan> Spans { get; } = new List<DispositionSpan>();
            internal ExactValue Approved { get; private set; } = ExactValue.Zero;
            internal ExactValue Excluded { get; private set; } = ExactValue.Zero;
            internal ExactValue Held { get; private set; } = ExactValue.Zero;

            internal void Add(ExactValue from, ExactValue to, ExactValue width, DispositionKind disposition, string reason,
                IEnumerable<string> productionIds = null)
            {
                Add(new DispositionSpan(from, to, disposition, reason, productionIds ?? Array.Empty<string>()), width);
            }

            internal void Add(DispositionSpan span, ExactValue width)
            {
                if (Spans.Count == SavePolicyDocumentLimits.Progress.MaxItemsPerArray)
                {
                    throw new AllocationError("OfflineAllocationCapacityExceeded");
                }

                switch (span.Disposition)
                {
                    case DispositionKind.Approved: Approved = Numbers.Add(Approved, width); break;
                    case DispositionKind.Excluded: Excluded = Numbers.Add(Excluded, width); break;
                    case DispositionKind.Held: Held = Numbers.Add(Held, width); break;
                    default: throw new AllocationError("InvalidOfflineAllocation");
                }

                Spans.Add(span);
            }
        }
    }
}
