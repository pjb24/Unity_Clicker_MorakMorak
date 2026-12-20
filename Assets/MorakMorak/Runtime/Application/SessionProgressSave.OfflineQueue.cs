using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Contracts.ProgressSaveTime;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private const string QueueField = "#/payload/time/pending";

        public FeatureValidationResult<OfflineSettlementQueueCandidate> PrepareOfflineSettlementQueue(ProgressSaveAdmission.Binding binding,
            OfflineSettlementCandidate settlement, Guid? generationId = null, NumericBudget budget = null)
        {
            budget = budget ?? new NumericBudget();
            var verified = RevalidateOfflineSettlement(binding, settlement, budget);
            if (!verified.IsValid) { return QueueFailure(verified.Error); }
            var current = verified.Value;
            var boundary = CreateSettlementBoundary(current, generationId, budget);
            if (!boundary.IsValid) { return QueueFailure(boundary.Error); }

            try
            {
                var numbers = new NumericPolicy(budget);
                var intervals = ProjectIntervals(boundary.Value, current, numbers, budget);
                if (!intervals.IsValid) { return QueueFailure(intervals.Error); }
                var time = MergePending(current, numbers);
                if (!time.IsValid) { return QueueFailure(time.Error); }
                var original = current.Basis.File.ValidationEvidence.Original;
                var check = new ProgressSaveRestoreValidator().ValidateQueueProjection(current.Basis.File.Original.Payload,
                    original.Definition.Policy, intervals.Value, time.Value, current.Projection.GameplayRevision, new ProgressSaveValidationWork());
                return check.IsValid ? FeatureValidationResult<OfflineSettlementQueueCandidate>.Success(
                    new OfflineSettlementQueueCandidate(current, boundary.Value, intervals.Value, check.Value)) : QueueFailure(check.Error);
            }
            catch (PolicyException error)
            {
                return QueueFailure(new FeatureDiagnostic(error.Code, QueueField));
            }
        }

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineBoundaryPartition(ProgressSaveAdmission.Binding binding,
            Result basis, SessionAbsence absence, OfflinePolicySource policy, Result start = null, Guid? generationId = null,
            NumericBudget budget = null, Func<string, OfflinePolicySource> findHistoricalPolicy = null)
        {
            budget = budget ?? new NumericBudget();
            var boundary = PrepareOfflineBoundaryClose(binding, basis, absence, policy, generationId, budget, findHistoricalPolicy, out var effective);
            if (!boundary.IsValid || !boundary.Value.RequiresAllocation) { return boundary; }
            var entry = boundary.Value;
            var evidence = EvaluateOfflineInterval(binding, binding.Session.Current.Gameplay.State.Stamp, basis, entry.Interval.Ordinal, effective, start);
            var allocation = OfflineIntervalAllocation.Prepare(absence, evidence, budget);
            if (!allocation.IsValid) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(allocation.Error); }
            if (!MatchesPartition(basis, entry.Interval, allocation.Value)) { return BoundaryFailure("InvalidOfflineAllocation"); }
            var interval = WithPartition(entry.Interval, allocation.Value, entry.Interval.Consumed);
            var partitioned = new OfflineBoundaryLedgerCandidate(basis, entry.Successor, interval, entry.NextIntervalOrdinal, entry.IsReplay,
                entry.OpeningCapture);
            var original = basis.File.Original.Payload;
            var checkedPartition = new ProgressSaveRestoreValidator().ValidateQueueProjection(original,
                basis.File.ValidationEvidence.Original.Definition.Policy, partitioned.Intervals, original.Time,
                original.Capture.GameplayRevision, new ProgressSaveValidationWork());
            return checkedPartition.IsValid ? FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Success(partitioned)
                : FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(checkedPartition.Error);
        }

        private static FeatureValidationResult<IReadOnlyList<Interval>> ProjectIntervals(OfflineBoundaryLedgerCandidate boundary,
            OfflineSettlementCandidate settlement, NumericPolicy numbers, NumericBudget budget)
        {
            var head = settlement.Head;
            var interval = boundary.Interval;
            var allocation = head.Range.Allocation;
            if (!MatchesPartition(boundary.Basis, interval, allocation) || !allocation.Spans.Contains(head.Range.RawRange)
                || head.Range.RawRange.Disposition != DispositionKind.Approved || head.Span.IntervalOrdinal != interval.Ordinal)
            {
                return IntervalFailure(new FeatureDiagnostic("InvalidOfflineAllocation", BoundaryField));
            }
            if (numbers.Compare(head.Span.To, interval.Consumed) <= 0)
            {
                return IntervalFailure(new FeatureDiagnostic("AlreadyApplied", BoundaryField + "/consumed"));
            }
            if (!head.Span.From.Equals(interval.Consumed) || numbers.Compare(head.Span.From, head.Range.ApprovedSpan.From) < 0
                || numbers.Compare(head.Span.To, head.Range.ApprovedSpan.To) > 0 || numbers.Compare(head.Span.To, allocation.Approved) > 0)
            {
                return IntervalFailure(new FeatureDiagnostic("OutOfOrder", BoundaryField + "/consumed"));
            }

            var replacements = new Dictionary<long, Interval> { [interval.Ordinal] = WithPartition(interval, allocation, head.Span.To) };
            var allocations = new Dictionary<long, OfflineIntervalAllocation> { [interval.Ordinal] = allocation };
            foreach (var range in settlement.UnnumberedRanges)
            {
                long ordinal = range.ApprovedSpan.IntervalOrdinal;
                var remaining = range.Allocation;
                if (allocations.TryGetValue(ordinal, out var known))
                {
                    if (!ReferenceEquals(known, remaining)) { return IntervalFailure(new FeatureDiagnostic("InvalidOfflineAllocation", BoundaryField)); }
                    continue;
                }
                var previous = boundary.Intervals.FirstOrDefault(row => row.Ordinal == ordinal);
                if (previous == null) { return IntervalFailure(new FeatureDiagnostic("InvalidOfflineAllocation", BoundaryField)); }
                if (previous.End == null && remaining.Absence != null)
                {
                    var closed = CloseBoundary(boundary.Basis, remaining.Absence, remaining.Policy,
                        Guid.ParseExact(boundary.Successor.GenerationId, "N"), budget);
                    if (!closed.IsValid) { return IntervalFailure(closed.Error); }
                    previous = closed.Value.Interval;
                }
                if (!MatchesPartition(boundary.Basis, previous, remaining))
                {
                    return IntervalFailure(new FeatureDiagnostic("InvalidOfflineAllocation", BoundaryField));
                }
                allocations.Add(ordinal, remaining);
                replacements.Add(ordinal, WithPartition(previous, remaining, previous.Consumed));
            }
            var intervals = boundary.Intervals.Select(row => replacements.TryGetValue(row.Ordinal, out var changed) ? changed : row).ToArray();
            return FeatureValidationResult<IReadOnlyList<Interval>>.Success(Array.AsReadOnly(intervals));
        }

        private static FeatureValidationResult<ProgressSaveTime> MergePending(OfflineSettlementCandidate settlement, NumericPolicy numbers)
        {
            var time = settlement.ReceiptTime;
            var unnumbered = settlement.UnnumberedRanges;
            var head = settlement.Head;
            if (unnumbered.Count > SessionTimeState.MaximumPendingSegments - time.Pending.Count)
            {
                return TimeFailure("PendingTimeCapacityExceeded");
            }

            var completed = time.LastCompletedReceipt;
            var offset = time.HeadConsumed;
            bool newHead = !head.Receipt.HasValue;
            if (newHead && (completed != settlement.ReceiptFence || !offset.Equals(ExactValue.Zero)))
            {
                return TimeFailure("OutOfOrder");
            }
            if (newHead && head.Span.To.Equals(head.HeadEnd))
            {
                if (completed == long.MaxValue) { return TimeFailure("TimeSequenceExhausted"); }
                completed++;
            }
            var rows = new List<PendingSegment>(time.Pending.Count + unnumbered.Count);
            int index = 0;
            while (index < time.Pending.Count && time.Pending[index].Receipt <= settlement.ReceiptFence)
            {
                rows.Add(time.Pending[index++]);
            }
            long receipt = rows.Count == 0 ? completed : rows[rows.Count - 1].Receipt;
            var stamp = head.Gameplay.State.Stamp;
            var context = new PendingContext(stamp.DefinitionIdentity, stamp.Revision);
            foreach (var range in unnumbered)
            {
                var span = range.ApprovedSpan;
                var consumed = numbers.Subtract(range.ResumeFrom, span.From);
                if (!consumed.Equals(ExactValue.Zero))
                {
                    if (rows.Count != 0 || !offset.Equals(ExactValue.Zero)) { return TimeFailure("InvalidProgress"); }
                    offset = consumed;
                }
                if (receipt == long.MaxValue) { return TimeFailure("TimeSequenceExhausted"); }
                rows.Add(new PendingSegment(++receipt, PendingRoute.OfflineAccepted, numbers.Subtract(span.To, span.From),
                    range.RawRange.ProductionIds, context, span));
            }
            for (; index < time.Pending.Count; index++)
            {
                if (receipt == long.MaxValue) { return TimeFailure("TimeSequenceExhausted"); }
                var row = time.Pending[index];
                receipt++;
                rows.Add(receipt == row.Receipt ? row : new PendingSegment(receipt, row.Route, row.Duration, row.ProductionIds, row.Context, row.OfflineSpan));
            }
            return FeatureValidationResult<ProgressSaveTime>.Success(new ProgressSaveTime(time.ActivePlay, time.Simulation, completed, offset, rows));
        }

        private static bool MatchesPartition(Result basis, Interval interval, OfflineIntervalAllocation allocation) =>
            interval.End != null && allocation.Evidence != null && allocation.Evidence.HasVerifiedStart && allocation.Evidence.HasVerifiedPolicy
            && ReferenceEquals(basis, allocation.Evidence.History) && allocation.Evidence.Interval.Ordinal == interval.Ordinal
            && allocation.Evidence.Interval.Start.BoundaryId == interval.Start.BoundaryId
            && Equals(interval.RawDuration, allocation.RawDuration) && interval.Consumed.Equals(allocation.Consumed)
            && OfflineIntervalEligibility.MatchesPolicySource(interval.PolicySource, basis.File.Original.Payload.Provenance, allocation.Policy)
            && (interval.Spans.Count == 0 || interval.Spans.SequenceEqual(allocation.Spans));

        private static Interval WithPartition(Interval interval, OfflineIntervalAllocation allocation, ExactValue consumed) =>
            new Interval(interval.Ordinal, interval.Start, interval.End, interval.Diagnostic, interval.RawDuration,
                interval.PolicySource, allocation.Spans, consumed);

        private static FeatureValidationResult<OfflineSettlementQueueCandidate> QueueFailure(FeatureDiagnostic error) =>
            FeatureValidationResult<OfflineSettlementQueueCandidate>.Failure(error);

        private static FeatureValidationResult<IReadOnlyList<Interval>> IntervalFailure(FeatureDiagnostic error) =>
            FeatureValidationResult<IReadOnlyList<Interval>>.Failure(error);

        private static FeatureValidationResult<ProgressSaveTime> TimeFailure(string code) =>
            FeatureValidationResult<ProgressSaveTime>.Failure(new FeatureDiagnostic(code, QueueField));
    }
}
