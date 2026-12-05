namespace MorakMorak.Contracts
{
    public sealed class MonotonicClockSample
    {
        public string Epoch { get; }
        public long Counter { get; }
        public long Frequency { get; }

        public MonotonicClockSample(string epoch, long counter, long frequency)
        {
            Epoch = epoch;
            Counter = counter;
            Frequency = frequency;
        }
    }
}
