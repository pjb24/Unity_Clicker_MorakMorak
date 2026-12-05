using System;
using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class LifecycleTestData
    {
        internal readonly Clock Source = new Clock();
        internal readonly GameSessionTestData Game;
        internal GameSession Session { get { return Game.Session; } }
        internal LifecycleTestData(int owned = 1) { Game = new GameSessionTestData(firstOwned: owned, clock: Source); }

        internal sealed class Clock : IClockSource
        {
            internal long Counter;
            internal long Utc = 1000000000;
            internal long Frequency = 1000;
            internal string Epoch = "lifecycle-A";
            internal string MonotonicError;
            internal string UtcError;
            internal int Reads;
            internal int UtcReads;
            internal Action OnRead;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                Reads++;
                if (OnRead != null) { OnRead(); }
                return MonotonicError == null ? FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample(Epoch, Counter, Frequency))
                    : FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic(MonotonicError, "fake.monotonic"));
            }
            public FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary()
            {
                UtcReads++;
                return UtcError == null ? FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(Utc))
                    : FeatureValidationResult<UtcBoundarySample>.Failure(new FeatureDiagnostic(UtcError, "fake.utc"));
            }
        }
    }
}
