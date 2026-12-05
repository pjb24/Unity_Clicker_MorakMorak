using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeEffectCoordinatorTests
    {
        private sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            internal string Mode = "ok";
            internal Action OnRead;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                if (OnRead != null) { OnRead(); }
                if (Mode == "throw") { throw new InvalidOperationException("clock"); }
                if (Mode == "null") { return null; }
                if (Mode == "fail") { return FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic("TimeSourceUnavailable", "test")); }
                return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("effect-test", Counter, 1000));
            }
        }
        private sealed class OutputLease : IThemeEffectLease
        {
            internal bool Active = true, ThrowState, ThrowGeneration, ThrowCancel, ThrowDispose;
            internal int CancelCalls, DisposeCalls;
            internal long Gen;
            internal Action OnCancel;
            public bool IsActive { get { if (ThrowState) { throw new InvalidOperationException("state"); } return Active; } }
            public long Generation { get { if (ThrowGeneration) { throw new InvalidOperationException("generation"); } return Gen; } }
            public void Cancel() { CancelCalls++; Active = false; if (OnCancel != null) { OnCancel(); } if (ThrowCancel) { throw new InvalidOperationException("cancel"); } }
            public void Dispose() { DisposeCalls++; Active = false; if (ThrowDispose) { throw new InvalidOperationException("dispose"); } }
        }
        private sealed class Output : IThemeEffectOutput
        {
            internal readonly List<OutputLease> Created = new List<OutputLease>();
            internal string Mode = "ok";
            internal int Calls;
            internal IThemeEffectLease Reuse;
            internal Action OnPlay;
            public FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request)
            {
                Calls++; if (OnPlay != null) { OnPlay(); }
                if (Mode == "throw") { throw new InvalidOperationException("output"); }
                if (Mode == "null") { return null; }
                if (Mode == "fail") { return FeatureValidationResult<IThemeEffectLease>.Failure(new FeatureDiagnostic("TestOutputFailure", "test")); }
                if (Reuse != null) { return FeatureValidationResult<IThemeEffectLease>.Success(Reuse); }
                var lease = new OutputLease { Gen = Mode == "stale" ? request.Generation + 1 : request.Generation,
                    Active = Mode != "inactive", ThrowState = Mode == "state", ThrowGeneration = Mode == "generation" };
                Created.Add(lease); return FeatureValidationResult<IThemeEffectLease>.Success(lease);
            }
        }
        private GameplayModelTestData _data;
        private Clock _clock;
        private Output _output;
        private ThemeEffectCoordinator _coordinator;
        [SetUp] public void SetUp() { _data = new GameplayModelTestData(); _clock = new Clock(); _output = new Output(); _coordinator = Model(); }
        [TearDown] public void TearDown() { _coordinator.Dispose(); }
        private ThemeEffectCoordinator Model(int capacity = 2, bool configured = true, long generation = 7)
        {
            var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>();
            if (configured)
            {
                settings.Add("tap-success-effect", new ThemeAssetCatalogSnapshot.Effect("shared", 1000, capacity, "panel-local"));
                settings.Add("purchase-success-effect", new ThemeAssetCatalogSnapshot.Effect("shared", 1000, capacity, "panel-local"));
            }
            return new ThemeEffectCoordinator(_data.Stamp, generation, settings, _clock, _output);
        }
        private ThemeEffectRequest Request(long revision, string action = "tap", long generation = 7, GameplayStamp stamp = null)
        { return new ThemeEffectRequest(stamp ?? _data.At(revision), generation, revision, action, action == "purchase" ? "automation-0001" : null, ExactValue.One, ExactValue.Zero, ExactValue.Zero); }
        private IThemeEffectLease Play(long revision, string action = "tap")
        { var result = _coordinator.TryPlay(Request(revision, action)); Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value; }
        private void Clean(OutputLease lease)
        { Assert.That(lease.CancelCalls, Is.EqualTo(1)); Assert.That(lease.DisposeCalls, Is.EqualTo(1)); }

        [Test]
        public void DeadlinePolling_StopsPhysicalOutputExactlyOnceWithoutAnotherInput()
        {
            var lease = Play(1); _clock.Counter = 999; _coordinator.Advance(); Assert.That(lease.IsActive, Is.True);
            _clock.Counter = 1000; Assert.That(_coordinator.Advance().IsValid, Is.True);
            Assert.That(lease.IsActive, Is.False); Assert.That(_coordinator.ActiveCount, Is.Zero); Clean(_output.Created[0]);
            lease.Cancel(); lease.Dispose(); _coordinator.CancelAll(); _coordinator.Dispose(); Clean(_output.Created[0]);
        }
        [Test]
        public void AdmissionExpiresOldOutputBeforePlayingTheNextAndSharesAliasCapacity()
        {
            _coordinator.Dispose(); _coordinator = Model(1); var first = Play(1);
            ThemeTestData.Error(_coordinator.TryPlay(Request(2, "purchase")), "PresentationEffectCapacityExceeded"); Assert.That(_output.Calls, Is.EqualTo(1));
            _clock.Counter = 1000; var next = Play(3, "purchase"); Assert.That(first.IsActive, Is.False); Assert.That(next.IsActive, Is.True);
            Clean(_output.Created[0]); Assert.That(_coordinator.ActiveCount, Is.EqualTo(1));
        }
        [TestCase("throw", "ThemeEffectOutputFailed")]
        [TestCase("null", "MissingThemeEffectOutputResult")]
        [TestCase("fail", "TestOutputFailure")]
        [TestCase("inactive", "InvalidThemeEffectOutputLease")]
        [TestCase("stale", "InvalidThemeEffectOutputLease")]
        [TestCase("state", "ThemeEffectOutputFailed")]
        [TestCase("generation", "ThemeEffectOutputFailed")]
        public void OutputFailure_ConsumesInputAndReturnsLogicalCapacity(string mode, string code)
        {
            _coordinator.Dispose(); _coordinator = Model(1); _output.Mode = mode;
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), code); Assert.That(_coordinator.ActiveCount, Is.Zero);
            foreach (var lease in _output.Created) { Clean(lease); }
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), "DuplicateThemeEffectRequest"); Assert.That(_output.Calls, Is.EqualTo(1));
            _output.Mode = "ok"; Assert.That(Play(2).IsActive, Is.True);
        }
        [TestCase("throw")]
        [TestCase("null")]
        [TestCase("fail")]
        [TestCase("backwards")]
        public void ClockFailureDuringPolling_CancelsAllPhysicalOutputs(string mode)
        {
            var first = Play(1); var second = Play(2); _clock.Mode = mode;
            if (mode == "backwards") { _clock.Counter = -1; }
            Assert.That(_coordinator.Advance().IsValid, Is.False); Assert.That(first.IsActive || second.IsActive, Is.False);
            Assert.That(_coordinator.ActiveCount, Is.Zero); foreach (var lease in _output.Created) { Clean(lease); }
        }
        [Test]
        public void NaturalCompletion_ReleasesOutputAndAllowsNewAdmission()
        {
            var first = Play(1); _output.Created[0].Active = false; _coordinator.Advance();
            Assert.That(first.IsActive, Is.False); Clean(_output.Created[0]); Assert.That(Play(2).IsActive, Is.True);
        }
        [Test]
        public void InactiveOutputDuringAdmission_FreesPhysicalCapacityBeforePlay()
        {
            _coordinator.Dispose(); _coordinator = Model(1); Play(1); _output.Created[0].Active = false;
            Assert.That(Play(2).IsActive, Is.True); Clean(_output.Created[0]); Assert.That(_coordinator.ActiveCount, Is.EqualTo(1));
        }
        [Test]
        public void CancelAllAndOldLeaseCancel_DoNotAffectReplacementPlayback()
        {
            var old = Play(1); _coordinator.CancelAll(); Clean(_output.Created[0]);
            var next = Play(2); old.Cancel(); old.Dispose(); Assert.That(next.IsActive, Is.True); Assert.That(_output.Created[1].CancelCalls, Is.Zero);
            _coordinator.Dispose(); _coordinator.Dispose(); Clean(_output.Created[1]); Assert.That(next.IsActive, Is.False);
            ThemeTestData.Error(_coordinator.TryPlay(Request(3)), "ThemeEffectCoordinatorClosed");
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ReusedActiveOrRetiredOutput_IsRejectedWithoutDisposingItAgain(bool retired)
        {
            var first = Play(1); var physical = _output.Created[0]; if (retired) { first.Dispose(); }
            _output.Reuse = physical; ThemeTestData.Error(_coordinator.TryPlay(Request(2)), "ThemeEffectOutputLeaseReuseNotAllowed");
            Assert.That(physical.DisposeCalls, Is.EqualTo(retired ? 1 : 0)); Assert.That(first.IsActive, Is.EqualTo(!retired));
        }
        [Test]
        public void CoordinatorWrapperReturnedByOutput_IsNotTakenFromItsExistingOwner()
        {
            var first = Play(1); _output.Reuse = first;
            ThemeTestData.Error(_coordinator.TryPlay(Request(2)), "ThemeEffectOutputLeaseReuseNotAllowed"); Assert.That(first.IsActive, Is.True);
        }
        [TestCase("cancel")]
        [TestCase("dispose")]
        [TestCase("both")]
        public void CleanupException_DoesNotSkipOtherLeaseOrRepeatRelease(string mode)
        {
            Play(1); Play(2); var first = _output.Created[0]; first.ThrowCancel = mode != "dispose"; first.ThrowDispose = mode != "cancel";
            _coordinator.CancelAll(); foreach (var lease in _output.Created) { Clean(lease); }
            Assert.That(_coordinator.CleanupError, Is.Not.Null); Assert.That(_coordinator.ActiveCount, Is.Zero);
            _coordinator.Dispose(); Clean(first);
        }
        [Test]
        public void OutputStateGetterFailure_StopsOnlyThatOutputAndRecordsDiagnostic()
        {
            var first = Play(1); var second = Play(2); _output.Created[0].ThrowState = true;
            _coordinator.Advance(); Assert.That(first.IsActive, Is.False); Assert.That(second.IsActive, Is.True); Clean(_output.Created[0]);
            Assert.That(_coordinator.CleanupError.Code, Is.EqualTo("ThemeEffectOutputStateFailed"));
        }
        [TestCase("cancel")]
        [TestCase("close")]
        public void OutputRequestsLifecycleEndDuringPlay_CleansReturnedCandidate(string mode)
        {
            _output.OnPlay = () => { if (mode == "close") { _coordinator.Dispose(); } else { _coordinator.CancelAll(); } };
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), "ThemeEffectOperationCancelled");
            Clean(_output.Created[0]); Assert.That(_coordinator.ActiveCount, Is.Zero); Assert.That(_coordinator.IsClosed, Is.EqualTo(mode == "close"));
        }
        [TestCase("cancel")]
        [TestCase("close")]
        public void ClockRequestsLifecycleEndBeforeOutput_DoesNotPlay(string mode)
        {
            _clock.OnRead = () => { if (mode == "close") { _coordinator.Dispose(); } else { _coordinator.CancelAll(); } };
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), "ThemeEffectOperationCancelled"); Assert.That(_output.Calls, Is.Zero);
        }
        [Test]
        public void ReentrantPlayAndPoll_AreRejectedAndDoNotConsumeTheNextToken()
        {
            _output.OnPlay = () => {
                ThemeTestData.Error(_coordinator.TryPlay(Request(2)), "ThemeEffectCoordinatorBusy");
                ThemeTestData.Error(_coordinator.Advance(), "ThemeEffectCoordinatorBusy"); };
            Play(1); _output.OnPlay = null; Assert.That(Play(2).IsActive, Is.True);
        }
        [Test]
        public void CleanupCallbackCanCancelAnEarlierLeaseWithoutLeavingPendingCancellation()
        {
            var first = Play(1); var second = Play(2); _output.Created[1].OnCancel = () => first.Cancel();
            second.Cancel(); Assert.That(first.IsActive || second.IsActive, Is.False); Assert.That(_coordinator.ActiveCount, Is.Zero);
            foreach (var lease in _output.Created) { Clean(lease); }
        }
        [Test]
        public void CleanupCallbackCanCloseCoordinatorAndRejectReplay()
        {
            Play(1); Play(2); _output.Created[0].OnCancel = () => _coordinator.Dispose();
            _coordinator.CancelAll(); Assert.That(_coordinator.IsClosed, Is.True); foreach (var lease in _output.Created) { Clean(lease); }
        }
        [Test]
        public void MissingSettingsAndStaleExecution_NeverCallOutput()
        {
            _coordinator.Dispose(); _coordinator = Model(configured: false);
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), "ThemeEffectNotConfigured");
            ThemeTestData.Error(_coordinator.TryPlay(Request(1)), "DuplicateThemeEffectRequest");
            ThemeTestData.Error(_coordinator.TryPlay(Request(2, generation: 6)), "StaleThemeEffectRequest");
            ThemeTestData.Error(_coordinator.TryPlay(Request(2, stamp: new GameplayModelTestData().At(2))), "StaleThemeEffectRequest");
            Assert.That(_output.Calls, Is.Zero);
        }
    }
}
