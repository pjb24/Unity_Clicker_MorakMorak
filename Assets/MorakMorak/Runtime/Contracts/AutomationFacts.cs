using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class AutomationFacts
    {
        public string ContentId { get; }
        public BigInteger Purchases { get; }
        public ExactValue Spent { get; }
        public ExactValue Produced { get; }
        public BigInteger CompletedUnitCycles { get; }

        public AutomationFacts(string contentId, BigInteger purchases, ExactValue spent, ExactValue produced, BigInteger completedUnitCycles)
        {
            ContentId = contentId;
            Purchases = purchases;
            Spent = spent;
            Produced = produced;
            CompletedUnitCycles = completedUnitCycles;
        }
    }
}
