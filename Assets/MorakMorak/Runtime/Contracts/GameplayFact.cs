using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class GameplayFact
    {
        public GameplayFactKind Kind { get; }
        public string ResourceId { get; }
        public string AutomationId { get; }
        public ExactValue Amount { get; }
        public BigInteger OwnedBefore { get; }
        public BigInteger OwnedAfter { get; }
        public BigInteger IndexBefore { get; }
        public BigInteger IndexAfter { get; }
        public ProductionGroup Group { get; }
        public BigInteger Completed { get; }
        public long ReceiptSequence { get; }

        private GameplayFact(GameplayFactKind kind, string resourceId, string automationId, ExactValue amount,
            BigInteger ownedBefore, BigInteger ownedAfter, BigInteger indexBefore, BigInteger indexAfter,
            ProductionGroup group, BigInteger completed, long receiptSequence)
        {
            Kind = kind;
            ResourceId = resourceId;
            AutomationId = automationId;
            Amount = amount;
            OwnedBefore = ownedBefore;
            OwnedAfter = ownedAfter;
            IndexBefore = indexBefore;
            IndexAfter = indexAfter;
            Group = group;
            Completed = completed;
            ReceiptSequence = receiptSequence;
        }

        public static GameplayFact Tap(string resourceId, ExactValue amount)
        {
            return new GameplayFact(GameplayFactKind.Tap, resourceId, null, amount, 0, 0, 0, 0, null, 0, 0);
        }

        public static GameplayFact Purchase(string automationId, string resourceId, ExactValue price, BigInteger ownedBefore,
            BigInteger ownedAfter, BigInteger indexBefore, BigInteger indexAfter)
        {
            return new GameplayFact(GameplayFactKind.AutomationPurchase, resourceId, automationId, price,
                ownedBefore, ownedAfter, indexBefore, indexAfter, null, 0, 0);
        }

        public static GameplayFact Production(ProductionGroup group, BigInteger completed, ExactValue amount, long receiptSequence)
        {
            return new GameplayFact(GameplayFactKind.AutomaticProduction, group == null ? null : group.ResourceId,
                group == null ? null : group.AutomationId, amount, 0, 0, 0, 0, group, completed, receiptSequence);
        }
    }
}
