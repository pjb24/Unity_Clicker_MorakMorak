namespace MorakMorak.Contracts
{
    public sealed class ProductionAdvanceCommand
    {
        public GameplayStamp Expected { get; }
        public long FirstReceipt { get; }
        public ExactValue HeadConsumed { get; }
        public int SegmentCount { get; }
        public ExactValue LastDuration { get; }

        // Null LastDuration consumes the final selected segment's remaining duration.
        public ProductionAdvanceCommand(GameplayStamp expected, long firstReceipt, ExactValue headConsumed, int segmentCount, ExactValue lastDuration = null)
        {
            Expected = expected;
            FirstReceipt = firstReceipt;
            HeadConsumed = headConsumed;
            SegmentCount = segmentCount;
            LastDuration = lastDuration;
        }
    }
}
