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

        public GameplayTimeSegment(GameplayStamp context, long receipt, GameplayTimeRoute route, ExactValue duration, IEnumerable<string> productionIds)
        {
            Context = context;
            Receipt = receipt;
            Route = route;
            Duration = duration;
            ProductionIds = GameplayStateLimits.Copy(productionIds, PrototypePolicyLimits.MaximumAutomations);
        }
    }
}
