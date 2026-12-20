using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class OfflineSettlementQueueCandidate
    {
        internal OfflineSettlementQueueCandidate(OfflineSettlementCandidate settlement, OfflineBoundaryLedgerCandidate boundary,
            IReadOnlyList<ProgressSaveLedger.Interval> intervals, ProgressSaveTime time)
        {
            Settlement = settlement;
            Boundary = boundary;
            Intervals = intervals;
            Time = time;
        }

        public OfflineSettlementCandidate Settlement { get; }
        public OfflineBoundaryLedgerCandidate Boundary { get; } // Original boundary proposal, before the new consumption.
        public IReadOnlyList<ProgressSaveLedger.Interval> Intervals { get; }
        public ProgressSaveTime Time { get; }
    }
}
