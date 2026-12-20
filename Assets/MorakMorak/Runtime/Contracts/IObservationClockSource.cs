namespace MorakMorak.Contracts
{
    // Only a source that can associate UTC with this exact monotonic observation implements this port.
    public interface IObservationClockSource : IMonotonicClockSource
    {
        FeatureValidationResult<SessionClockObservation> ReadObservation();
    }

    public sealed class SessionClockObservation
    {
        public SessionClockObservation(MonotonicClockSample monotonic, FeatureValidationResult<UtcBoundarySample> utc = null)
        {
            Monotonic = monotonic;
            Utc = utc;
        }

        public MonotonicClockSample Monotonic { get; }
        public FeatureValidationResult<UtcBoundarySample> Utc { get; }
    }
}
