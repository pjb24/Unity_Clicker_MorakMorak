using System;
using System.Diagnostics;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class StopwatchClockSource : IClockSource, IObservationClockSource
    {
        private readonly string _epoch;
        private readonly Func<long> _counter;
        private readonly Func<long> _frequency;
        private readonly Func<long> _utcTicks;
        private long _stableFrequency;

        public StopwatchClockSource() : this(Guid.NewGuid().ToString("N"), ReadSystemCounter, ReadSystemFrequency, ReadSystemUtcTicks) { }

        // Injected readers make boundary/error contracts testable without a wall clock.
        public StopwatchClockSource(string epoch, Func<long> counter, Func<long> frequency, Func<long> utcTicks)
        {
            if (string.IsNullOrWhiteSpace(epoch) || counter == null || frequency == null || utcTicks == null)
            {
                throw new ArgumentException("A clock requires one stable source domain and readers.");
            }
            _epoch = epoch; _counter = counter; _frequency = frequency; _utcTicks = utcTicks;
        }

        public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
        {
            try
            {
                long frequency = _frequency();
                if (frequency <= 0) { return Fail<MonotonicClockSample>("InvalidFrequency"); }
                if (_stableFrequency != 0 && _stableFrequency != frequency) { return Fail<MonotonicClockSample>("FrequencyChanged"); }
                long counter = _counter();
                _stableFrequency = frequency;
                return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample(_epoch, counter, frequency));
            }
            catch (Exception error) { return Fail<MonotonicClockSample>("TimeSourceUnavailable", error.GetType().Name); }
        }

        public FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary()
        {
            try
            {
                long ticks = _utcTicks();
                if (ticks < 0 || ticks > 3155378975999999999L) { return Fail<UtcBoundarySample>("TimestampOutOfRange"); }
                return FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(ticks));
            }
            catch (Exception error) { return Fail<UtcBoundarySample>("TimeSourceUnavailable", error.GetType().Name); }
        }

        public FeatureValidationResult<SessionClockObservation> ReadObservation()
        {
            var monotonic = ReadMonotonic();
            if (!monotonic.IsValid) { return FeatureValidationResult<SessionClockObservation>.Failure(monotonic.Error); }

            // Both reads belong to this synchronous session observation. UTC describes its
            // boundary in read order, without claiming simultaneous physical samples.
            return FeatureValidationResult<SessionClockObservation>.Success(
                new SessionClockObservation(monotonic.Value, ReadUtcBoundary()));
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string details = null) where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, "clock", details: details));
        }

        private static long ReadSystemCounter()
        {
            if (!Stopwatch.IsHighResolution) { throw new NotSupportedException(); }
            return Stopwatch.GetTimestamp();
        }
        private static long ReadSystemFrequency() { return Stopwatch.Frequency; }
        private static long ReadSystemUtcTicks() { return DateTime.UtcNow.Ticks; }
    }
}
