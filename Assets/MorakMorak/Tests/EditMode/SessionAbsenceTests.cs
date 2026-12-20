using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Tests.EditMode.SessionProgressRestoreTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionAbsenceTests
    {
        [Test]
        public void DuplicateCallbacksLeaveTheSameBoundaryAndNewCounterStartsAtResume()
        {
            var data = new LifecycleTestData();
            Success(data.Session.Resume());
            Assert.That(data.Source.UtcReads, Is.Zero);
            Assert.That(data.Session.Absence, Is.Null);
            Success(data.Session.Observe());
            data.Source.Counter = 500;
            Success(data.Session.Suspend());
            var open = data.Session.Absence;
            Assert.That(open.Start.UtcTicks, Is.EqualTo(data.Source.Utc));
            Assert.That(open.IsClosed, Is.False);
            Success(data.Session.Suspend());
            Assert.That(data.Session.Absence, Is.SameAs(open));
            data.Source.Utc += 2 * TimeSpan.TicksPerSecond;
            data.Source.Counter = 90000;
            Success(data.Session.Resume());

            var closed = data.Session.Absence;
            Assert.That(closed.Identity, Is.SameAs(open.Identity));
            Assert.That(closed.Timing.RawDuration, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(closed.IsExcluded, Is.True);
            Assert.That(closed.IsClosed, Is.True);
            int utcReads = data.Source.UtcReads;
            Success(data.Session.Resume());
            Assert.That(data.Session.Absence, Is.SameAs(closed));
            Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
            data.Source.Counter += 500;
            Success(data.Session.Tick(2));
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void EndSampleRemainsFixedWhenTheMonotonicAnchorFails()
        {
            var data = new LifecycleTestData();
            Success(data.Session.Suspend());
            var open = data.Session.Absence;
            data.Source.Utc += 2 * TimeSpan.TicksPerSecond;
            data.Source.MonotonicError = "RestartAnchorUnavailable";
            Error(data.Session.Resume(), "RestartAnchorUnavailable");
            var cached = data.Session.Absence;
            Assert.That(cached.Identity, Is.SameAs(open.Identity));
            Assert.That(cached.End.UtcTicks, Is.EqualTo(data.Source.Utc));
            Assert.That(cached.IsClosed, Is.False);
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Suspended"));
            int utcReads = data.Source.UtcReads;
            data.Source.Utc += 10 * TimeSpan.TicksPerSecond;
            data.Source.MonotonicError = null;
            Success(data.Session.Resume());

            Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
            Assert.That(data.Session.Absence.End, Is.SameAs(cached.End));
            Assert.That(data.Session.Absence.Timing.RawDuration, Is.EqualTo(ExactValue.Create(2, 1)));
        }

        [Test]
        public void ExplicitClockRecoveryRetainsAnUnmeasuredBoundaryAndEarlierPending()
        {
            var data = new LifecycleTestData();
            Success(data.Session.Observe());
            data.Source.Counter = 1000;
            Success(data.Session.Observe());
            data.Source.UtcError = "SuspendUtcUnavailable";
            Error(data.Session.Suspend(), "SuspendUtcUnavailable");
            var start = data.Session.Absence;
            Error(data.Session.Resume(), "TimeSourceFaulted");
            data.Source.UtcError = null;
            data.Source.Counter = 1000000;
            Success(data.Session.RecoverClock());

            var closed = data.Session.Absence;
            Assert.That(closed.Identity, Is.SameAs(start.Identity));
            Assert.That(closed.Timing.Status, Is.EqualTo(OfflineUtcStatus.Unmeasured));
            Assert.That(closed.Timing.Diagnostic.Code, Is.EqualTo("SuspendUtcUnavailable"));
            Assert.That(closed.Timing.RawDuration, Is.Null);
            Assert.That(data.Session.PendingAbsences.Single(), Is.SameAs(closed));
            Success(data.Session.Advance());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ConfirmedPauseIsExcludedEvenWhenOfflineProductionIsRequested()
        {
            var clock = new LifecycleTestData.Clock();
            var session = OfflineSession(clock);
            Success(session.SetGameplayPaused(true));
            Success(session.Suspend());
            clock.Utc += TimeSpan.TicksPerSecond;
            clock.Counter = 70000;
            Success(session.Resume());

            Assert.That(session.Absence.WasPaused, Is.True);
            Assert.That(session.Absence.IsExcluded, Is.True);
            Assert.That(session.Lifecycle.State, Is.EqualTo("Paused"));
            Assert.That(session.Lifecycle.ExcludedWallDuration, Is.EqualTo(ExactValue.One));
            Assert.That(session.PendingAbsences, Is.Empty);
            Assert.That(session.Current.Simulation, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void DistinctUnallocatedIntervalsRemainInOrderAcrossRepeatedSuspendAndClose()
        {
            var clock = new LifecycleTestData.Clock();
            var session = OfflineSession(clock);
            Success(session.Suspend());
            clock.Utc += TimeSpan.TicksPerSecond;
            Success(session.Resume());
            var first = session.Absence;
            Success(session.Suspend());
            clock.Utc += 2 * TimeSpan.TicksPerSecond;
            Success(session.Resume());
            var second = session.Absence;
            Success(session.Suspend());
            var stillOpen = session.Absence;
            Success(session.Close());

            CollectionAssert.AreEqual(new[] { first, second }, session.PendingAbsences);
            Assert.That(first.Identity, Is.Not.SameAs(second.Identity));
            Assert.That(first.Timing.RawDuration, Is.EqualTo(ExactValue.One));
            Assert.That(second.Timing.RawDuration, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(session.Absence, Is.SameAs(stillOpen));
            Assert.That(session.Absence.End, Is.Null);
            Assert.That(session.Current.Simulation, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void RestartPinsEntryBeforeReadsAndReanchorsOnlyAtRestorePublication()
        {
            var test = new Scenario();
            var bytes = test.Put(StorageFileId.Current);
            test.Game.Clock.UtcTicks = 3 * TimeSpan.TicksPerSecond;
            var preparation = test.Begin();
            test.Game.Clock.UtcTicks = 30 * TimeSpan.TicksPerSecond;
            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            test.Game.Clock.Counter = 300;
            test.Game.Clock.UtcTicks = 300 * TimeSpan.TicksPerSecond;
            var applied = Valid(test.Restore.Apply(preparation));
            var absence = applied.Absence;

            Assert.That(absence, Is.SameAs(test.Game.Session.Absence));
            Assert.That(absence.RestoreBasis, Is.SameAs(basis));
            Assert.That(absence.End, Is.SameAs(preparation.EntryUtc));
            Assert.That(absence.Timing.RawDuration, Is.EqualTo(ExactValue.Create(3, 1)));
            Assert.That(test.Game.Session.Current.Simulation, Is.EqualTo(basis.Candidate.Payload.Time.Simulation));
            test.Game.Clock.Counter += 3;
            Success(test.Game.Session.Observe());
            var capture = Valid(test.Game.Session.CaptureProgress(test.Game.Binding.Owner, test.Game.Binding.Source));
            Assert.That(capture.Time.Pending.Count, Is.EqualTo(2));
            Assert.That(capture.Time.Pending[1].Duration, Is.EqualTo(ExactValue.One));
            CollectionAssert.AreEqual(bytes, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase("suspended", "OfflineRestartStartUnverified")]
        [TestCase("backup", "OfflineBackupLineageUnresolved")]
        [TestCase("entry", "RestartUtcUnavailable")]
        public void UnverifiedRestartEvidenceHoldsTimeAndStillRestoresKnownProgress(string kind, string code)
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            var envelope = Running(source);
            if (kind == "suspended")
            {
                envelope = WithSuspend(envelope, 10 * TimeSpan.TicksPerSecond);
            }

            var file = kind == "backup" ? StorageFileId.PreviousNormal : StorageFileId.Current;
            test.Put(file, envelope);
            if (kind == "entry") { test.Game.Clock.UtcFailure = new FeatureDiagnostic(code, "clock"); }
            var preparation = test.Begin();
            test.Game.Clock.UtcFailure = null;
            test.Game.Clock.UtcTicks = 100 * TimeSpan.TicksPerSecond;
            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            if (kind == "backup") { Valid(test.Restore.SelectBackup(preparation, basis.ReadVersion)); }
            var applied = Valid(test.Restore.Apply(preparation));

            Assert.That(applied.Absence.Timing.Status, Is.EqualTo(OfflineUtcStatus.Unmeasured));
            Assert.That(applied.Absence.Timing.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(applied.Absence.Timing.RawDuration, Is.Null);
            Assert.That(applied.Snapshot.Gameplay.State.Balance, Is.EqualTo(envelope.Payload.State.Balance));
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [Test]
        public void MatchingOpenSuspensionUsesItsSavedWallStartOnRestart()
        {
            var test = new Scenario();
            var source = test.Game.Binding.Source;
            long wall = 2 * TimeSpan.TicksPerSecond;
            var suspended = WithSuspend(Running(source), wall);
            var payload = suspended.Payload;
            var start = new ProgressSaveLedger.Boundary(new string('a', 32), payload.Ledger.GenerationId, payload.Observation.Revision,
                ProgressSaveLedger.BoundaryRole.Suspend, ProgressSaveObservation.Measurement.Measured, wall, null, false);
            var original = new OfflineIntervalEligibilityTests.Scenario(source);
            var open = new ProgressSaveLedger.Interval(1, start, null, null, null, original.Recorded(source),
                Array.Empty<ProgressSaveLedger.DispositionSpan>(), ExactValue.Zero);
            var envelope = OfflineIntervalEligibilityTests.Scenario.ReplaceInterval(suspended, open);
            test.Put(StorageFileId.Current, envelope);
            test.Game.Clock.UtcTicks = 5 * TimeSpan.TicksPerSecond;
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(source, envelope))));
            var applied = Valid(test.Restore.Apply(preparation));

            Assert.That(applied.Absence.Start.UtcTicks, Is.EqualTo(wall));
            Assert.That(applied.Absence.Timing.RawDuration, Is.EqualTo(ExactValue.Create(3, 1)));
        }

        [Test]
        public void ExplicitNewGameDoesNotCreateAnAbsenceFromItsEntryUtc()
        {
            var test = new Scenario();
            test.Game.Clock.UtcTicks = 20 * TimeSpan.TicksPerSecond;
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation));
            var applied = Valid(test.Restore.StartNewGame(preparation, test.Game.Binding.Owner));

            Assert.That(applied.Absence, Is.Null);
            Assert.That(test.Game.Session.Absence, Is.Null);
            Assert.That(test.Game.Session.PendingAbsences, Is.Empty);
        }

        private static GameSession OfflineSession(LifecycleTestData.Clock clock)
        {
            var data = new PrototypeSupplyTestData();
            var source = OfflineIntervalEligibilityTests.Source();
            return Valid(GameSession.Create(source.Definition, data.Configuration.Catalog, data.Configuration.Graph,
                new ConfigurationJsonCodec(), clock));
        }

        private static ProgressSaveEnvelope WithSuspend(ProgressSaveEnvelope envelope, long wall)
        {
            var payload = envelope.Payload;
            return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts, payload.Time,
                payload.Observation, new ProgressSaveLifecycle(false, true, false, false, wall, "Suspended", null),
                payload.Capture, payload.Ledger));
        }
    }
}
