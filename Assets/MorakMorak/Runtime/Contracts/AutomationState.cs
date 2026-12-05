using System.Collections.Generic;
using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class AutomationState
    {
        public string ContentId { get; }
        public BigInteger Owned { get; }
        public BigInteger PurchaseIndex { get; }
        public IReadOnlyList<ProductionGroup> Groups { get; }

        public AutomationState(string contentId, BigInteger owned, BigInteger purchaseIndex, IEnumerable<ProductionGroup> groups)
        {
            ContentId = contentId;
            Owned = owned;
            PurchaseIndex = purchaseIndex;
            Groups = GameplayStateLimits.Copy(groups, GameplayStateLimits.MaximumGroups);
        }
    }
}
