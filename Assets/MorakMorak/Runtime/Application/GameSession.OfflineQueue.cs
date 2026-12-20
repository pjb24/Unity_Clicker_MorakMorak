using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        private const string OfflineQueueField = "offline.queue";
        internal SessionTimeState UnsettledTime => _holder.Pending;
        internal bool HasStagedOfflineHead => OfflineAtHead(_holder);
        internal bool HasQueuedOfflineTime => (_holder.Queue != null && _holder.Queue.HasBarrier)
            || _holder.Pending.Pending.Any(row => row.OfflineSpan != null);

        internal void AdoptExcludedAbsence(ProgressSaveRecovery.Result basis, SessionAbsence absence, long ordinal)
        {
            var holder = _holder;
            var queue = holder.Queue == null ? null : holder.Queue.AfterExclusion(basis, ordinal);
            var pending = Array.AsReadOnly(holder.PendingAbsences.Where(row => row.StartBoundaryId != absence.StartBoundaryId).ToArray());
            _holder = holder.With(queue: queue, pendingAbsences: pending);
        }

        // A fence keeps confirmed receipt numbers stable when newer observations already exist.
        private static bool OfflineAtHead(Holder holder) => holder.Queue != null && holder.Queue.HasBarrier
            && (holder.Pending.Pending.Count == 0 || holder.Pending.Pending[0].Receipt > holder.Queue.Fence);

        internal FeatureValidationResult<IReadOnlyList<OfflineQueueRange>> QueueOffline(GameplayStamp expected, OfflineIntervalAllocation allocation,
            OfflineProductionAvailability availability, NumericBudget budget)
        {
            IReadOnlyList<OfflineQueueRange> added = null;
            var result = Run(request =>
            {
                var source = _holder;
                var numbers = new NumericPolicy(request.Budget);
                var queue = source.Queue;
                var absence = allocation.Absence;
                if (absence != null && absence.RestoreBasis == null && (queue == null || !MatchesQueueSource(queue, allocation)))
                {
                    if ((queue != null && queue.HasBarrier) || !source.PendingAbsences.Contains(absence)
                        || source.Pending.LastCompletedReceipt > absence.LastForegroundReceipt
                        || (!source.Pending.HeadConsumed.Equals(ExactValue.Zero) && source.Pending.Pending[0].Receipt > absence.LastForegroundReceipt))
                    {
                        return Diagnostic("OutOfOrder", OfflineQueueField);
                    }
                    queue = OfflineQueue.FromSuspension(allocation, numbers);
                }
                var denied = CheckOfflineQueue(source, queue, expected, allocation);
                if (denied != null) { return denied; }
                long ordinal = allocation.Evidence.Interval.Ordinal;
                if (!queue.Awaiting.Contains(ordinal))
                {
                    return Diagnostic("AlreadyApplied", OfflineQueueField);
                }
                if (queue.Awaiting[0] != ordinal)
                {
                    return Diagnostic("OutOfOrder", OfflineQueueField);
                }
                var ranges = ReadApprovedRanges(allocation, numbers, TimePolicy.MaximumSegments);
                if (!ranges.IsValid) { return ranges.Error; }
                if (ranges.Value.Count == 0 && !allocation.Held.Equals(ExactValue.Zero))
                {
                    return allocation.Diagnostic ?? Diagnostic("OfflineApprovalRequired", OfflineQueueField);
                }
                if (ranges.Value.Count > SessionTimeState.MaximumPendingSegments - source.Pending.Pending.Count - queue.Staged.Count)
                {
                    return Diagnostic("PendingTimeCapacityExceeded", OfflineQueueField);
                }
                foreach (var range in ranges.Value)
                {
                    denied = CheckOfflineTargets(range, availability);
                    if (denied != null) { return denied; }
                }
                added = ranges.Value;
                _holder = source.With(queue: queue.Add(added));
                return null;
            }, budget, blocksDuringRestore: true);
            return result.IsSuccessful ? FeatureValidationResult<IReadOnlyList<OfflineQueueRange>>.Success(added)
                : Failure<IReadOnlyList<OfflineQueueRange>>(result.Error);
        }

        internal FeatureValidationResult<OfflineHeadSlice> PrepareOfflineHead(GameplayStamp expected, OfflineIntervalAllocation allocation,
            OfflineProductionAvailability availability, ExactValue expectedFrom, ExactValue duration, NumericBudget budget)
        {
            OfflineHeadSlice slice = null;
            var result = Run(request =>
            {
                var source = _holder;
                var denied = CheckOfflineQueue(source, source.Queue, expected, allocation);
                if (denied != null) { return denied; }
                var numbers = new NumericPolicy(request.Budget);
                var pending = source.Pending;
                var head = pending.Pending.Count == 0 ? null : pending.Pending[0];
                OfflineQueueRange range;
                long? receipt = null;
                ExactValue from;
                ExactValue end;
                if (OfflineAtHead(source))
                {
                    range = source.Queue.Staged.FirstOrDefault();
                    if (range == null || !ReferenceEquals(range.Allocation, allocation))
                    {
                        return Diagnostic("OutOfOrder", OfflineQueueField);
                    }
                    from = range.ResumeFrom;
                    end = range.ApprovedSpan.To;
                }
                else
                {
                    var span = head == null ? null : head.OfflineSpan;
                    if (span == null || span.IntervalOrdinal != allocation.Evidence.Interval.Ordinal)
                    {
                        return Diagnostic("OutOfOrder", OfflineQueueField);
                    }
                    from = numbers.Add(span.From, pending.HeadConsumed);
                    end = span.To;
                    receipt = head.Receipt;
                    var ranges = ReadApprovedRanges(allocation, numbers, SavePolicyDocumentLimits.Progress.MaxItemsPerArray);
                    if (!ranges.IsValid) { return ranges.Error; }
                    range = ranges.Value.FirstOrDefault(row => numbers.Compare(row.ResumeFrom, from) <= 0
                        && numbers.Compare(end, row.ApprovedSpan.To) <= 0 && numbers.Compare(from, row.ApprovedSpan.To) < 0);
                    if (range == null || !new HashSet<string>(head.ProductionIds, StringComparer.Ordinal).SetEquals(range.RawRange.ProductionIds))
                    {
                        return Diagnostic("OfflineApprovalRequired", OfflineQueueField);
                    }
                }
                denied = CheckOfflineTargets(range, availability);
                if (denied != null) { return denied; }
                if (expectedFrom == null || !expectedFrom.Equals(from))
                {
                    return Diagnostic("OutOfOrder", OfflineQueueField);
                }
                if (duration == null || duration.Numerator.Sign <= 0 || numbers.Compare(duration, numbers.Subtract(end, from)) > 0)
                {
                    return Diagnostic("InvalidDuration", OfflineQueueField);
                }
                var to = numbers.Add(from, duration);
                slice = new OfflineHeadSlice(source.Root.Gameplay, pending, source, range, receipt, end, from, to, duration,
                    numbers.Subtract(allocation.Approved, to));
                return null;
            }, budget, blocksDuringRestore: true);
            return result.IsSuccessful ? FeatureValidationResult<OfflineHeadSlice>.Success(slice) : Failure<OfflineHeadSlice>(result.Error);
        }

        private FeatureDiagnostic CheckOfflineQueue(Holder source, OfflineQueue queue, GameplayStamp expected, OfflineIntervalAllocation allocation)
        {
            var context = CheckExpected(expected);
            if (context != null) { return context; }
            if (source.Suspended || source.Paused || source.Faulted || _configuration.Lifetime != ConfigurationLifetime.Running)
            {
                return Diagnostic("OfflineSettlementUnavailable", OfflineQueueField);
            }
            var evidence = allocation.Evidence;
            if (queue == null || !MatchesQueueSource(queue, allocation))
            {
                return Diagnostic("OfflineProgressEvidenceMismatch", OfflineQueueField);
            }
            if (evidence.Interval.End == null && (allocation.Absence == null || !source.PendingAbsences.Contains(allocation.Absence)
                || (allocation.Absence.RestoreBasis != null && !ReferenceEquals(allocation.Absence.RestoreBasis, queue.Basis))))
            {
                return Diagnostic("OfflineStartEvidenceMismatch", OfflineQueueField);
            }
            return null;
        }

        private static bool MatchesQueueSource(OfflineQueue queue, OfflineIntervalAllocation allocation)
        {
            var basis = queue.Basis;
            var history = allocation.Evidence.History;
            return basis.Status == ProgressSaveRecovery.Decision.ReadReady && history.ReadVersion == basis.ReadVersion
                && history.File.Original.Payload.Ledger.GenerationId == basis.File.Original.Payload.Ledger.GenerationId;
        }

        private static FeatureDiagnostic CheckOfflineTargets(OfflineQueueRange range, OfflineProductionAvailability availability)
        {
            foreach (string id in range.RawRange.ProductionIds)
            {
                if (!availability.PermittedProductionIds.Contains(id))
                {
                    return new FeatureDiagnostic("OfflineCurrentItemBlocked", OfflineQueueField, id);
                }
            }
            return null;
        }

        private static FeatureValidationResult<IReadOnlyList<OfflineQueueRange>> ReadApprovedRanges(OfflineIntervalAllocation allocation,
            NumericPolicy numbers, int limit)
        {
            var ranges = new List<OfflineQueueRange>();
            var cursor = ExactValue.Zero;
            foreach (var raw in allocation.Spans)
            {
                if (raw.Disposition != DispositionKind.Approved) { continue; }
                var end = numbers.Add(cursor, numbers.Subtract(raw.RawTo, raw.RawFrom));
                if (numbers.Compare(end, allocation.Consumed) > 0)
                {
                    if (ranges.Count == limit)
                    {
                        return Failure<IReadOnlyList<OfflineQueueRange>>(Diagnostic("TimeBatchLimitExceeded", OfflineQueueField));
                    }
                    var from = numbers.Compare(cursor, allocation.Consumed) < 0 ? allocation.Consumed : cursor;
                    ranges.Add(new OfflineQueueRange(allocation, raw, cursor, end, from));
                }
                cursor = end;
            }
            return FeatureValidationResult<IReadOnlyList<OfflineQueueRange>>.Success(ranges.AsReadOnly());
        }
    }
}
