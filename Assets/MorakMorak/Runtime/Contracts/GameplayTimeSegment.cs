using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    // Captured permissions describe this interval; they do not authorize a live handler.
    public sealed class GameplayTimeSegment
    {
        public GameplayStamp Context { get; }
        public long Receipt { get; }
        public GameplayTimeRoute Route { get; }
        public ExactValue Duration { get; }
        public IReadOnlyList<string> ProductionIds { get; }
        public ProgressSaveTime.OfflineSpan OfflineSpan { get; }

        public GameplayTimeSegment(GameplayStamp context, long receipt, GameplayTimeRoute route, ExactValue duration,
            IEnumerable<string> productionIds, ProgressSaveTime.OfflineSpan offlineSpan = null)
        {
            Context = context;
            Receipt = receipt;
            Route = route;
            Duration = duration;
            OfflineSpan = offlineSpan;
            ProductionIds = GameplayStateLimits.Copy(productionIds, PrototypePolicyLimits.MaximumAutomations);
        }
    }
}
