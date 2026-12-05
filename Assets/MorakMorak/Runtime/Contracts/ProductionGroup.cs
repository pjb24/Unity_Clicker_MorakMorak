using System.Numerics;

namespace MorakMorak.Contracts
{
    // Detached input. Core checks the values against the current policy and owned total.
    public sealed class ProductionGroup
    {
        public string AutomationId { get; }
        public string ResourceId { get; }
        public string DefinitionIdentity { get; }
        public BigInteger Quantity { get; }
        public ExactValue Period { get; }
        public ExactValue Production { get; }
        public ExactValue Progress { get; }

        public ProductionGroup(string automationId, string resourceId, string definitionIdentity, BigInteger quantity,
            ExactValue period, ExactValue production, ExactValue progress)
        {
            AutomationId = automationId;
            ResourceId = resourceId;
            DefinitionIdentity = definitionIdentity;
            Quantity = quantity;
            Period = period;
            Production = production;
            Progress = progress;
        }
    }
}
