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
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private bool _active = true;
        private bool _busy;
        private bool _closeRequested;
        public bool IsActive { get { return _active; } }
        public SessionReadSnapshot Current { get { return _session.Current; } }
        public SessionLifecycleSnapshot Lifecycle { get { return _session.Lifecycle; } }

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
                : _session.Tap(expected, _session.NextCommandSequence.Value, input.Token));
        }

        public GameSessionResult Purchase(SessionBindingInput input, GameplayStamp expected, string id, ExactValue quantity)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding")
                : !_session.NextCommandSequence.HasValue ? Error("GameCommandSequenceExhausted")
                : _session.Purchase(expected, _session.NextCommandSequence.Value, id, quantity, input.Token));
        }

        public SessionLifecycleBinding(GameSession session, bool ownsSession = true)
        {
            if (session == null) { throw new ArgumentNullException(nameof(session)); }
            if (session.Lifecycle.State == "Closed") { throw new ArgumentException("A closed session cannot be rebound."); }
            _session = session; _ownsSession = ownsSession;
        }

        public FeatureValidationResult<SessionBindingInput> CaptureInput()
        {
            if (!_active || _busy || Thread.CurrentThread.ManagedThreadId != _thread)
            {
                return FeatureValidationResult<SessionBindingInput>.Failure(new FeatureDiagnostic("SessionBindingInactive", "binding.input"));
            }
            return FeatureValidationResult<SessionBindingInput>.Success(new SessionBindingInput(this, _session.CurrentInputToken));
        }

        public GameSessionResult Tap(SessionBindingInput input, GameplayStamp expected, long sequence)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding") : _session.Tap(expected, sequence, input.Token));
        }

        public GameSessionResult Purchase(SessionBindingInput input, GameplayStamp expected, long sequence, string id, ExactValue quantity)
        {
            return Call(() => input == null || !ReferenceEquals(input.Owner, this) ? Error("StaleSessionBinding") : _session.Purchase(expected, sequence, id, quantity, input.Token));
        }

        public GameSessionResult Tick() { return Call(() => _session.Tick()); }
        // Retry known pending without observing a second interval or replaying a failed input.
        public GameSessionResult Advance(int maximumSegments = 1, ExactValue lastDuration = null)
        {
            return Call(() => _session.Advance(maximumSegments, lastDuration));
        }
        public GameSessionResult ApplicationPause(bool paused) { return Call(() => paused ? _session.Suspend() : _session.Resume()); }
        public GameSessionResult ApplicationFocus(bool focused) { return Call(() => _session.FocusChanged(focused)); }
        public GameSessionResult GameplayPause(bool paused) { return Call(() => _session.SetGameplayPaused(paused)); }
        public GameSessionResult RecoverClock() { return Call(() => _session.RecoverClock()); }

        public GameSessionResult Close()
        {
            if (!_active) { return Error(null); }
            if (_busy) { return Error("SessionBindingRequestInProgress"); }
            if (Thread.CurrentThread.ManagedThreadId != _thread) { return Error("SessionThreadMismatch"); }
            _busy = true;
            try
            {
                GameSessionResult closed = _ownsSession ? _session.Close() : Error(null);
                if (!closed.IsSuccessful && closed.Error.Code != "SessionClosed") { return closed; }
                _active = false;
                return closed.IsSuccessful ? closed : Error(null);
            }
            finally { _busy = false; }
        }

        public void Dispose()
        {
            if (Thread.CurrentThread.ManagedThreadId != _thread) { throw new InvalidOperationException("SessionThreadMismatch"); }
            if (_busy) { _closeRequested = true; return; }
            var closed = Close();
            if (!closed.IsSuccessful) { throw new InvalidOperationException(closed.Error.Code); }
        }

        private GameSessionResult Call(Func<GameSessionResult> action)
        {
            if (!_active) { return Error("SessionBindingInactive"); }
            if (_busy) { return Error("SessionBindingRequestInProgress"); }
            if (Thread.CurrentThread.ManagedThreadId != _thread) { return Error("SessionThreadMismatch"); }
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
