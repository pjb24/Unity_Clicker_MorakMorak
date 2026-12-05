using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class GameStateSnapshot
    {
        public GameplayStamp Stamp { get; }
        public string ResourceId { get; }
        public ExactValue Balance { get; }
        public IReadOnlyList<AutomationState> Automations { get; }

        public GameStateSnapshot(GameplayStamp stamp, string resourceId, ExactValue balance, IEnumerable<AutomationState> automations)
        {
            Stamp = stamp;
            ResourceId = resourceId;
            Balance = balance;
            Automations = GameplayStateLimits.Copy(automations, PrototypePolicyLimits.MaximumAutomations);
        }
    }
}
