using System;
using MorakMorak.Application;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    public interface IPlayerGameplayView
    {
        void Render(GameplayQuerySnapshot query, bool running);
        void SetPressed(string action);
        void ShowSuccess(string action, ExactValue amount);
        void ShowDiagnostic(FeatureDiagnostic diagnostic);
        void CancelFeedback();
    }

    public sealed class PlayerGameplayController : IDisposable
    {
        private readonly SessionLifecycleBinding _binding;
        private readonly IGameplayQuerySource _query;
        private readonly IPlayerGameplayView _view;
        private readonly PlayerThemeMedia _media;
        private readonly IPlayerThemeEffectFeedback _effects;
        private readonly PlayerPresentationLifetime _presentationLifetime;
        private GameplayStamp _effectExecution;
        private long _downEffectGeneration = -1, _effectSequence, _lastEffectRevision;
        private object _feedbackScope = new object();
        private readonly PlayerPointerModel _pointer;
        private readonly IDisposable _observation;
        private SessionBindingInput _downInput;
        private bool _disposed, _busy, _ready, _blocked;
        private bool _publicationReady = true;
        public FeatureDiagnostic LastDiagnostic { get; private set; }
        public bool IsPressed { get { return _pointer.IsPressed; } }
        internal long? PendingInputGeneration { get { return _downInput == null ? (long?)null : _downInput.Generation; } }
        public bool Owns(int id) { return _pointer.Owns(id); }

        public PlayerGameplayController(SessionLifecycleBinding binding, IGameplayQuerySource query, PrototypePolicySnapshot policy, IPlayerGameplayView view, PlayerThemeMedia media = null,
            IPlayerThemeEffectFeedback effects = null)
        {
            _binding = binding ?? throw new ArgumentNullException(nameof(binding));
            _query = query ?? throw new ArgumentNullException(nameof(query));
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _media = media;
            _effects = effects;
            _presentationLifetime = effects as PlayerPresentationLifetime;
            _pointer = new PlayerPointerModel(PlayerLayout.Units(policy.Input["maximumMovement"]));
            Refresh();
            if (!_ready) { throw new InvalidOperationException("PlayerViewPreparationFailed"); }
            _observation = binding.Subscribe(OnPublished, OnInputCancelled);
        }
        public void Refresh()
        {
            if (_disposed) { return; }
            bool wasBusy = _busy; _busy = true;
            try
            {
                if (_presentationLifetime != null && !_binding.IsActive) { _presentationLifetime.Dispose(); }
                var read = _query.ReadGameplay();
                if (!read.IsValid) { _ready = false; Cancel(); Diagnose(read.Error); return; }
                if (_effectExecution == null) { _effectExecution = read.Value.Source.State.Stamp; _lastEffectRevision = _effectExecution.Revision; }
                bool running = _binding.IsActive && _binding.Lifecycle.State == "Running" && !_binding.Lifecycle.TimeFaulted;
                if (_presentationLifetime != null) { _presentationLifetime.ObserveSession(read.Value.Source.State.Stamp, _binding.IsActive, running); }
                _view.Render(read.Value, running);
                _ready = true;
            }
            catch (Exception error) { _ready = false; Cancel(); Diagnose(new FeatureDiagnostic("PlayerViewRefreshFailed", "player.view", details: error.GetType().Name)); }
            finally { _busy = wasBusy; }
        }
        public void SetBlocked(bool blocked)
        {
            if (_disposed || _blocked == blocked) { return; }
            _blocked = blocked;
            if (_presentationLifetime != null) { _presentationLifetime.SetBlocked(blocked); }
            Cancel();
        }
        public void Down(int id, double x, double y, string action, bool primary = true)
        {
            if (_disposed || _busy) { return; }
            bool accepted = _pointer.Down(id, x, y, _blocked || !_ready || !_publicationReady ? null : action, primary);
            if (!accepted) { return; }
            var input = _binding.CaptureInput();
            if (!input.IsValid) { Cancel(); Diagnose(input.Error); return; }
            _downInput = input.Value;
            _busy = true;
            try
            {
                _downEffectGeneration = -1;
                try { if (_effects != null) { _downEffectGeneration = _effects.Generation; } }
                catch (Exception error) { FeedbackFailed(error); }
                if (!_disposed) { _view.SetPressed(action); }
            }
            catch (Exception error) { Cancel(); Diagnose(new FeatureDiagnostic("PlayerPressFeedbackFailed", "player.view", details: error.GetType().Name)); }
            finally { _busy = false; }
        }
        public void Move(int id, double x, double y, string action)
        {
            if (_disposed) { return; }
            _pointer.Move(id, x, y, action);
            if (!_pointer.IsPressed) { ClearPressed(); }
        }
        public GameSessionResult Up(int id, double x, double y, string action, PlayerEffectPosition effectPosition = null)
        {
            if (_disposed) { return null; }
            string accepted = _pointer.Up(id, x, y, action); // Consume before query, command or any external callback.
            if (accepted == null) { return null; }
            SessionBindingInput input = _downInput; _downInput = null;
            long effectGeneration = _downEffectGeneration; _downEffectGeneration = -1;
            object feedbackScope = _feedbackScope;
            if (_busy || _blocked || !_ready || !_publicationReady) { ClearPressed(); return null; }
            _busy = true;
            try
            {
                ClearPressed();
                var read = _query.ReadGameplay();
                if (!read.IsValid) { Diagnose(read.Error); return null; }
                var before = read.Value.Source;
                GameSessionResult result = accepted == PlayerPointerModel.TapAction
                    ? _binding.Tap(input, before.State.Stamp)
                    : _binding.Purchase(input, before.State.Stamp, accepted, ExactValue.One);
                if (!result.IsSuccessful) { Diagnose(result.Error); return result; }
                if (result.InputPublished && !_disposed)
                {
                    try
                    {
                        ExactValue prior = accepted == PlayerPointerModel.TapAction ? before.Facts.TapAcquired : before.Facts.PurchaseSpent;
                        ExactValue current = accepted == PlayerPointerModel.TapAction ? result.Current.Gameplay.Facts.TapAcquired : result.Current.Gameplay.Facts.PurchaseSpent;
                        ExactValue delta = ExactValue.Create(current.Numerator * prior.Denominator - prior.Numerator * current.Denominator,
                            current.Denominator * prior.Denominator);
                        GameplayStamp stamp = result.Current.Gameplay.State.Stamp;
                        long sequence = ConsumeEffectSequence(stamp); // Consume before any external feedback, including callbacks that fail.
                        try { _view.ShowSuccess(accepted, delta); } catch (Exception error) { FeedbackFailed(error); }
                        try { if (!_disposed && !_blocked && ReferenceEquals(feedbackScope, _feedbackScope) && _media != null) { _media.PublishedSuccess(accepted, stamp); } }
                        catch (Exception error) { FeedbackFailed(error); }
                        try { PublishEffect(accepted, delta, stamp, effectGeneration, sequence, effectPosition, feedbackScope); }
                        catch (Exception error) { FeedbackFailed(error); }
                    }
                    catch (Exception error) { Diagnose(new FeatureDiagnostic("PlayerSuccessFeedbackFailed", "player.feedback", details: error.GetType().Name)); }
                }
                return result;
            }
            catch (Exception error)
            {
                Diagnose(new FeatureDiagnostic("PlayerCommandDispatchFailed", "player.command", details: error.GetType().Name));
                return null; // A dispatch exception never authorizes replay, even if an external port committed first.
            }
            finally { _busy = false; }
        }
        public void Cancel()
        {
            _pointer.Cancel(); _downInput = null; _downEffectGeneration = -1; ClearPressed();
            _feedbackScope = new object();
            if (_presentationLifetime != null) { _presentationLifetime.CancelAll(); }
            if (!_disposed) { CancelOutputs(); }
        }
        private void CancelOutputs()
        {
            try { _view.CancelFeedback(); }
            catch (Exception error) { LastDiagnostic = new FeatureDiagnostic("PlayerFeedbackCancellationFailed", "player.feedback", details: error.GetType().Name); }
            try { if (_media != null) { _media.Cancel(); } }
            catch (Exception error) { LastDiagnostic = new FeatureDiagnostic("PlayerAudioCancellationFailed", "player.feedback", details: error.GetType().Name); }
        }
        public void CaptureLost(int id) { if (_pointer.Owns(id)) { Cancel(); } }
        public void CaptureLost(int id, string action) { if (_pointer.Owns(id, action)) { Cancel(); } }
        public void Release(int id)
        {
            if (_pointer.Owns(id)) { Cancel(); }
            _pointer.Release(id);
            if (!_pointer.IsPressed) { _downInput = null; ClearPressed(); }
        }
        public void ResetInput() { _pointer.Reset(); Cancel(); }
        internal void SetPublicationReady(bool ready)
        { _publicationReady = false; ResetInput(); _publicationReady = ready && !_disposed; }
        // Called once per host LateUpdate, independently of commands and pointer events.
        public void AdvancePresentation()
        {
            if (_disposed || _presentationLifetime == null) { return; }
            var current = _binding.Current;
            _presentationLifetime.ObserveSession(current.Gameplay.State.Stamp, _binding.IsActive,
                _binding.IsActive && _binding.Lifecycle.State == "Running" && !_binding.Lifecycle.TimeFaulted);
            _presentationLifetime.Advance();
            if (_presentationLifetime.LastError != null) { Diagnose(_presentationLifetime.LastError); }
        }
        public void SetApplicationFocused(bool focused)
        { if (_disposed) { return; } if (_presentationLifetime != null) { _presentationLifetime.SetFocused(focused); } if (!focused) { ResetInput(); } }
        public void SetApplicationPaused(bool paused)
        { if (_disposed) { return; } if (_presentationLifetime != null) { _presentationLifetime.SetPaused(paused); } if (paused) { ResetInput(); } }
        public void ClosePresentation() { if (_presentationLifetime != null) { _presentationLifetime.Dispose(); } }
        private long ConsumeEffectSequence(GameplayStamp stamp)
        {
            if (_effects == null || _effectExecution == null || !_effectExecution.SameExecution(stamp) || stamp.Revision <= _lastEffectRevision) { return -1; }
            _lastEffectRevision = stamp.Revision;
            if (_effectSequence == long.MaxValue)
            { Diagnose(new FeatureDiagnostic("PlayerEffectSequenceExhausted", "player.feedback")); return -1; }
            return ++_effectSequence;
        }
        private void PublishEffect(string action, ExactValue amount, GameplayStamp stamp, long generation, long sequence, PlayerEffectPosition position, object feedbackScope)
        {
            if (_disposed || _blocked || !_ready || !ReferenceEquals(feedbackScope, _feedbackScope)
                || _effects == null || sequence < 0 || generation < 0) { return; }
            long currentGeneration = _effects.Generation;
            if (_disposed || _blocked || !_ready || !ReferenceEquals(feedbackScope, _feedbackScope) || currentGeneration != generation) { return; }
            string effectAction = action == PlayerPointerModel.TapAction ? "tap" : "purchase";
            string space = _effects.GetSpace(effectAction);
            if (space == null) { return; }
            ExactValue localX, localY;
            if (position == null || !position.TryGet(space, out localX, out localY))
            { Diagnose(new FeatureDiagnostic("InvalidPlayerEffectPosition", "player.feedback.position")); return; }
            // Port callbacks may retire the view while resolving its role. Check publication again immediately before delivery.
            if (_disposed || _blocked || !_ready || !ReferenceEquals(feedbackScope, _feedbackScope)) { return; }
            currentGeneration = _effects.Generation;
            if (_disposed || _blocked || !_ready || !ReferenceEquals(feedbackScope, _feedbackScope) || currentGeneration != generation) { return; }
            _effects.PublishedSuccess(new ThemeEffectRequest(stamp, generation, sequence, effectAction,
                effectAction == "tap" ? null : action, amount, localX, localY));
        }
        private void FeedbackFailed(Exception error)
        { Diagnose(new FeatureDiagnostic("PlayerSuccessFeedbackFailed", "player.feedback", details: error.GetType().Name)); }
        private void ClearPressed()
        {
            if (_disposed) { return; }
            try { _view.SetPressed(null); } catch (Exception error) { LastDiagnostic = new FeatureDiagnostic("PlayerPressFeedbackFailed", "player.view", details: error.GetType().Name); }
        }
        private void Diagnose(FeatureDiagnostic diagnostic)
        {
            LastDiagnostic = diagnostic;
            if (_disposed) { return; }
            try { _view.ShowDiagnostic(diagnostic); }
            catch (Exception error)
            {
                LastDiagnostic = new FeatureDiagnostic(diagnostic.Code, diagnostic.Field,
                    details: diagnostic.Details + "; DiagnosticDisplay:" + error.GetType().Name);
            }
        }
        private void OnPublished(SessionReadSnapshot snapshot) { if (!_disposed) { Refresh(); } }
        private void OnInputCancelled(SessionInputToken token) { if (!_disposed) { Cancel(); Refresh(); } }
        public void Dispose()
        {
            if (_disposed) { return; }
            _disposed = true; // Close admission before native cleanup callbacks can reenter input or Dispose.
            try
            {
                ResetInput(); ClosePresentation();
                try { _view.SetPressed(null); }
                catch (Exception error) { LastDiagnostic = new FeatureDiagnostic("PlayerPressFeedbackFailed", "player.view", details: error.GetType().Name); }
                CancelOutputs();
            }
            finally { _observation.Dispose(); }
        }
    }
}
