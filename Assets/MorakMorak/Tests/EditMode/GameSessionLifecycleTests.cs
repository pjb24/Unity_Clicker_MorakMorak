using System;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class GameSessionLifecycleTests
    {
        [Test]
        public void SuspendResume_ExcludesWallAndBackgroundCounterButRetainsRunningPrefix()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 400;
            GameSessionTestData.Success(data.Session.Suspend());
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Suspended"));
            int reads = data.Source.Reads, utcReads = data.Source.UtcReads;
            GameSessionTestData.Success(data.Session.Suspend());
            GameSessionTestData.Success(data.Session.Tick());
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
            Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
            GameSessionTestData.Error(data.Game.Tap(0), "ConfigurationNotRunning");
            data.Source.Counter = 100400; data.Source.Utc += 1000000000;
            GameSessionTestData.Success(data.Session.Resume());
            Assert.That(data.Session.Lifecycle.BoundaryDiagnostic, Is.EqualTo("OfflineProductionDisabled"));
            Assert.That(data.Session.Lifecycle.ExcludedWallDuration.ToString(), Is.EqualTo("100/1"));
            var before = data.Session.Current;
            reads = data.Source.Reads; utcReads = data.Source.UtcReads;
            GameSessionTestData.Success(data.Session.Resume());
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
            Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
            Assert.That(data.Session.Current, Is.SameAs(before));
            data.Source.Counter = 101000;
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void SuspendedPause_RemainsPausedAndDoesNotCreateOfflineProduction()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 400;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(true));
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Suspend());
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("SuspendedPaused"));
            data.Source.Counter = 200000; data.Source.Utc += 10000000;
            GameSessionTestData.Success(data.Session.Resume());
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Paused"));
            Assert.That(data.Session.Lifecycle.BoundaryDiagnostic, Is.EqualTo("GameplayPauseExcluded"));
            data.Source.Counter = 300000;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(false));
            data.Source.Counter = 300600;
            GameSessionTestData.Success(data.Session.Tick(2));
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void FocusLoss_CancelsOldInputWithoutReadingClockOrStoppingProduction()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            var old = data.Session.CurrentInputToken;
            int cancelled = 0;
            data.Session.InputCancelled += token => cancelled++;
            int reads = data.Source.Reads;
            GameSessionTestData.Success(data.Session.FocusChanged(false));
            GameSessionTestData.Success(data.Session.FocusChanged(true));
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Running"));
            GameSessionTestData.Error(data.Session.Tap(data.Session.Current.Gameplay.State.Stamp, 0, old), "StaleSessionInput");
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Tick());
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [TestCase("epoch", "ClockDomainMismatch")]
        [TestCase("counter", "CounterRegression")]
        [TestCase("frequency", "FrequencyChanged")]
        public void FailedPauseBoundary_StillPausesAndRequiresExplicitRecovery(string kind, string code)
        {
            var data = new LifecycleTestData();
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            if (kind == "epoch") { data.Source.Epoch = "B"; }
            if (kind == "counter") { data.Source.Counter = 500; }
            if (kind == "frequency") { data.Source.Frequency = 2000; }
            GameSessionTestData.Error(data.Session.SetGameplayPaused(true), code);
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Paused"));
            Assert.That(data.Session.Lifecycle.TimeFaulted, Is.True);
            GameSessionTestData.Error(data.Session.Observe(), "TimeSourceFaulted");
            data.Source.Epoch = "recovered"; data.Source.Counter = 7000; data.Source.Frequency = 1000;
            GameSessionTestData.Success(data.Session.RecoverClock());
            Assert.That(data.Session.Lifecycle.BoundaryDiagnostic, Is.EqualTo("ClockRecoveryExcludedUnmeasuredInterval"));
            Assert.That(data.Session.Lifecycle.ExcludedWallDuration, Is.Null);
            GameSessionTestData.Success(data.Session.SetGameplayPaused(false));
            data.Source.Counter = 8000;
            GameSessionTestData.Success(data.Session.Tick());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [TestCase("monotonic")]
        [TestCase("utc")]
        public void FailedSuspendBoundary_PreservesKnownPendingAndCannotResumeAsNormal(string source)
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            if (source == "monotonic") { data.Source.MonotonicError = "BoundaryFailure"; }
            else { data.Source.UtcError = "BoundaryFailure"; }
            GameSessionTestData.Error(data.Session.Suspend(), "BoundaryFailure");
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Suspended"));
            GameSessionTestData.Error(data.Session.Resume(), "TimeSourceFaulted");
            data.Source.MonotonicError = null; data.Source.UtcError = null; data.Source.Counter = 100000; data.Source.Utc += 10000000;
            GameSessionTestData.Success(data.Session.RecoverClock());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [TestCase("utc")]
        [TestCase("monotonic")]
        [TestCase("range")]
        public void FailedResume_DoesNotCloseWallOrReanchorBeforeSuccessfulRetry(string kind)
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Suspend());
            if (kind == "utc") { data.Source.UtcError = "ResumeFailure"; }
            if (kind == "monotonic") { data.Source.MonotonicError = "ResumeFailure"; }
            if (kind == "range") { data.Source.Utc = -1; }
            GameSessionTestData.Error(data.Session.Resume(), kind == "range" ? "TimestampOutOfRange" : "ResumeFailure");
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Suspended"));
            data.Source.UtcError = null; data.Source.MonotonicError = null; data.Source.Utc = 1100000000;
            data.Source.Epoch = "foreground-B"; data.Source.Counter = 5000;
            GameSessionTestData.Success(data.Session.Resume());
            Assert.That(data.Session.Lifecycle.ExcludedWallDuration.ToString(), Is.EqualTo(kind == "monotonic" ? "0/1" : "10/1"));
            data.Source.Counter = 6000;
            GameSessionTestData.Success(data.Session.Tick());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void UtcRollback_IsExplicitAndClosedOnceWithoutPayment()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            GameSessionTestData.Success(data.Session.Suspend());
            data.Source.Utc -= 1; data.Source.Counter = 999999;
            GameSessionTestData.Error(data.Session.Resume(), "ClockRollback");
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Running"));
            Assert.That(data.Session.Lifecycle.BoundaryDiagnostic, Is.EqualTo("ClockRollback"));
            int reads = data.Source.UtcReads;
            GameSessionTestData.Success(data.Session.Resume());
            Assert.That(data.Source.UtcReads, Is.EqualTo(reads));
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.Zero));
            data.Source.Counter += 1000;
            GameSessionTestData.Success(data.Session.Tick());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void FailedSettlementBeforeSuspend_PaysOnlyKnownRunningAfterResume()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.Observe());
            data.Source.Counter = 1000;
            GameSessionTestData.Success(data.Session.Observe());
            var budget = new NumericBudget();
            for (int index = 0; index < 1024; index++) { budget.Consume(); }
            GameSessionTestData.Error(data.Session.Advance(budget: budget), "OperationBudgetExceeded");
            GameSessionTestData.Success(data.Session.Suspend());
            data.Source.Counter = 1000000; data.Source.Utc += 20000000;
            GameSessionTestData.Success(data.Session.Resume());
            GameSessionTestData.Success(data.Session.Advance());
            Assert.That(data.Session.Current.Simulation, Is.EqualTo(ExactValue.One));
            Assert.That(data.Session.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void CancellationCallbackFailure_IsSeparateAndReentryCannotChangeLifetime()
        {
            var data = new LifecycleTestData();
            GameSessionResult nested = null;
            int later = 0;
            data.Session.InputCancelled += token => { nested = data.Session.Suspend(); throw new InvalidOperationException(); };
            data.Session.InputCancelled += token => later++;
            var result = data.Session.FocusChanged(false);
            GameSessionTestData.Success(result);
            GameSessionTestData.Error(nested, "SessionRequestInProgress");
            Assert.That(result.NotificationErrors.Count, Is.EqualTo(1));
            Assert.That(later, Is.EqualTo(1));
            Assert.That(data.Session.Lifecycle.State, Is.EqualTo("Running"));
        }

        [Test]
        public void DuplicatePauseResumeAndDispose_DoNotReadAgainOrInvokeLateCallbacks()
        {
            var data = new LifecycleTestData();
            GameSessionTestData.Success(data.Session.SetGameplayPaused(true));
            int reads = data.Source.Reads;
            long generation = data.Session.CurrentInputToken.Generation;
            GameSessionTestData.Success(data.Session.SetGameplayPaused(true));
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
            Assert.That(data.Session.CurrentInputToken.Generation, Is.EqualTo(generation));
            int cancelled = 0;
            data.Session.InputCancelled += token => cancelled++;
            data.Session.Dispose(); data.Session.Dispose();
            Assert.That(cancelled, Is.EqualTo(1));
            GameSessionTestData.Error(data.Session.Tick(), "SessionClosed");
            GameSessionTestData.Error(data.Session.Resume(), "SessionClosed");
            Assert.That(data.Source.Reads, Is.EqualTo(reads));
        }
    }
}
