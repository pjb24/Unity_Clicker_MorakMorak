using System;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        public event Action<SessionInputToken> InputCancelled;
        public SessionInputToken CurrentInputToken { get { return new SessionInputToken(_holder.Root.Gameplay.State.Stamp.Owner, _holder.InputGeneration); } }
        public SessionLifecycleSnapshot Lifecycle
        {
            get
            {
                Holder value = _holder;
                string state = value.Closed ? "Closed" : value.Suspended ? value.Paused ? "SuspendedPaused" : "Suspended" : value.Paused ? "Paused" : "Running";
                return new SessionLifecycleSnapshot(state, value.Faulted, value.InputGeneration, value.BoundaryDiagnostic, value.ExcludedWallDuration);
            }
        }

        public GameSessionResult Tap(GameplayStamp expected, long sequence, SessionInputToken token, NumericBudget budget = null)
        {
            return Input(expected, sequence, null, null, false, budget, token, true);
        }

        public GameSessionResult Purchase(GameplayStamp expected, long sequence, string id, ExactValue quantity, SessionInputToken token, NumericBudget budget = null)
        {
            return Input(expected, sequence, id, quantity, true, budget, token, true);
        }

        public GameSessionResult Tick(int maximumSegments = 1, NumericBudget budget = null)
        {
            return Run(request =>
            {
                if (maximumSegments <= 0 || maximumSegments > TimePolicy.MaximumSegments) { return Diagnostic("TimeBatchLimitExceeded", "command.segmentCount"); }
                if (_holder.Suspended) { return null; }
                FeatureDiagnostic error = ObserveCore(request.Budget);
                if (error != null || _holder.Pending.Pending.Count == 0) { return error; }
                return Settle(request, Math.Min(maximumSegments, _holder.Pending.Pending.Count), null);
            }, budget);
        }

        public GameSessionResult FocusChanged(bool focused)
        {
            return Run(request =>
            {
                if (focused) { return null; }
                FeatureDiagnostic error = CheckGeneration();
                if (error != null) { return error; }
                _holder = _holder.With(inputGeneration: _holder.InputGeneration + 1);
                NotifyInputCancellation(request);
                return null;
            }, null);
        }

        public GameSessionResult Suspend()
        {
            return Run(request =>
            {
                if (_holder.Suspended) { return null; }
                FeatureDiagnostic generation = CheckGeneration();
                if (generation != null) { return generation; }
                FeatureDiagnostic observed = ObserveCore(request.Budget);
                var utc = ReadUtc();
                var transition = _configuration.Transition(ConfigurationLifetime.Suspended);
                if (!transition.IsValid) { return transition.Error; }
                _holder = _holder.With(suspended: true, faulted: _holder.Faulted || observed != null || !utc.IsValid,
                    inputGeneration: _holder.InputGeneration + 1, wallStart: utc.IsValid ? utc.Value : null,
                    boundaryDiagnostic: observed == null && utc.IsValid ? "Suspended" : "SuspendBoundaryFault", clearExcluded: true);
                NotifyInputCancellation(request);
                return observed ?? (utc.IsValid ? null : utc.Error);
            }, null);
        }

        public GameSessionResult Resume()
        {
            return Run(request =>
            {
                if (!_holder.Suspended) { return null; }
                if (_holder.Faulted) { return Diagnostic("TimeSourceFaulted", "time.resume"); }
                FeatureDiagnostic generation = CheckGeneration();
                if (generation != null) { return generation; }
                Holder source = _holder;
                var utc = ReadUtc();
                if (!utc.IsValid) { return utc.Error; }
                var sample = ReadFreshAnchor();
                if (!sample.IsValid) { return sample.Error; }
                if (source.WallStart == null) { return Diagnostic("TimeSourceFaulted", "time.wallStart"); }
                var gap = new TimePolicy(new NumericPolicy(request.Budget)).UtcGap(source.WallStart.Ticks, utc.Value.Ticks);
                var transition = _configuration.Transition(ConfigurationLifetime.Running);
                if (!transition.IsValid) { return transition.Error; }
                string diagnostic = gap.Diagnostic == "ClockRollback" ? "ClockRollback" : source.Paused ? "GameplayPauseExcluded" : "OfflineProductionDisabled";
                _holder = source.With(suspended: false, anchor: sample.Value, observationRevision: source.ObservationRevision + 1,
                    inputGeneration: source.InputGeneration + 1, clearWall: true, boundaryDiagnostic: diagnostic, excludedWallDuration: gap.Duration);
                NotifyInputCancellation(request);
                return gap.Diagnostic == "ClockRollback" ? Diagnostic("ClockRollback", "time.wall") : null;
            }, null);
        }

        // Explicitly recovers the clock; known pending is retained and unmeasurable time is diagnosed, never paid.
        public GameSessionResult RecoverClock()
        {
            return Run(request =>
            {
                if (!_holder.Faulted) { return Diagnostic("ClockRecoveryNotRequired", "time.recovery"); }
                FeatureDiagnostic generation = CheckGeneration();
                if (generation != null) { return generation; }
                Holder source = _holder;
                var sample = ReadFreshAnchor();
                if (!sample.IsValid) { return sample.Error; }
                ExactValue excluded = null;
                string diagnostic = "ClockRecoveryExcludedUnmeasuredInterval";
                if (source.Suspended)
                {
                    var utc = ReadUtc();
                    if (!utc.IsValid) { return utc.Error; }
                    if (source.WallStart != null)
                    {
                        var gap = new TimePolicy(new NumericPolicy(request.Budget)).UtcGap(source.WallStart.Ticks, utc.Value.Ticks);
                        excluded = gap.Duration;
                        diagnostic = gap.Diagnostic == "ClockRollback" ? "ClockRollback" : "ClockRecoveryExcludedUnmeasuredBoundaryAndWall";
                    }
                    var transition = _configuration.Transition(ConfigurationLifetime.Running);
                    if (!transition.IsValid) { return transition.Error; }
                }
                _holder = source.With(suspended: false, faulted: false, anchor: sample.Value, observationRevision: source.ObservationRevision + 1,
                    inputGeneration: source.InputGeneration + 1, clearWall: true, boundaryDiagnostic: diagnostic,
                    excludedWallDuration: excluded, clearExcluded: excluded == null);
                NotifyInputCancellation(request);
                return diagnostic == "ClockRollback" ? Diagnostic("ClockRollback", "time.wall") : null;
            }, null);
        }

        public void Dispose()
        {
            if (_holder.Closed) { return; }
            GameSessionResult result = Close();
            if (!result.IsSuccessful) { throw new InvalidOperationException(result.Error.Code); }
        }

        private FeatureDiagnostic ChangePause(bool paused, Request request)
        {
            if (_holder.Paused == paused) { return null; }
            if (_holder.Suspended) { return Diagnostic("SessionSuspended", "session.lifetime"); }
            FeatureDiagnostic generation = CheckGeneration();
            if (generation != null) { return generation; }
            FeatureDiagnostic observed = ObserveCore(request.Budget);
            _holder = _holder.With(paused: paused, faulted: _holder.Faulted || observed != null, inputGeneration: _holder.InputGeneration + 1);
            NotifyInputCancellation(request);
            return observed;
        }

        private FeatureDiagnostic CheckGeneration()
        {
            return _holder.InputGeneration == long.MaxValue ? Diagnostic("InputGenerationExhausted", "session.inputGeneration") : null;
        }

        private FeatureValidationResult<MonotonicClockSample> ReadFreshAnchor()
        {
            if (_holder.ObservationRevision == long.MaxValue) { return Failure<MonotonicClockSample>(Diagnostic("ObservationRevisionExhausted", "time.observation")); }
            try
            {
                var sample = _clock.ReadMonotonic();
                if (sample == null) { return Failure<MonotonicClockSample>(Diagnostic("TimeSourceUnavailable", "time.source")); }
                if (!sample.IsValid) { return sample; }
                if (sample.Value == null || string.IsNullOrWhiteSpace(sample.Value.Epoch)) { return Failure<MonotonicClockSample>(Diagnostic("ClockDomainMismatch", "time.sample")); }
                if (sample.Value.Frequency <= 0) { return Failure<MonotonicClockSample>(Diagnostic("InvalidFrequency", "time.sample")); }
                return sample;
            }
            catch (Exception error) { return Failure<MonotonicClockSample>(Diagnostic("TimeSourceUnavailable", "time.source", error.GetType().Name)); }
        }

        private FeatureValidationResult<UtcBoundarySample> ReadUtc()
        {
            IClockSource clock = _clock as IClockSource;
            if (clock == null) { return Failure<UtcBoundarySample>(Diagnostic("MissingUtcClockSource", "time.utc")); }
            try
            {
                var sample = clock.ReadUtcBoundary();
                if (sample == null) { return Failure<UtcBoundarySample>(Diagnostic("TimeSourceUnavailable", "time.utc")); }
                if (!sample.IsValid) { return sample; }
                if (sample.Value.Ticks < 0 || sample.Value.Ticks > 3155378975999999999L) { return Failure<UtcBoundarySample>(Diagnostic("TimestampOutOfRange", "time.utc")); }
                return sample;
            }
            catch (Exception error) { return Failure<UtcBoundarySample>(Diagnostic("TimeSourceUnavailable", "time.utc", error.GetType().Name)); }
        }

        private void NotifyInputCancellation(Request request)
        {
            Action<SessionInputToken> observers = InputCancelled;
            if (observers == null) { return; }
            SessionInputToken token = CurrentInputToken;
            foreach (Action<SessionInputToken> observer in observers.GetInvocationList())
            {
                try { observer(token); }
                catch (Exception error) { request.Notifications.Add(Diagnostic("SessionNotificationFailed", "session.inputCancellation", error.GetType().Name)); }
            }
        }
    }
}
