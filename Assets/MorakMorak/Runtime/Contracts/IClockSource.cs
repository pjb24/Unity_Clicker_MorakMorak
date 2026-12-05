namespace MorakMorak.Contracts
{
    public interface IClockSource : IMonotonicClockSource
    {
        FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary();
    }
}
