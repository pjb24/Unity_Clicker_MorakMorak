using System;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class StopwatchClockSourceTests
    {
        [Test]
        public void InjectedCounterAndFrequency_KeepExactSignedValuesAndStableDomain()
        {
            long counter = long.MinValue;
            var source = new StopwatchClockSource("fixed-A", () => counter, () => 10000000, () => 0);
            var first = GameplayModelTestData.Valid(source.ReadMonotonic());
            counter = long.MaxValue;
            var second = GameplayModelTestData.Valid(source.ReadMonotonic());
            Assert.That(first.Counter, Is.EqualTo(long.MinValue));
            Assert.That(second.Counter, Is.EqualTo(long.MaxValue));
            Assert.That(second.Epoch, Is.EqualTo(first.Epoch));
            Assert.That(second.Frequency, Is.EqualTo(10000000));
            var other = new StopwatchClockSource("fixed-B", () => 0, () => 1, () => 0);
            Assert.That(GameplayModelTestData.Valid(other.ReadMonotonic()).Epoch, Is.Not.EqualTo(first.Epoch));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void InvalidFrequency_IsAnExplicitFailure(long frequency)
        {
            var source = new StopwatchClockSource("A", () => 0, () => frequency, () => 0);
            ConfigurationTestData.Error(source.ReadMonotonic(), "InvalidFrequency");
        }

        [Test]
        public void FrequencyChange_DoesNotReplaceStableFrequencyOrFallBackToUtc()
        {
            long frequency = 1000;
            int utcReads = 0;
            var source = new StopwatchClockSource("A", () => 17, () => frequency, () => { utcReads++; return 0; });
            GameplayModelTestData.Valid(source.ReadMonotonic());
            frequency = 2000;
            ConfigurationTestData.Error(source.ReadMonotonic(), "FrequencyChanged");
            frequency = 1000;
            Assert.That(GameplayModelTestData.Valid(source.ReadMonotonic()).Frequency, Is.EqualTo(1000));
            Assert.That(utcReads, Is.EqualTo(0));
        }

        [TestCase(-1L)]
        [TestCase(3155378976000000000L)]
        public void InvalidUtcRange_IsRejected(long ticks)
        {
            var source = new StopwatchClockSource("A", () => 0, () => 1, () => ticks);
            ConfigurationTestData.Error(source.ReadUtcBoundary(), "TimestampOutOfRange");
        }

        [TestCase(0L)]
        [TestCase(3155378975999999999L)]
        public void UtcRangeEndpoints_AreExact(long ticks)
        {
            var source = new StopwatchClockSource("A", () => 0, () => 1, () => ticks);
            Assert.That(GameplayModelTestData.Valid(source.ReadUtcBoundary()).Ticks, Is.EqualTo(ticks));
        }

        [Test]
        public void ReaderExceptions_AreFailuresWithoutInventedSamples()
        {
            var source = new StopwatchClockSource("A", () => { throw new InvalidOperationException(); }, () => 1,
                () => { throw new InvalidOperationException(); });
            ConfigurationTestData.Error(source.ReadMonotonic(), "TimeSourceUnavailable");
            ConfigurationTestData.Error(source.ReadUtcBoundary(), "TimeSourceUnavailable");
        }
    }
}
