namespace MorakMorak.Contracts
{
    public interface IMonotonicClockSource
    {
        FeatureValidationResult<MonotonicClockSample> ReadMonotonic();
    }
}
