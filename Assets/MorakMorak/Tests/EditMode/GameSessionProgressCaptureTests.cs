using System;
using System.Reflection;
using System.Threading;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameSessionProgressCaptureTests
    {
        [Test]
        public void CapturesLatestPendingWhilePublishedRootIsUnchangedAndSealsDetachedValues()
        {
            var clock = new PairedClock { Ticks = 10 };
            var test = new Fixture(clock);
            Success(test.Session.Observe());
            var root = test.Session.Current;
            var initial = Valid(test.Capture());
            clock.Counter = 500;
            clock.Ticks = 20;
            Success(test.Session.Observe());
            int readsBefore = clock.Reads;

            var capture = Valid(test.Capture());

            Assert.That(test.Session.Current, Is.SameAs(root));
            Assert.That(initial.Time.Pending, Is.Empty);
            Assert.That(capture.Capture.GameplayRevision, Is.EqualTo(root.Gameplay.State.Stamp.Revision));
            Assert.That(capture.Capture.ObservationRevision, Is.EqualTo(2));
            Assert.That(capture.Time.Pending.Count, Is.EqualTo(1));
            Assert.That(capture.Time.Pending[0].Duration, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(capture.Time.Pending[0].Context.Revision, Is.EqualTo(capture.Capture.GameplayRevision));
            Assert.That(capture.Time.ActivePlay, Is.EqualTo(ExactValue.Zero));
            Assert.That(capture.Time.LastCompletedReceipt, Is.Zero);
            Assert.That(capture.Observation.UtcTicks, Is.EqualTo(20));
            Assert.That(capture.Provenance, Is.SameAs(test.Source.Provenance));
            Assert.That(capture.Owner, Is.SameAs(test.Owner));
            Assert.That(clock.Reads, Is.EqualTo(readsBefore));

            Success(test.Session.Advance());
            Success(test.Session.Tap(test.Session.Current.Gameplay.State.Stamp, 1));
            var later = Valid(test.Capture());
            Assert.That(later.Facts.TapCount, Is.GreaterThan(capture.Facts.TapCount));
            Assert.That(later.Time.Pending, Is.Empty);
            Assert.That(capture.Time.Pending.Count, Is.EqualTo(1));
            Assert.That(capture.Facts.TapCount.IsZero, Is.True);
            Assert.That(capture.Observation.UtcTicks, Is.EqualTo(20));
        }

        [Test]
        public void CapturesPartlyConsumedHeadAndAppendsOnlyTheNewObservation()
        {
            var clock = new Clock();
            var test = new Fixture(clock);
            Success(test.Session.Observe());
            clock.Counter = 1000;
            Success(test.Session.Observe());
            var quarter = ExactValue.Create(1, 4);
            Success(test.Session.Advance(1, quarter));
            var root = test.Session.Current;
            clock.Counter = 1500;
            Success(test.Session.Observe());

            var capture = Valid(test.Capture());

            Assert.That(test.Session.Current, Is.SameAs(root));
            Assert.That(capture.Time.HeadConsumed, Is.EqualTo(quarter));
            Assert.That(capture.Time.ActivePlay, Is.EqualTo(quarter));
            Assert.That(capture.Time.Pending.Count, Is.EqualTo(2));
            Assert.That(capture.Time.Pending[0].Duration, Is.EqualTo(ExactValue.One));
            Assert.That(capture.Time.Pending[1].Duration, Is.EqualTo(ExactValue.Create(1, 2)));
        }

        [TestCase("initial", "NoClockObservation")]
        [TestCase("unpaired", "UnpairedObservationUtc")]
        [TestCase("failed", "InjectedUtcFailure")]
        [TestCase("out-of-range", "TimestampOutOfRange")]
        public void UnpairedAndInvalidUtcRemainUnmeasured(string kind, string reason)
        {
            var paired = new PairedClock { Ticks = kind == "out-of-range" ? -1 : 120, UtcFailure = kind == "failed" };
            var test = new Fixture(kind == "unpaired" ? (IMonotonicClockSource)new Clock() : paired);
            if (kind != "initial")
            {
                Success(test.Session.Observe());
            }

            var captured = Valid(test.Capture());
            Assert.That(captured.Observation.UtcStatus, Is.EqualTo(ProgressSaveObservation.Measurement.Unmeasured));
            Assert.That(captured.Observation.UtcTicks, Is.Null);
            Assert.That(captured.Observation.Diagnostic, Is.EqualTo(reason));
            Assert.That(captured.Lifecycle.TimeFaulted, Is.False);
        }

        [Test]
        public void SuspendedWallStartRemainsSeparateFromObservationAndResumeDiscardsItsAssociation()
        {
            var clock = new PairedClock { Ticks = 100, WallTicks = 200 };
            var test = new Fixture(clock);
            Success(test.Session.SetGameplayPaused(true));
            Success(test.Session.Suspend());
            int reads = clock.Reads;
            var suspended = Valid(test.Capture());
            Assert.That(suspended.Lifecycle.Paused, Is.True);
            Assert.That(suspended.Lifecycle.Suspended, Is.True);
            Assert.That(suspended.Lifecycle.WallStartUtcTicks, Is.EqualTo(200));
            Assert.That(suspended.Observation.UtcTicks, Is.EqualTo(100));
            Assert.That(clock.Reads, Is.EqualTo(reads));

            clock.Counter = 1000;
            clock.WallTicks = 300;
            Success(test.Session.Resume());
            var resumed = Valid(test.Capture());
            Assert.That(resumed.Capture.ObservationRevision, Is.EqualTo(suspended.Capture.ObservationRevision + 1));
            Assert.That(resumed.Observation.UtcTicks, Is.Null);
            Assert.That(resumed.Observation.Diagnostic, Is.EqualTo("UnpairedObservationUtc"));
            Assert.That(resumed.Lifecycle.WallStartUtcTicks, Is.Null);
            Assert.That(resumed.Lifecycle.Paused, Is.True);
        }

        [Test]
        public void RejectsOtherOwnerSourceAndClosedSession()
        {
            var test = new Fixture(new Clock());
            var owner = Valid(ProgressSaveKey.Create("game-0002", "slot-0001"));
            Assert.That(test.Session.CaptureProgress(owner, test.Source).Error.Code, Is.EqualTo("SaveOwnerMismatch"));
            var otherSource = ProgressSaveGameplayValidationTests.Source(revision: 2);
            Assert.That(test.Session.CaptureProgress(test.Owner, otherSource).Error.Code, Is.EqualTo("InconsistentSaveProvenance"));
            Success(test.Session.Close());
            Assert.That(test.Capture().Error.Code, Is.EqualTo("SessionClosed"));
        }

        [Test]
        public void RejectsReentrantAndForeignThreadCapture()
        {
            var clock = new PairedClock();
            var test = new Fixture(clock);
            FeatureValidationResult<SessionProgressCapture> reentrant = null;
            clock.OnRead = () => reentrant = test.Capture();
            Success(test.Session.Observe());
            Assert.That(reentrant.Error.Code, Is.EqualTo("SessionRequestInProgress"));

            FeatureValidationResult<SessionProgressCapture> foreign = null;
            var thread = new Thread(() => foreign = test.Capture());
            thread.Start();
            thread.Join();
            Assert.That(foreign.Error.Code, Is.EqualTo("SessionThreadMismatch"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RejectsInconsistentPendingStampOrPublishedAxes(bool changedAxes)
        {
            var test = new Fixture(new Clock());
            var root = test.Session.Current;
            var stamp = root.Gameplay.State.Stamp;
            var otherStamp = changedAxes ? stamp : new GameplayStamp(stamp.Owner, stamp.Evaluation, stamp.DefinitionIdentity, stamp.Revision + 1);
            var axis = changedAxes ? ExactValue.One : ExactValue.Zero;
            var badPending = new SessionTimeState(otherStamp, axis, axis, 0, ExactValue.Zero, Array.Empty<GameplayTimeSegment>());
            // Inject an invariant violation that normal GameSession requests never produce.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var holder = typeof(GameSession).GetField("_holder", flags).GetValue(test.Session);
            holder.GetType().GetField("Pending", flags).SetValue(holder, badPending);

            var capture = test.Capture();

            Assert.That(capture.Error.Code, Is.EqualTo("InconsistentSaveCapture"));
            Assert.That(capture.Error.Field, Is.EqualTo(changedAxes ? "#/payload/time" : "#/payload/capture"));
            Assert.That(test.Session.Current, Is.SameAs(root));
        }

        private sealed class Fixture
        {
            internal readonly ProgressSaveSource Source = ProgressSaveGameplayValidationTests.Source();
            internal readonly ProgressSaveKey Owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            internal readonly GameSession Session;

            internal Fixture(IMonotonicClockSource clock)
            {
                var supply = new PrototypeSupplyTestData();
                Session = Valid(GameSession.Create(Source.Definition, supply.Configuration.Catalog, supply.Configuration.Graph,
                    new ConfigurationJsonCodec(), clock));
            }

            internal FeatureValidationResult<SessionProgressCapture> Capture() => Session.CaptureProgress(Owner, Source);
        }

        private sealed class PairedClock : IObservationClockSource, IClockSource
        {
            internal long Counter;
            internal long Ticks;
            internal long WallTicks;
            internal bool UtcFailure;
            internal int Reads;
            internal Action OnRead;

            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic() =>
                FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("capture-test", Counter, 1000));

            public FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary() =>
                FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(WallTicks));

            public FeatureValidationResult<SessionClockObservation> ReadObservation()
            {
                Reads++;
                if (OnRead != null)
                {
                    OnRead();
                }

                var utc = UtcFailure ? FeatureValidationResult<UtcBoundarySample>.Failure(new FeatureDiagnostic("InjectedUtcFailure", "clock"))
                    : FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(Ticks));
                return FeatureValidationResult<SessionClockObservation>.Success(new SessionClockObservation(ReadMonotonic().Value, utc));
            }
        }
    }
}
