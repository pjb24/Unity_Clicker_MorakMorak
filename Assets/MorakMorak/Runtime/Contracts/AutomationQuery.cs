using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class AutomationQuery
    {
        public string ContentId { get; }
        public BigInteger Owned { get; }
        public BigInteger PurchaseIndex { get; }
        public ExactValue Production { get; }
        public ExactValue Period { get; }
        public FeatureValidationResult<ExactValue> Price { get; }
        public FeatureValidationResult<ExactValue> ProductionRate { get; }
        public FeatureItemAvailabilityState PurchaseAccess { get; }
        public FeatureItemAvailabilityState ProductionAccess { get; }

        public AutomationQuery(string contentId, BigInteger owned, BigInteger purchaseIndex, ExactValue production, ExactValue period,
            FeatureValidationResult<ExactValue> price, FeatureValidationResult<ExactValue> productionRate,
            FeatureItemAvailabilityState purchaseAccess, FeatureItemAvailabilityState productionAccess)
        {
            ContentId = contentId;
            Owned = owned;
            PurchaseIndex = purchaseIndex;
            Production = production;
            Period = period;
            Price = price;
            ProductionRate = productionRate;
            PurchaseAccess = purchaseAccess;
            ProductionAccess = productionAccess;
        }
    }
}
