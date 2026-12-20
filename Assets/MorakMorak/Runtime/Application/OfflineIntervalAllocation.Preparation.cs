using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class OfflineIntervalAllocation
    {
        public static FeatureValidationResult<OfflineIntervalAllocation> Prepare(OfflineUtcInterval timing, NumericBudget budget = null)
        {
            if (timing == null) { throw new ArgumentNullException(nameof(timing)); }
            return Prepare(timing, timing.Source, null, budget);
        }

        public static FeatureValidationResult<OfflineIntervalAllocation> Prepare(SessionAbsence absence,
            OfflineIntervalEligibility evidence = null, NumericBudget budget = null)
        {
            if (absence == null) { throw new ArgumentNullException(nameof(absence)); }
            if (!absence.IsClosed)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic("OfflineEndEvidenceUnavailable", Field));
            }

            if (evidence != null && !MatchesAbsenceStart(absence, evidence))
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic("OfflineStartEvidenceMismatch", Field));
            }

            return Prepare(absence.Timing, evidence, absence, budget);
        }

        private static FeatureValidationResult<OfflineIntervalAllocation> Prepare(OfflineUtcInterval timing, OfflineIntervalEligibility source,
            SessionAbsence absence, NumericBudget budget)
        {
            if (timing.Status == OfflineUtcStatus.Rejected)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(timing.Diagnostic);
            }

            var policy = source != null && source.HasVerifiedPolicy ? source.Policy : null;
            var raw = timing.RawDuration;
            if (raw == null || raw.Equals(ExactValue.Zero))
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Success(new OfflineIntervalAllocation(raw, policy,
                    new Partition(budget), ExactValue.Zero, timing, absence, timing.Diagnostic, source));
            }

            var recorded = source == null ? null : source.Interval;
            if (recorded != null && recorded.Spans.Count != 0)
            {
                return ReuseRecorded(timing, source, absence, policy, budget);
            }

            bool paused = absence != null ? absence.WasPaused : recorded != null && recorded.Start.Paused;
            if (paused || (absence != null && absence.IsExcluded) || (source != null && source.Status == OfflineEligibilityStatus.Excluded))
            {
                return Build(raw, policy, Whole(raw, OfflineEligibilityStatus.Excluded, paused ? Paused : HistoricalBlocked),
                    budget, timing, absence, source == null ? null : source.Diagnostic, source);
            }

            if (source == null || source.Status == OfflineEligibilityStatus.Held)
            {
                var diagnostic = source == null ? null : source.Diagnostic;
                return Build(raw, policy, Whole(raw, OfflineEligibilityStatus.Held, HoldReason(source)), budget, timing, absence,
                    diagnostic ?? new FeatureDiagnostic("OfflinePolicySourceUnavailable", Field), source);
            }

            var permitted = source.Items.Where(item => item.Status == OfflineEligibilityStatus.Eligible).Select(item => item.ContentId).ToArray();
            if (permitted.Length == 0 && source.Items.Any(item => item.Status == OfflineEligibilityStatus.Held))
            {
                return Build(raw, policy, Whole(raw, OfflineEligibilityStatus.Held, CurrentBlocked), budget, timing, absence,
                    new FeatureDiagnostic("OfflineCurrentItemBlocked", Field), source);
            }

            var range = new EligibilityRange(ExactValue.Zero, raw, OfflineEligibilityStatus.Eligible, null, permitted);
            return Build(raw, policy, new[] { range }, budget, timing, absence, null, source);
        }

        private static bool MatchesAbsenceStart(SessionAbsence absence, OfflineIntervalEligibility evidence)
        {
            if (!evidence.HasVerifiedStart || evidence.Interval.End != null)
            {
                return false;
            }

            var start = evidence.Interval.Start;
            if (absence.RestoreBasis == null ? start.Role != BoundaryRole.Suspend : !ReferenceEquals(absence.RestoreBasis, evidence.History))
            {
                return false;
            }

            var intervals = evidence.History.File.Original.Payload.Ledger.Intervals;
            return intervals.Count != 0 && ReferenceEquals(evidence.Interval, intervals[intervals.Count - 1])
                && start.BoundaryId == absence.StartBoundaryId && start.Paused == absence.WasPaused
                && start.ObservationRevision == absence.Start.Revision && start.UtcStatus == absence.Start.UtcStatus
                && start.UtcTicks == absence.Start.UtcTicks && start.Diagnostic == absence.Start.Diagnostic;
        }

        private static string HoldReason(OfflineIntervalEligibility source)
        {
            if (source != null && source.Diagnostic != null && source.Diagnostic.Code == "OutcomeUnknown")
            {
                return "OutcomeUnknown";
            }

            if (source != null && source.Current != null && source.Diagnostic != null
                && (ReferenceEquals(source.Diagnostic, source.Current.StorageDiagnostic) || source.Diagnostic.Code == "OfflineCurrentFeatureBlocked"))
            {
                return CurrentBlocked;
            }

            return ReviewRequired;
        }

        private static EligibilityRange[] Whole(ExactValue raw, OfflineEligibilityStatus status, string reason) =>
            new[] { new EligibilityRange(ExactValue.Zero, raw, status, reason, Array.Empty<string>()) };

        // A retry keeps the recorded raw spans exactly, even if a prior attempt
        // consumed only part of the approval or current execution is blocked.
        private static FeatureValidationResult<OfflineIntervalAllocation> ReuseRecorded(OfflineUtcInterval timing, OfflineIntervalEligibility source,
            SessionAbsence absence, OfflinePolicySource policy, NumericBudget budget)
        {
            return Validate(() =>
            {
                var partition = new Partition(budget);
                var numbers = partition.Numbers;
                var interval = source.Interval;
                var cursor = ExactValue.Zero;
                var cap = policy == null ? null : policy.Policy.CapSeconds;
                foreach (var span in interval.Spans)
                {
                    if (numbers.Compare(span.RawFrom, cursor) != 0 || numbers.Compare(span.RawTo, cursor) <= 0)
                    {
                        throw new AllocationError("InvalidOfflineAllocation");
                    }

                    if (policy != null && span.Disposition == DispositionKind.Excluded && span.Reason == CapExceeded
                        && (cap == null || numbers.Compare(partition.Approved, cap) != 0))
                    {
                        throw new AllocationError("InvalidOfflineAllocation");
                    }

                    partition.Add(span, numbers.Subtract(span.RawTo, span.RawFrom));
                    cursor = span.RawTo;
                }

                if (numbers.Compare(cursor, timing.RawDuration) != 0 || interval.Consumed.Numerator.Sign < 0
                    || numbers.Compare(interval.Consumed, partition.Approved) > 0
                    || (cap != null && numbers.Compare(partition.Approved, cap) > 0))
                {
                    throw new AllocationError("InvalidOfflineAllocation");
                }

                return new OfflineIntervalAllocation(timing.RawDuration, policy, partition, interval.Consumed, timing, absence, source.Diagnostic, source);
            });
        }
    }
}
