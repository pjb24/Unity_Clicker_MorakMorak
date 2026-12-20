using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    // A boundary proposal carries its predecessor. Positive closed durations still need allocation and queue validation.
    public sealed class OfflineBoundaryLedgerCandidate
    {
        internal OfflineBoundaryLedgerCandidate(ProgressSaveRecovery.Result basis, GenerationLink successor,
            Interval interval, long nextIntervalOrdinal, bool isReplay, SessionProgressCapture openingCapture)
        {
            Basis = basis;
            Successor = successor;
            Interval = interval;
            NextIntervalOrdinal = nextIntervalOrdinal;
            IsReplay = isReplay;
            OpeningCapture = openingCapture;
            var ledger = basis.File.Original.Payload.Ledger;
            var prior = new List<GenerationLink>(ledger.PriorGenerations)
            {
                new GenerationLink(ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId)
            };
            PriorGenerations = prior.AsReadOnly();
            var intervals = ledger.Intervals.Where(row => row.Ordinal != interval.Ordinal).ToList();
            var insertion = intervals.FindIndex(row => row.Ordinal > interval.Ordinal);
            intervals.Insert(insertion < 0 ? intervals.Count : insertion, interval);
            Intervals = intervals.AsReadOnly();
        }

        public ProgressSaveRecovery.Result Basis { get; }
        public ProgressSaveKey Owner => Basis.File.Original.Header.Owner;
        public string LineageId => Basis.File.Original.Payload.Ledger.LineageId;
        public GenerationLink Successor { get; }
        public long NextIntervalOrdinal { get; }
        public IReadOnlyList<GenerationLink> PriorGenerations { get; }
        public IReadOnlyList<Interval> Intervals { get; }
        public Interval Interval { get; }
        public SessionProgressCapture OpeningCapture { get; }
        public bool IsReplay { get; }
        public bool RequiresAllocation => Interval.RawDuration != null && Interval.RawDuration.Numerator.Sign > 0 && Interval.Spans.Count == 0;
    }
}
