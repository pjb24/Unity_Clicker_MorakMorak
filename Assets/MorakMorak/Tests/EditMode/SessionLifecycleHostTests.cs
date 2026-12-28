using System;
using System.Reflection;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionLifecycleHostTests
    {
        internal sealed class HostFrame : IDisposable
        {
            private readonly GameObject _object = new GameObject("test-session-lifecycle-host");
            internal readonly SessionLifecycleHost Host;
            internal HostFrame() { Host = _object.AddComponent<SessionLifecycleHost>(); }
            internal void Tick() { Invoke("Update"); }
            internal void Pause(bool paused) { Invoke("OnApplicationPause", paused); }
            internal void Focus(bool focused) { Invoke("OnApplicationFocus", focused); }
            internal void Disable() { Invoke("OnDisable"); }
            internal void Quit() { Invoke("OnApplicationQuit"); }
            private void Invoke(string name, params object[] args)
            {
                var method = typeof(SessionLifecycleHost).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null, name);
                method.Invoke(Host, args);
            }
            public void Dispose() { UnityEngine.Object.DestroyImmediate(_object); }
        }

        [Test]
        public void DuplicateAttachKeepsTheOriginalResultAndExplicitReplacementClosesOnlyTheOldBinding()
        {
            var first = new LifecycleTestData();
            var second = new LifecycleTestData();
            using (var previous = new SessionLifecycleBinding(first.Session))
            using (var replacement = new SessionLifecycleBinding(second.Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(previous));
                frame.Tick();
                var result = frame.Host.LastResult;
                Assert.That(GameplayModelTestData.Valid(frame.Host.Attach(previous)), Is.SameAs(previous));
                Assert.That(frame.Host.LastResult, Is.SameAs(result));
                ConfigurationTestData.Error(frame.Host.Attach(replacement), "SessionHostAlreadyBound");
                Assert.That(previous.IsActive, Is.True);
                Assert.That(GameplayModelTestData.Valid(frame.Host.Attach(replacement, replaceExisting: true)), Is.SameAs(replacement));
                Assert.That(previous.Lifecycle.State, Is.EqualTo("Closed"));
                Assert.That(frame.Host.LastResult, Is.Null);
                int reads = first.Source.Reads;
                frame.Tick();
                Assert.That(first.Source.Reads, Is.EqualTo(reads));
                Assert.That(second.Source.Reads, Is.EqualTo(1));
            }
        }

        [Test]
        public void DisableDuringReplacementPreventsTheCandidateFromBeingAttached()
        {
            using (var previous = new SessionLifecycleBinding(new LifecycleTestData().Session))
            using (var replacement = new SessionLifecycleBinding(new LifecycleTestData().Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(previous));
                using (previous.Subscribe(null, _ => frame.Disable()))
                {
                    ConfigurationTestData.Error(frame.Host.Attach(replacement, replaceExisting: true), "SessionHostNotReady");
                }
                Assert.That(previous.IsActive, Is.False);
                Assert.That(replacement.IsActive, Is.True);
                frame.Tick();
                Assert.That(frame.Host.LastResult, Is.Null);
                GameplayModelTestData.Valid(frame.Host.Attach(replacement));
            }
        }

        [Test]
        public void DisableDuringFocusCallbackDiscardsTheRetiredResult()
        {
            using (var binding = new SessionLifecycleBinding(new LifecycleTestData().Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(binding));
                frame.Tick();
                Assert.That(frame.Host.LastResult, Is.Not.Null);
                using (binding.Subscribe(null, _ => frame.Disable()))
                {
                    frame.Focus(false);
                }
                frame.Disable();
                frame.Tick();
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Closed"));
                Assert.That(frame.Host.LastResult, Is.Null);
            }
        }

        [Test]
        public void RealHostQuitReleasesTheProductSessionWhileItsSealedSaveKeepsItsOwner()
        {
            using (var frame = new HostFrame())
            using (var test = new PrototypeProductLifecycleSaveTests.Fixture(frame.Host))
            using (var replacement = new SessionLifecycleBinding(new LifecycleTestData().Session))
            {
                var binding = test.Start();
                frame.Tick();
                Assert.That(test.Workers.Count, Is.EqualTo(1));
                frame.Pause(true);
                frame.Pause(true);
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Suspended"));
                frame.Quit();
                frame.Disable();
                frame.Quit();
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Closed"));
                ConfigurationTestData.Error(frame.Host.Attach(replacement), "SessionHostNotReady");
                test.CompleteOne();
                Assert.That(test.Publishes, Is.EqualTo(1));
                Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
                Assert.That(frame.Host.LastResult, Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FocusPauseOrdering_ExcludesBackgroundRetainsRunningPrefixAndRejectsOldInput(bool focusFirst)
        {
            var data = new LifecycleTestData();
            using (var binding = new SessionLifecycleBinding(data.Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(binding));
                frame.Tick(); GameSessionTestData.Success(frame.Host.LastResult);
                var old = GameplayModelTestData.Valid(binding.CaptureInput());
                long generation = binding.Lifecycle.InputGeneration;
                data.Source.Counter = 400;
                if (focusFirst) { frame.Focus(false); }
                frame.Pause(true);
                if (!focusFirst) { frame.Focus(false); }
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Suspended"));
                var suspended = binding.Current;
                int reads = data.Source.Reads, utcReads = data.Source.UtcReads;
                data.Source.Counter = 100400; data.Source.Utc += 1000000000;
                frame.Pause(true); frame.Tick(); frame.Tick();
                Assert.That(data.Source.Reads, Is.EqualTo(reads));
                Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
                Assert.That(binding.Current, Is.SameAs(suspended));
                if (focusFirst) { frame.Focus(true); }
                frame.Pause(false);
                if (!focusFirst) { frame.Focus(true); }
                GameSessionTestData.Success(frame.Host.LastResult);
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Running"));
                Assert.That(binding.Lifecycle.InputGeneration, Is.EqualTo(generation + 3));
                Assert.That(binding.Lifecycle.ExcludedWallDuration.ToString(), Is.EqualTo("100/1"));
                Assert.That(binding.Lifecycle.BoundaryDiagnostic, Is.EqualTo("OfflineProductionDisabled"));
                var resumed = binding.Current;
                reads = data.Source.Reads; utcReads = data.Source.UtcReads;
                frame.Pause(false);
                GameSessionTestData.Error(binding.Tap(old, binding.Current.Gameplay.State.Stamp, 0), "StaleSessionInput");
                Assert.That(binding.Current, Is.SameAs(resumed));
                Assert.That(data.Source.Reads, Is.EqualTo(reads));
                Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
                data.Source.Counter = 101000;
                // One Host update has a bounded settlement budget. Repeated zero-delta frames drain known work.
                frame.Tick(); frame.Tick();
                Assert.That(binding.Current.Simulation, Is.EqualTo(ExactValue.One));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                GameSessionTestData.Success(binding.Tap(GameplayModelTestData.Valid(binding.CaptureInput()), binding.Current.Gameplay.State.Stamp, 0));
                Assert.That(binding.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
                Assert.That(binding.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }

        [Test]
        public void FocusOnly_CancelsOldInputWithoutClockReadsOrSuspendingProduction()
        {
            var data = new LifecycleTestData();
            using (var binding = new SessionLifecycleBinding(data.Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(binding)); frame.Tick();
                var old = GameplayModelTestData.Valid(binding.CaptureInput());
                int reads = data.Source.Reads, utcReads = data.Source.UtcReads;
                long generation = binding.Lifecycle.InputGeneration;
                var before = binding.Current;
                frame.Focus(false); frame.Focus(true);
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Running"));
                Assert.That(binding.Lifecycle.InputGeneration, Is.EqualTo(generation + 1));
                GameSessionTestData.Error(binding.Tap(old, binding.Current.Gameplay.State.Stamp, 0), "StaleSessionInput");
                Assert.That(binding.Current, Is.SameAs(before));
                Assert.That(data.Source.Reads, Is.EqualTo(reads));
                Assert.That(data.Source.UtcReads, Is.EqualTo(utcReads));
                data.Source.Counter = 1000; frame.Tick();
                GameSessionTestData.Success(frame.Host.LastResult);
                Assert.That(binding.Current.Simulation, Is.EqualTo(ExactValue.One));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                GameSessionTestData.Success(binding.Tap(GameplayModelTestData.Valid(binding.CaptureInput()), binding.Current.Gameplay.State.Stamp, 0));
                Assert.That(binding.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
            }
        }

        [TestCase("monotonic")]
        [TestCase("utc")]
        public void FailedSuspendBoundary_ReportsFailureAndRequiresExplicitRecoveryBeforeKnownWorkCanSettle(string source)
        {
            var data = new LifecycleTestData();
            using (var binding = new SessionLifecycleBinding(data.Session))
            using (var frame = new HostFrame())
            {
                GameplayModelTestData.Valid(frame.Host.Attach(binding)); frame.Tick();
                data.Source.Counter = 1000;
                GameSessionTestData.Success(data.Session.Observe()); // Known running work, not yet paid.
                var before = binding.Current;
                if (source == "monotonic") { data.Source.MonotonicError = "BoundaryFailure"; }
                else { data.Source.UtcError = "BoundaryFailure"; }
                frame.Pause(true);
                GameSessionTestData.Error(frame.Host.LastResult, "BoundaryFailure");
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Suspended"));
                Assert.That(binding.Lifecycle.TimeFaulted, Is.True);
                frame.Pause(false);
                GameSessionTestData.Error(frame.Host.LastResult, "TimeSourceFaulted");
                Assert.That(binding.Lifecycle.State, Is.EqualTo("Suspended"));
                Assert.That(binding.Current, Is.SameAs(before));
                data.Source.MonotonicError = null; data.Source.UtcError = null;
                data.Source.Counter = 200000; data.Source.Utc += 1000000000;
                GameSessionTestData.Success(binding.RecoverClock());
                Assert.That(binding.Lifecycle.TimeFaulted, Is.False);
                frame.Tick(); GameSessionTestData.Success(frame.Host.LastResult);
                Assert.That(binding.Current.Simulation, Is.EqualTo(ExactValue.One));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                data.Source.Counter = 201000; frame.Tick();
                Assert.That(binding.Current.Simulation.ToString(), Is.EqualTo("2/1"));
                Assert.That(binding.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
            }
        }

        [Test]
        public void PauseBeforeAttach_RejectsBindingAndStartsWithFreshAnchorAfterUnpause()
        {
            var data = new LifecycleTestData();
            using (var binding = new SessionLifecycleBinding(data.Session))
            using (var frame = new HostFrame())
            {
                frame.Pause(true);
                var rejected = frame.Host.Attach(binding);
                Assert.That(rejected.IsValid, Is.False);
                Assert.That(rejected.Error.Code, Is.EqualTo("SessionHostSuspended"));
                Assert.That(binding.IsActive, Is.True);
                data.Source.Counter = 200000; frame.Tick();
                Assert.That(data.Source.Reads, Is.Zero); Assert.That(data.Source.UtcReads, Is.Zero);
                frame.Pause(false);
                GameplayModelTestData.Valid(frame.Host.Attach(binding)); frame.Tick();
                Assert.That(binding.Current.Simulation, Is.EqualTo(ExactValue.Zero));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                data.Source.Counter = 201000; frame.Tick();
                Assert.That(binding.Current.Simulation, Is.EqualTo(ExactValue.One));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            }
        }

        [Test]
        public void BootstrapDefersStartupWhileHostIsPausedAndInspectsOnceAfterResume()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using (var frame = new HostFrame())
            {
                var bootstrap = frame.Host.gameObject.AddComponent<PrototypeGameBootstrap>();
                typeof(PrototypeGameBootstrap).GetField("_host", flags).SetValue(bootstrap, frame.Host);
                var start = typeof(PrototypeGameBootstrap).GetMethod("Start", flags);
                var tick = typeof(PrototypeGameBootstrap).GetMethod("Update", flags);

                frame.Pause(true);
                start.Invoke(bootstrap, null);
                tick.Invoke(bootstrap, null);
                Assert.That(bootstrap.LastInitializationError, Is.Null);
                Assert.That(bootstrap.Current, Is.Null);

                // A missing input gives the first real inspection an observable result without touching disk.
                frame.Pause(false);
                LogAssert.Expect(LogType.Error, "[PrototypeGameBootstrap] MissingProductAsset Field=bootstrap.identifierProfile");
                tick.Invoke(bootstrap, null);
                Assert.That(bootstrap.LastInitializationError.Code, Is.EqualTo("MissingProductAsset"));
                var error = bootstrap.LastInitializationError;
                tick.Invoke(bootstrap, null);
                Assert.That(bootstrap.LastInitializationError, Is.SameAs(error));
            }
        }
    }
}
