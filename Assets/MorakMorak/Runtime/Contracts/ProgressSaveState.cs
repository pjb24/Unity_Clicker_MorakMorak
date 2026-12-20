using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    // Detached state values. Policy and ownership checks precede creation of a live snapshot.
    public sealed class ProgressSaveState
    {
        public ProgressSaveState(string resourceId, ExactValue balance, IEnumerable<AutomationState> automations)
        {
            ResourceId = resourceId;
            Balance = balance;
            Automations = GameplayStateLimits.Copy(automations, PrototypePolicyLimits.MaximumAutomations);
        }

        public string ResourceId { get; }
        public ExactValue Balance { get; }
        public IReadOnlyList<AutomationState> Automations { get; }
    }
}
