using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FactDelta
    {
        public GameplayStamp Before { get; }
        public GameplayStamp After { get; }
        public long FirstReceipt { get; }
        public long LastReceipt { get; }
        public IReadOnlyList<GameplayFact> Entries { get; }

        public FactDelta(GameplayStamp before, GameplayStamp after, IEnumerable<GameplayFact> entries, long firstReceipt = 0, long lastReceipt = 0)
        {
            Before = before;
            After = after;
            FirstReceipt = firstReceipt;
            LastReceipt = lastReceipt;
            Entries = GameplayStateLimits.Copy(entries, GameplayStateLimits.MaximumFactsPerDelta);
        }
    }
}
