using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class ProgressSaveTime
    {
        public ProgressSaveTime(ExactValue activePlay, ExactValue simulation, long lastCompletedReceipt,
            ExactValue headConsumed, IEnumerable<PendingSegment> pending)
        {
            ActivePlay = activePlay;
            Simulation = simulation;
            LastCompletedReceipt = lastCompletedReceipt;
            HeadConsumed = headConsumed;
            Pending = GameplayStateLimits.Copy(pending, SessionTimeState.MaximumPendingSegments);
        }

        public ExactValue ActivePlay { get; }
        public ExactValue Simulation { get; }
        public long LastCompletedReceipt { get; }
        public ExactValue HeadConsumed { get; }
        public IReadOnlyList<PendingSegment> Pending { get; }

        public enum PendingRoute
        {
            Running,
            GameplayPause,
            Suspended,
            OfflineAccepted
        }

        public sealed class PendingSegment
        {
            public PendingSegment(long receipt, PendingRoute route, ExactValue duration, IEnumerable<string> productionIds,
                PendingContext context, OfflineSpan offlineSpan)
            {
                Receipt = receipt;
                Route = route;
                Duration = duration;
                ProductionIds = GameplayStateLimits.Copy(productionIds, PrototypePolicyLimits.MaximumAutomations);
                Context = context;
                OfflineSpan = offlineSpan;
            }

            public long Receipt { get; }
            public PendingRoute Route { get; }
            public ExactValue Duration { get; }
            public IReadOnlyList<string> ProductionIds { get; }
            public PendingContext Context { get; }
            public OfflineSpan OfflineSpan { get; }
        }

        public sealed class PendingContext
        {
            public PendingContext(string definitionIdentity, long revision)
            {
                DefinitionIdentity = definitionIdentity;
                Revision = revision;
            }

            public string DefinitionIdentity { get; }
            public long Revision { get; }
        }

        public sealed class OfflineSpan
        {
            public OfflineSpan(long intervalOrdinal, ExactValue from, ExactValue to)
            {
                IntervalOrdinal = intervalOrdinal;
                From = from;
                To = to;
            }

            public long IntervalOrdinal { get; }
            public ExactValue From { get; }
            public ExactValue To { get; }
        }
    }
}
