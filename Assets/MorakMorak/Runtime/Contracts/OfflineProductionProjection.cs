using System;
using System.Collections.Generic;
using System.Numerics;

namespace MorakMorak.Contracts
{
    // Calculation output. The settlement and publication paths own the live state.
    public sealed class OfflineProductionProjection
    {
        public OfflineProductionProjection(IEnumerable<AutomationState> automations, IEnumerable<Item> items,
            ExactValue acquired, ExactValue balance, ExactValue simulation = null, IEnumerable<OfflineProductionEffect.Timer> timers = null)
        {
            Automations = GameplayStateLimits.Copy(automations, PrototypePolicyLimits.MaximumAutomations);
            Items = GameplayStateLimits.Copy(items, PrototypePolicyLimits.MaximumAutomations);
            Acquired = acquired;
            Balance = balance;
            Simulation = simulation;
            Timers = GameplayStateLimits.Copy(timers ?? Array.Empty<OfflineProductionEffect.Timer>(), SessionTimeState.MaximumPendingSegments);
        }

        public IReadOnlyList<AutomationState> Automations { get; }
        public IReadOnlyList<Item> Items { get; }
        public ExactValue Acquired { get; }
        public ExactValue Balance { get; }
        public ExactValue Simulation { get; }
        public IReadOnlyList<OfflineProductionEffect.Timer> Timers { get; }

        public sealed class Item
        {
            public Item(BigInteger completedCycles, ExactValue progress, ProgressSaveLedger.ProductionDelta delta)
            {
                CompletedCycles = completedCycles;
                Progress = progress;
                Delta = delta;
            }

            public BigInteger CompletedCycles { get; }
            public ExactValue Progress { get; }
            public ProgressSaveLedger.ProductionDelta Delta { get; }
        }
    }
}
