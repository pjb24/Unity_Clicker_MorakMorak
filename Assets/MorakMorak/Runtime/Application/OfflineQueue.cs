using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    internal sealed class OfflineQueue
    {
        internal Result Basis { get; }
        internal long Fence { get; }
        internal IReadOnlyList<long> Awaiting { get; }
        internal IReadOnlyList<OfflineQueueRange> Staged { get; }
        internal bool HasBarrier => Awaiting.Count != 0 || Staged.Count != 0;
        internal bool CanCloseWithoutAward(long? ordinal) => ordinal.HasValue && Staged.Count == 0
            && Awaiting.Count == 1 && Awaiting[0] == ordinal.Value;

        private OfflineQueue(Result basis, long fence, IReadOnlyList<long> awaiting, IReadOnlyList<OfflineQueueRange> staged)
        {
            Basis = basis;
            Fence = fence;
            Awaiting = awaiting;
            Staged = staged;
        }

        internal static OfflineQueue FromRestore(Result basis, SessionTimeState time, SessionAbsence absence,
            bool featureBlocked, NumericBudget budget)
        {
            var queued = new HashSet<long>(time.Pending.Where(row => row.OfflineSpan != null).Select(row => row.OfflineSpan.IntervalOrdinal));
            bool measured = !featureBlocked && !absence.IsExcluded && absence.Timing.Status == OfflineUtcStatus.Forward;
            return FromBasis(basis, LastReceipt(time), queued, measured, new NumericPolicy(budget));
        }

        internal static OfflineQueue FromSuspension(OfflineIntervalAllocation allocation, NumericPolicy numbers)
        {
            var basis = allocation.Evidence.History;
            var queued = new HashSet<long>(basis.Candidate.Payload.Time.Pending.Where(row => row.OfflineSpan != null)
                .Select(row => row.OfflineSpan.IntervalOrdinal));
            return FromBasis(basis, allocation.Absence.LastForegroundReceipt, queued, true, numbers);
        }

        private static OfflineQueue FromBasis(Result basis, long fence, HashSet<long> queued, bool measuredOpen, NumericPolicy numbers)
        {
            var awaiting = new List<long>();
            foreach (var interval in basis.Candidate.Payload.Ledger.Intervals)
            {
                if (interval.End == null)
                {
                    if (measuredOpen)
                    {
                        awaiting.Add(interval.Ordinal);
                    }
                    continue;
                }
                if (queued.Contains(interval.Ordinal)) { continue; }
                var approved = ExactValue.Zero;
                foreach (var span in interval.Spans)
                {
                    if (span.Disposition == DispositionKind.Approved)
                    {
                        approved = numbers.Add(approved, numbers.Subtract(span.RawTo, span.RawFrom));
                    }
                }
                if (!approved.Equals(ExactValue.Zero) && numbers.Compare(approved, interval.Consumed) > 0)
                {
                    awaiting.Add(interval.Ordinal);
                }
            }
            return new OfflineQueue(basis, fence, awaiting.AsReadOnly(), Array.Empty<OfflineQueueRange>());
        }

        internal static long LastReceipt(SessionTimeState time) =>
            time.Pending.Count == 0 ? time.LastCompletedReceipt : time.Pending[time.Pending.Count - 1].Receipt;

        internal OfflineQueue Add(IReadOnlyList<OfflineQueueRange> ranges)
        {
            var staged = new List<OfflineQueueRange>(Staged);
            staged.AddRange(ranges);
            return new OfflineQueue(Basis, Fence, Array.AsReadOnly(Awaiting.Skip(1).ToArray()), staged.AsReadOnly());
        }

        internal OfflineQueue AfterSettlement(Result basis, SessionTimeState time)
        {
            long fence = Math.Max(Fence, time.LastCompletedReceipt);
            foreach (var row in time.Pending)
            {
                if (row.OfflineSpan != null) { fence = Math.Max(fence, row.Receipt); }
            }
            // All staged ranges are included in the confirmed, now numbered queue.
            return new OfflineQueue(basis, fence, Awaiting, Array.Empty<OfflineQueueRange>());
        }

        internal OfflineQueue AfterCompaction(Result basis, IReadOnlyList<OfflineQueueRange> staged) =>
            new OfflineQueue(basis, Fence, Awaiting, staged);

        internal OfflineQueue AfterExclusion(Result basis, long ordinal) => CanCloseWithoutAward(ordinal)
            ? new OfflineQueue(basis, Fence, Array.Empty<long>(), Staged) : this;
    }

    public sealed class OfflineQueueRange
    {
        internal OfflineQueueRange(OfflineIntervalAllocation allocation, DispositionSpan rawRange,
            ExactValue approvedFrom, ExactValue approvedTo, ExactValue resumeFrom)
        {
            Allocation = allocation;
            RawRange = rawRange;
            ApprovedSpan = new ProgressSaveTime.OfflineSpan(allocation.Evidence.Interval.Ordinal, approvedFrom, approvedTo);
            ResumeFrom = resumeFrom;
        }

        public OfflineIntervalAllocation Allocation { get; }
        public DispositionSpan RawRange { get; }
        public ProgressSaveTime.OfflineSpan ApprovedSpan { get; }
        public ExactValue ResumeFrom { get; }
    }

    public sealed class OfflineHeadSlice
    {
        internal OfflineHeadSlice(GameplaySnapshot gameplay, SessionTimeState time, object queueVersion, OfflineQueueRange range, long? receipt,
            ExactValue headEnd, ExactValue from, ExactValue to, ExactValue duration, ExactValue remaining)
        {
            Gameplay = gameplay;
            Time = time;
            QueueVersion = queueVersion;
            Range = range;
            Receipt = receipt;
            HeadEnd = headEnd;
            Span = new ProgressSaveTime.OfflineSpan(range.ApprovedSpan.IntervalOrdinal, from, to);
            Duration = duration;
            RemainingApproved = remaining;
        }

        public GameplaySnapshot Gameplay { get; }
        public ExactValue Simulation => Time.Simulation;
        public OfflineQueueRange Range { get; }
        public long? Receipt { get; }
        public ProgressSaveTime.OfflineSpan Span { get; }
        public ExactValue Duration { get; }
        public ExactValue RemainingApproved { get; }
        internal SessionTimeState Time { get; }
        internal object QueueVersion { get; }
        internal ExactValue HeadEnd { get; }
    }

    public sealed class OfflineProductionCalculation
    {
        internal OfflineProductionCalculation(OfflineHeadSlice head, OfflineProductionProjection production)
        {
            Head = head;
            Production = production;
        }

        public OfflineHeadSlice Head { get; }
        public OfflineProductionProjection Production { get; }
    }
}
