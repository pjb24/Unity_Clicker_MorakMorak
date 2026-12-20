using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class OfflineSettlementCandidate
    {
        internal OfflineSettlementCandidate(ProgressSaveAdmission.Binding binding, OfflineHeadSlice head,
            OfflineSettlementModel.Projection projection, ProgressSaveTime receiptTime, long receiptFence,
            IReadOnlyList<OfflineQueueRange> unnumberedRanges)
        {
            Binding = binding;
            Head = head;
            Projection = projection;
            ReceiptTime = receiptTime;
            ReceiptFence = receiptFence;
            UnnumberedRanges = unnumberedRanges;
        }

        internal ProgressSaveAdmission.Binding Binding { get; }
        public OfflineHeadSlice Head { get; }
        public OfflineSettlementModel.Projection Projection { get; }
        public ProgressSaveRecovery.Result Basis => Head.Range.Allocation.Evidence.History;
        public ExactValue NextIntervalConsumed => Head.Span.To;

        // The numbered queue and unnumbered approvals together describe the remaining work.
        public ProgressSaveTime ReceiptTime { get; }
        public long ReceiptFence { get; }
        public IReadOnlyList<OfflineQueueRange> UnnumberedRanges { get; }
    }
}
