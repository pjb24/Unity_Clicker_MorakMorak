using System;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // One activation owns one binding; an old callback cannot address a replacement binding.
    public sealed class SessionLifecycleBinding : IDisposable
    {
        private readonly GameSession _session;
        private readonly bool _ownsSession;
        private readonly SessionSaveRequests _saveRequests;
        private SessionSavePump _savePump;
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private bool _active = true;
        private bool _busy;
        private bool _closeRequested;
        public bool IsActive { get { return _active; } }
        public SessionReadSnapshot Current { get { return _session.Current; } }
        public SessionLifecycleSnapshot Lifecycle { get { return _session.Lifecycle; } }
        public SessionProgressSave.Outcome LastSaveOutcome => _savePump == null ? null : _savePump.LastOutcome;
        public FeatureDiagnostic LastSaveDiagnostic => _savePump == null ? null : _savePump.LastDiagnostic;
        public FeatureDiagnostic LastOfflineDiagnostic => _savePump == null ? null : _savePump.OfflineDiagnostic;
        public SessionProgressSave.OfflineAdoptionOutcome LastOfflineSettlement => _savePump == null ? null : _savePump.LastOfflineSettlement;
        public event Action<SessionProgressSave.OfflineAdoptionOutcome> OfflineSettled;

        public FeatureDiagnostic EnableProductSaving(SessionProgressRestore.Applied startup, Action<Action> dispatch = null,
            Action<Action> returnToOwner = null, OfflinePolicySource offlinePolicy = null, Func<string, OfflinePolicySource> findOfflinePolicy = null)
        {
            if (_saveRequests == null || _savePump != null || startup == null || !_active || !_ownsSession
                || !startup.Snapshot.Gameplay.State.Stamp.SameExecution(Current.Gameplay.State.Stamp)
                || Thread.CurrentThread.ManagedThreadId != _thread)
            {
                return new FeatureDiagnostic("ProductSaveHostUnavailable", "host.binding");
            }
            _savePump = new SessionSavePump(_saveRequests, startup, dispatch, returnToOwner);
            _savePump.EnableOffline(offlinePolicy, findOfflinePolicy, NotifyOfflineSettled);
            return null;
        }

        public IDisposable Subscribe(Action<SessionReadSnapshot> published, Action<SessionInputToken> cancelled)
        {
            if (!_active || _busy || Thread.CurrentThread.ManagedThreadId != _thread) { throw new InvalidOperationException("SessionBindingInactive"); }
            return new Observation(_session, published, cancelled);
        }

        private sealed class Observation : IDisposable
        {
            private GameSession _session;
            private readonly Action<SessionReadSnapshot> _published;
            private readonly Action<SessionInputToken> _cancelled;
            internal Observation(GameSession session, Action<SessionReadSnapshot> published, Action<SessionInputToken> cancelled)
            {
                _session = session; _published = published; _cancelled = cancelled;
                session.Published += published; session.InputCancelled += cancelled;
            }
            public void Dispose()
            {
                if (_session == null) { return; }
                _session.Published -= _published; _session.InputCancelled -= _cancelled; _session = null;
            }
        }

        public GameSessionResult Tap(SessionBindingInput input, GameplayStamp expected)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding")
                : !_session.NextCommandSequence.HasValue ? Error("GameCommandSequenceExhausted")
                : _session.Tap(expected, _session.NextCommandSequence.Value, input.Token), gameplayInput: true);
        }

        public GameSessionResult Purchase(SessionBindingInput input, GameplayStamp expected, string id, ExactValue quantity)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding")
                : !_session.NextCommandSequence.HasValue ? Error("GameCommandSequenceExhausted")
                : _session.Purchase(expected, _session.NextCommandSequence.Value, id, quantity, input.Token), gameplayInput: true);
        }

        public SessionLifecycleBinding(GameSession session, bool ownsSession = true, SessionSaveRequests saveRequests = null)
        {
            if (session == null) { throw new ArgumentNullException(nameof(session)); }
            if (session.Lifecycle.State == "Closed") { throw new ArgumentException("A closed session cannot be rebound."); }
            if (saveRequests != null && !saveRequests.Targets(session))
            {
                throw new ArgumentException("Save requests must belong to this session.", nameof(saveRequests));
            }

            _session = session; _ownsSession = ownsSession;
            _saveRequests = saveRequests;
        }

        public FeatureValidationResult<SessionBindingInput> CaptureInput()
        {
            if (!_active || _busy || Thread.CurrentThread.ManagedThreadId != _thread)
            {
                return FeatureValidationResult<SessionBindingInput>.Failure(new FeatureDiagnostic("SessionBindingInactive", "binding.input"));
            }
            if (OfflineInputBlocked)
            {
                return FeatureValidationResult<SessionBindingInput>.Failure(new FeatureDiagnostic("OfflineSettlementRequired", "binding.input"));
            }
            return FeatureValidationResult<SessionBindingInput>.Success(new SessionBindingInput(this, _session.CurrentInputToken));
        }

        public GameSessionResult Tap(SessionBindingInput input, GameplayStamp expected, long sequence)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding") : _session.Tap(expected, sequence, input.Token),
                gameplayInput: true);
        }

        public GameSessionResult Purchase(SessionBindingInput input, GameplayStamp expected, long sequence, string id, ExactValue quantity)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding") : _session.Purchase(expected, sequence, id, quantity, input.Token),
                gameplayInput: true);
        }

        public GameSessionResult Tick()
        {
            return Call(() =>
            {
                if (_savePump != null && (_savePump.ProcessOffline() || OfflineInputBlocked)) { return Error(null); }
                if (_savePump != null && _session.HasSaveForeground && !_session.Lifecycle.TimeFaulted
                    && _session.UnsettledTime.Pending.Count != 0)
                {
                    // Keep the clock anchor while draining, so the next observation measures the remaining elapsed time once.
                    return _session.Advance(segmentCount: 1);
                }
                var result = _session.Tick();
                if (_savePump != null && !_savePump.HasOfflineWork) { _savePump.Tick(); }
                return result;
            });
        }
        // Retry known pending without observing a second interval or replaying a failed input.
        public GameSessionResult Advance(int maximumSegments = 1, ExactValue lastDuration = null)
        {
            return Call(() => _session.Advance(maximumSegments, lastDuration));
        }
        public GameSessionResult ApplicationPause(bool paused) =>
            Transition(() => paused ? _session.Suspend() : _session.Resume(), paused ? "Suspend" : "Resume");
        public GameSessionResult ApplicationFocus(bool focused) { return Call(() => _session.FocusChanged(focused)); }
        public GameSessionResult GameplayPause(bool paused) =>
            Transition(() => _session.SetGameplayPaused(paused), paused ? "GameplayPause" : "GameplayResume");
        public GameSessionResult RecoverClock() => Transition(() => _session.RecoverClock(), "Resume");

        public GameSessionResult Close()
        {
            if (!_active) { return Error(null); }
            if (_busy) { return Error("SessionBindingRequestInProgress"); }
            if (Thread.CurrentThread.ManagedThreadId != _thread) { return Error("SessionThreadMismatch"); }
            _busy = true;
            try
            {
                if (_savePump != null && _savePump.HasOfflineWork) { _saveRequests.ClearLifecycleBasis(); }
                var save = _ownsSession && _saveRequests != null ? _saveRequests.PrepareClose() : null;
                GameSessionResult closed = _ownsSession ? _session.Close() : Error(null);
                bool finished = closed.IsSuccessful || closed.Error.Code == "SessionClosed";
                if (save != null)
                {
                    _saveRequests.FinishClose(save, finished);
                }

                if (!finished) { return closed; }
                _active = false;
                if (_savePump != null) { _savePump.AfterBoundary(closing: true); }
                return closed.IsSuccessful ? closed : Error(null);
            }
            finally { _busy = false; }
        }

        private GameSessionResult Transition(Func<GameSessionResult> action, string reason)
        {
            return Call(() =>
            {
                string before = _session.Lifecycle.State;
                var result = action();
                if (_saveRequests != null && before != _session.Lifecycle.State)
                {
                    if (_savePump != null && reason == "Resume" && _savePump.OnResume()) { return result; }
                    if (_savePump != null && _savePump.HasOfflineWork) { return result; }
                    _saveRequests.RequestBoundary(reason);
                    if (_savePump != null) { _savePump.AfterBoundary(suspend: reason == "Suspend"); }
                }

                return result;
            });
        }

        public void Dispose()
        {
            if (Thread.CurrentThread.ManagedThreadId != _thread) { throw new InvalidOperationException("SessionThreadMismatch"); }
            if (_busy) { _closeRequested = true; return; }
            var closed = Close();
            if (!closed.IsSuccessful) { throw new InvalidOperationException(closed.Error.Code); }
        }

        private void NotifyOfflineSettled(SessionProgressSave.OfflineAdoptionOutcome outcome)
        {
            var notify = OfflineSettled;
            if (notify != null) { notify(outcome); }
        }

        private bool OfflineInputBlocked => _savePump != null && _savePump.IsOfflineInputBlocked;

        private GameSessionResult Call(Func<GameSessionResult> action, bool gameplayInput = false)
        {
            if (!_active) { return Error("SessionBindingInactive"); }
            if (_busy) { return Error("SessionBindingRequestInProgress"); }
            if (Thread.CurrentThread.ManagedThreadId != _thread) { return Error("SessionThreadMismatch"); }
            if (gameplayInput && OfflineInputBlocked) { return Error("OfflineSettlementRequired"); }
            _busy = true;
            try { return action(); }
            finally
            {
                _busy = false;
                if (_closeRequested)
                {
                    _closeRequested = false;
                    Dispose();
                }
            }
        }

        private GameSessionResult Error(string code)
        {
            long revision = Current.Gameplay.State.Stamp.Revision;
            return new GameSessionResult(code == null ? null : new FeatureDiagnostic(code, "binding"), Current, revision, revision, false, new FeatureDiagnostic[0]);
        }
    }
}
