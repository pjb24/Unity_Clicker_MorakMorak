namespace MorakMorak.Contracts
{
    public sealed class UtcBoundarySample
    {
        public long Ticks { get; }
        public UtcBoundarySample(long ticks) { Ticks = ticks; }
    }
}
