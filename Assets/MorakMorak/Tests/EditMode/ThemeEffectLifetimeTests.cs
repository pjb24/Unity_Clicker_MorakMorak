using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeEffectLifetimeTests
    {
        private sealed class Clock : IMonotonicClockSource
        {
            internal MonotonicClockSample Sample = new MonotonicClockSample("presentation-test", 0, 1000);
            internal string Mode = "ok";
            internal int Reads;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                Reads++;
                if (Mode == "throw") { throw new InvalidOperationException("test clock unavailable"); }
                if (Mode == "null") { return null; }
                return Mode == "fail" ? FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic("TimeSourceUnavailable", "test.clock"))
                    : FeatureValidationResult<MonotonicClockSample>.Success(Sample);
            }
        }
        private GameplayModelTestData _data;
        private Clock _clock;
        [SetUp] public void SetUp() { _data = new GameplayModelTestData(); _clock = new Clock(); }
        private static Dictionary<string, ThemeAssetCatalogSnapshot.Effect> Settings(int duration = 1000, int capacity = 2)
        {
            return new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>
            {
                { "tap-success-effect", new ThemeAssetCatalogSnapshot.Effect("tap-effect", duration, capacity, "panel-local") },
                { "purchase-success-effect", new ThemeAssetCatalogSnapshot.Effect("purchase-effect", duration, capacity, "anchor-local") }
            };
        }
        private ThemeEffectLifetime Model(int duration = 1000, int capacity = 2)
        { return new ThemeEffectLifetime(_data.Stamp, 7, Settings(duration, capacity), _clock); }
        private ThemeEffectRequest Request(long revision, long sequence = -1, string action = "tap", long generation = 7, GameplayStamp stamp = null)
        { return new ThemeEffectRequest(stamp ?? _data.At(revision), generation, sequence < 0 ? revision : sequence, action, action == "purchase" ? "automation-0001" : null, ExactValue.One, ExactValue.Zero, ExactValue.Zero); }
        private static ThemeEffectLease Acquire(ThemeEffectLifetime model, ThemeEffectRequest request)
        {
            var result = model.TryAcquirePublished(request);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }

        [TestCase(1)] [TestCase(2000)]
        public void DeadlineExpiresExactlyAtTheConfiguredMillisecondBoundary(int milliseconds)
        {
            _clock.Sample = new MonotonicClockSample("presentation-test", 0, 10000);
            var model = Model(milliseconds); var lease = Acquire(model, Request(1));
            _clock.Sample = new MonotonicClockSample("presentation-test", milliseconds * 10 - 1, 10000);
            Assert.That(model.Advance().IsValid, Is.True); Assert.That(lease.IsActive, Is.True);
            _clock.Sample = new MonotonicClockSample("presentation-test", milliseconds * 10, 10000);
            Assert.That(model.Advance().IsValid, Is.True); Assert.That(lease.State, Is.EqualTo(ThemeEffectLeaseState.Expired)); Assert.That(model.ActiveCount, Is.Zero);
            model.Advance(); lease.Cancel(); lease.Dispose(); Assert.That(model.TryComplete(lease), Is.False);
            Assert.That(lease.State, Is.EqualTo(ThemeEffectLeaseState.Expired));
        }

        [Test]
        public void FractionalTickIntervalsUseExactSecondsRatherThanRoundedMilliseconds()
        {
            _clock.Sample = new MonotonicClockSample("presentation-test", 0, 3);
            var model = Model(500); var lease = Acquire(model, Request(1));
            _clock.Sample = new MonotonicClockSample("presentation-test", 1, 3); model.Advance(); Assert.That(lease.IsActive, Is.True);
            _clock.Sample = new MonotonicClockSample("presentation-test", 2, 3); model.Advance(); Assert.That(lease.State, Is.EqualTo(ThemeEffectLeaseState.Expired));
        }

        [Test]
        public void ExtremeSignedCountersAndFrequencyDoNotOverflowOrExpireEarly()
        {
            _clock.Sample = new MonotonicClockSample("presentation-test", long.MinValue, long.MaxValue);
            var model = Model(2000); var lease = Acquire(model, Request(1));
            _clock.Sample = new MonotonicClockSample("presentation-test", long.MaxValue - 2, long.MaxValue); model.Advance(); Assert.That(lease.IsActive, Is.True);
            _clock.Sample = new MonotonicClockSample("presentation-test", long.MaxValue - 1, long.MaxValue); model.Advance();
            Assert.That(lease.State, Is.EqualTo(ThemeEffectLeaseState.Expired));
        }

        [TestCase("complete")] [TestCase("cancel")] [TestCase("dispose")]
        public void TerminalStateReleasesCapacityOnceAndOldCompletionCannotAffectReplacement(string operation)
        {
            var model = Model(capacity: 1); var old = Acquire(model, Request(1));
            if (operation == "complete") { Assert.That(model.TryComplete(old), Is.True); }
            else if (operation == "cancel") { old.Cancel(); } else { old.Dispose(); }
            var expected = operation == "complete" ? ThemeEffectLeaseState.Completed : ThemeEffectLeaseState.Cancelled;
            Assert.That(old.State, Is.EqualTo(expected)); Assert.That(model.ActiveCount, Is.Zero);
            var replacement = Acquire(model, Request(2));
            Assert.That(model.TryComplete(old), Is.False); old.Cancel(); old.Dispose();
            Assert.That(old.State, Is.EqualTo(expected)); Assert.That(replacement.IsActive, Is.True); Assert.That(model.ActiveCount, Is.EqualTo(1));
        }

        [TestCase("same")] [TestCase("revision")] [TestCase("sequence")]
        public void DuplicateOrNonIncreasingSuccessTokensAreRejectedBeforeClockAccess(string mode)
        {
            var model = Model(); var old = Acquire(model, Request(1)); int reads = _clock.Reads;
            var duplicate = Request(mode == "sequence" ? 2 : 1, mode == "revision" ? 2 : 1);
            ThemeTestData.Error(model.TryAcquirePublished(duplicate), "DuplicateThemeEffectRequest");
            Assert.That(_clock.Reads, Is.EqualTo(reads)); Assert.That(old.IsActive, Is.True); Assert.That(model.ActiveCount, Is.EqualTo(1));
            Acquire(model, Request(2, 2)); Assert.That(model.ActiveCount, Is.EqualTo(2));
        }

        [TestCase("generation", "StaleThemeEffectRequest")]
        [TestCase("scope", "StaleThemeEffectRequest")]
        [TestCase("initial-snapshot", "DuplicateThemeEffectRequest")]
        public void WrongGenerationOrExecutionAndInitialSnapshotsCannotStartEffects(string mode, string code)
        {
            var model = Model();
            var stamp = mode == "scope" ? new GameplayStamp(new GameplayStamp.Scope(), _data.Stamp.Evaluation, _data.Stamp.DefinitionIdentity, 100) : null;
            var invalid = Request(mode == "initial-snapshot" ? 0 : 100, 100, generation: mode == "generation" ? 6 : 7, stamp: stamp);
            ThemeTestData.Error(model.TryAcquirePublished(invalid), code); Assert.That(_clock.Reads, Is.Zero); Assert.That(model.ActiveCount, Is.Zero);
            Acquire(model, Request(1, 1));
        }

        [Test]
        public void CapacityFailureConsumesTokenButPreservesExistingLease()
        {
            var model = Model(capacity: 1); var old = Acquire(model, Request(1)); var rejected = Request(2);
            ThemeTestData.Error(model.TryAcquirePublished(rejected), "PresentationEffectCapacityExceeded");
            Assert.That(old.IsActive, Is.True); Assert.That(model.ActiveCount, Is.EqualTo(1)); old.Cancel();
            int reads = _clock.Reads; ThemeTestData.Error(model.TryAcquirePublished(rejected), "DuplicateThemeEffectRequest");
            Assert.That(_clock.Reads, Is.EqualTo(reads)); Acquire(model, Request(3)); Assert.That(model.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void ExactViewCapacityIsAllowedAndSeventeenthLeaseIsRejected()
        {
            var model = Model(capacity: 8); var leases = new List<ThemeEffectLease>();
            for (int i = 1; i <= 16; i++) { leases.Add(Acquire(model, Request(i, action: i % 2 == 1 ? "tap" : "purchase"))); }
            Assert.That(model.ActiveCount, Is.EqualTo(16));
            ThemeTestData.Error(model.TryAcquirePublished(Request(17)), "PresentationEffectCapacityExceeded");
            Assert.That(model.ActiveCount, Is.EqualTo(16)); model.TryComplete(leases[0]);
            Acquire(model, Request(18)); Assert.That(model.ActiveCount, Is.EqualTo(16));
        }

        [Test]
        public void AliasedRolesShareTheAssetKeysConfiguredCapacity()
        {
            var shared = new ThemeAssetCatalogSnapshot.Effect("shared-effect", 1000, 1, "panel-local");
            var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect> { { "tap-success-effect", shared }, { "purchase-success-effect", shared } };
            var model = new ThemeEffectLifetime(_data.Stamp, 7, settings, _clock); var first = Acquire(model, Request(1));
            ThemeTestData.Error(model.TryAcquirePublished(Request(2, action: "purchase")), "PresentationEffectCapacityExceeded");
            first.Cancel(); Assert.That(Acquire(model, Request(3, action: "purchase")).EffectKey, Is.EqualTo("shared-effect"));
        }

        [Test]
        public void AdmissionExpiresOldLeaseBeforeCheckingCapacity()
        {
            var model = Model(10, 1); var old = Acquire(model, Request(1));
            _clock.Sample = new MonotonicClockSample("presentation-test", 10, 1000);
            var latest = Acquire(model, Request(2)); Assert.That(old.State, Is.EqualTo(ThemeEffectLeaseState.Expired));
            Assert.That(latest.IsActive, Is.True); Assert.That(model.ActiveCount, Is.EqualTo(1));
        }

        [Test]
        public void SettingsAreDetachedAndMissingRolesConsumeTokensWithoutReadingClock()
        {
            var settings = Settings(); var model = new ThemeEffectLifetime(_data.Stamp, 7, settings, _clock); settings.Clear();
            var tap = Acquire(model, Request(1)); var purchase = Acquire(model, Request(2, action: "purchase"));
            Assert.That(tap.EffectKey, Is.EqualTo("tap-effect")); Assert.That(purchase.EffectKey, Is.EqualTo("purchase-effect"));
            var empty = new ThemeEffectLifetime(_data.Stamp, 7, settings, _clock); int reads = _clock.Reads; var request = Request(1);
            ThemeTestData.Error(empty.TryAcquirePublished(request), "ThemeEffectNotConfigured");
            ThemeTestData.Error(empty.TryAcquirePublished(request), "DuplicateThemeEffectRequest"); Assert.That(_clock.Reads, Is.EqualTo(reads));
        }

        [TestCase("rollback", "CounterRegression")]
        [TestCase("epoch", "ClockDomainMismatch")]
        [TestCase("frequency", "FrequencyChanged")]
        [TestCase("zero-frequency", "InvalidFrequency")]
        [TestCase("blank-epoch", "ClockDomainMismatch")]
        [TestCase("null", "MissingTimeSourceResult")]
        [TestCase("fail", "TimeSourceUnavailable")]
        [TestCase("throw", "TimeSourceUnavailable")]
        public void ClockFaultCancelsActiveLeasesAndNewInputMayReanchor(string mode, string diagnostic)
        {
            _clock.Sample = new MonotonicClockSample("presentation-test", 10, 1000);
            var model = Model(); var request = Request(1); var old = Acquire(model, request);
            if (mode == "rollback") { _clock.Sample = new MonotonicClockSample("presentation-test", 9, 1000); }
            else if (mode == "epoch" || mode == "blank-epoch") { _clock.Sample = new MonotonicClockSample(mode == "epoch" ? "other" : "", 10, 1000); }
            else if (mode == "frequency" || mode == "zero-frequency") { _clock.Sample = new MonotonicClockSample("presentation-test", 10, mode == "frequency" ? 2000 : 0); }
            else { _clock.Mode = mode; }
            ThemeTestData.Error(model.Advance(), diagnostic); Assert.That(old.State, Is.EqualTo(ThemeEffectLeaseState.Cancelled)); Assert.That(model.ActiveCount, Is.Zero);
            int reads = _clock.Reads; ThemeTestData.Error(model.TryAcquirePublished(request), "DuplicateThemeEffectRequest"); Assert.That(_clock.Reads, Is.EqualTo(reads));
            _clock.Mode = "ok"; _clock.Sample = new MonotonicClockSample("reanchored-test", 0, 2000);
            var latest = Acquire(model, Request(2)); Assert.That(latest.IsActive, Is.True); Assert.That(model.TryComplete(old), Is.False);
        }

        [TestCase("epoch", "ClockDomainMismatch")] [TestCase("frequency", "InvalidFrequency")]
        public void FirstClockSampleIsValidatedAndFailedAdmissionCannotBeRetried(string mode, string diagnostic)
        {
            _clock.Sample = new MonotonicClockSample(mode == "epoch" ? "" : "presentation-test", 0, mode == "frequency" ? 0 : 1000);
            var model = Model(); var request = Request(1);
            ThemeTestData.Error(model.TryAcquirePublished(request), diagnostic); Assert.That(model.ActiveCount, Is.Zero);
            _clock.Sample = new MonotonicClockSample("presentation-test", 0, 1000);
            ThemeTestData.Error(model.TryAcquirePublished(request), "DuplicateThemeEffectRequest"); Acquire(model, Request(2));
        }

        [Test]
        public void CancelAllIsImmediateIdempotentAndDoesNotResetSuccessWatermarks()
        {
            var model = Model(); var first = Acquire(model, Request(1)); var second = Acquire(model, Request(2, action: "purchase"));
            int reads = _clock.Reads; _clock.Mode = "throw"; model.CancelAll(); model.CancelAll();
            Assert.That(_clock.Reads, Is.EqualTo(reads)); Assert.That(model.ActiveCount, Is.Zero);
            Assert.That(first.State, Is.EqualTo(ThemeEffectLeaseState.Cancelled)); Assert.That(second.State, Is.EqualTo(ThemeEffectLeaseState.Cancelled));
            ThemeTestData.Error(model.TryAcquirePublished(Request(2, action: "purchase")), "DuplicateThemeEffectRequest");
            _clock.Mode = "ok"; Acquire(model, Request(3));
        }

        [Test]
        public void ForeignOwnerAndOldLeaseCannotCompleteAnotherOwnersActiveEffect()
        {
            var first = Model(); var second = Model(); var own = Acquire(first, Request(1)); var foreign = Acquire(second, Request(1));
            Assert.That(first.TryComplete(foreign), Is.False); Assert.That(second.TryComplete(own), Is.False);
            first.Dispose(); own.Cancel(); own.Dispose(); Assert.That(foreign.IsActive, Is.True); Assert.That(second.ActiveCount, Is.EqualTo(1));
            Assert.That(second.TryComplete(foreign), Is.True); Assert.That(second.TryComplete(foreign), Is.False);
        }

        [Test]
        public void ReboundViewUsesItsCurrentPublishedRevisionAsReplayFloor()
        {
            var model = new ThemeEffectLifetime(_data.At(5), 8, Settings(), _clock);
            ThemeTestData.Error(model.TryAcquirePublished(Request(6, generation: 7)), "StaleThemeEffectRequest");
            ThemeTestData.Error(model.TryAcquirePublished(Request(5, generation: 8)), "DuplicateThemeEffectRequest");
            var lease = Acquire(model, Request(6, generation: 8)); Assert.That(lease.Generation, Is.EqualTo(8));
        }

        [Test]
        public void CancelledOptionalOutputDoesNotReplayThePublishedInput()
        {
            var model = Model(); var request = Request(1); Acquire(model, request).Cancel();
            ThemeTestData.Error(model.TryAcquirePublished(request), "DuplicateThemeEffectRequest"); Assert.That(model.ActiveCount, Is.Zero);
            Acquire(model, Request(2));
        }

        [Test]
        public void CloseCancelsAllAndRejectsNewRequestsWithoutReadingClock()
        {
            var model = Model(); var lease = Acquire(model, Request(1)); int reads = _clock.Reads;
            model.Dispose(); model.Dispose(); model.CancelAll();
            Assert.That(model.IsClosed, Is.True); Assert.That(model.ActiveCount, Is.Zero); Assert.That(lease.IsActive, Is.False);
            ThemeTestData.Error(model.Advance(), "ThemeEffectLifetimeClosed"); ThemeTestData.Error(model.TryAcquirePublished(Request(2)), "ThemeEffectLifetimeClosed");
            Assert.That(model.TryComplete(lease), Is.False); lease.Cancel(); lease.Dispose(); Assert.That(_clock.Reads, Is.EqualTo(reads));
        }

        [TestCase("duration-zero")] [TestCase("duration-over")] [TestCase("capacity-zero")] [TestCase("capacity-over")]
        [TestCase("role")] [TestCase("space")] [TestCase("key")] [TestCase("conflicting-alias")]
        public void InvalidSettingsCannotRaiseLifetimeOrCapacityBounds(string mode)
        {
            var settings = Settings();
            settings["tap-success-effect"] = new ThemeAssetCatalogSnapshot.Effect(mode == "key" ? "" : "tap-effect",
                mode == "duration-zero" ? 0 : mode == "duration-over" ? 2001 : 1000,
                mode == "capacity-zero" ? 0 : mode == "capacity-over" ? 9 : 2, mode == "space" ? "scene-global" : "panel-local");
            if (mode == "role") { settings["arbitrary-command"] = settings["tap-success-effect"]; }
            if (mode == "conflicting-alias") { settings["purchase-success-effect"] = new ThemeAssetCatalogSnapshot.Effect("tap-effect", 1001, 2, "panel-local"); }
            Assert.Throws<ArgumentException>(() => new ThemeEffectLifetime(_data.Stamp, 7, settings, _clock)); Assert.That(_clock.Reads, Is.Zero);
        }

        [Test]
        public void NullPortsNegativeGenerationAndNullRequestsFailBeforeClockAccess()
        {
            Assert.Throws<ArgumentNullException>(() => new ThemeEffectLifetime(null, 7, Settings(), _clock));
            Assert.Throws<ArgumentNullException>(() => new ThemeEffectLifetime(_data.Stamp, 7, null, _clock));
            Assert.Throws<ArgumentNullException>(() => new ThemeEffectLifetime(_data.Stamp, 7, Settings(), null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ThemeEffectLifetime(_data.Stamp, -1, Settings(), _clock));
            var model = Model(); ThemeTestData.Error(model.TryAcquirePublished(null), "StaleThemeEffectRequest");
            Assert.That(model.TryComplete(null), Is.False); Assert.That(_clock.Reads, Is.Zero);
        }
    }
}
