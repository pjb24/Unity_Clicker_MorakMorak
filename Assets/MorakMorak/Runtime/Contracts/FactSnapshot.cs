using System.Collections.Generic;
using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class FactSnapshot
    {
        public GameplayStamp Stamp { get; }
        public string ResourceId { get; }
        public BigInteger TapCount { get; }
        public ExactValue TapAcquired { get; }
        public ExactValue ProductionAcquired { get; }
        public ExactValue TotalAcquired { get; }
        public ExactValue PurchaseSpent { get; }
        public IReadOnlyList<AutomationFacts> Automations { get; }
        public IRestoredProgressEvidence RestoreEvidence { get; }

        public FactSnapshot(GameplayStamp stamp, string resourceId, BigInteger tapCount, ExactValue tapAcquired,
            ExactValue productionAcquired, ExactValue totalAcquired, ExactValue purchaseSpent, IEnumerable<AutomationFacts> automations,
            IRestoredProgressEvidence restoreEvidence = null)
        {
            Stamp = stamp;
            ResourceId = resourceId;
            TapCount = tapCount;
            TapAcquired = tapAcquired;
            ProductionAcquired = productionAcquired;
            TotalAcquired = totalAcquired;
            PurchaseSpent = purchaseSpent;
            Automations = GameplayStateLimits.Copy(automations, PrototypePolicyLimits.MaximumAutomations);
            RestoreEvidence = restoreEvidence;
        }
    }
}
