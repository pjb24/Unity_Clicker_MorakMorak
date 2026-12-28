using System;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed class PlayerGameplayHost : MonoBehaviour
    {
        private static readonly Func<IPanel, Vector2, Vector2> ScreenToPanel = RuntimePanelUtils.ScreenToPanel;
        [SerializeField] private PrototypeGameBootstrap _bootstrap = null;
        [SerializeField] private UIDocument _document = null;
        [SerializeField] private TextAsset _themeSelection = null;
        [SerializeField] private TextAsset[] _themeDefinitions = new TextAsset[0];
        [SerializeField] private ThemeAssetCatalog[] _themeCatalogs = new ThemeAssetCatalog[0];
        [SerializeField] private ThemeAssetCatalogV2[] _themeCatalogsV2 = new ThemeAssetCatalogV2[0];
        [SerializeField] private Shader[] _themeHostShaders = new Shader[0];
        [SerializeField] private AudioSource _themeAudioSource = null;
        [SerializeField] private PlayerPresentationBindings _presentationBindings = new PlayerPresentationBindings();
        public PlayerPresentationBindings PresentationBindings { get { return _presentationBindings; } }
        private PlayerThemeMedia _media;
        private PlayerGameplayPresentation _presentation;
        private readonly PlayerPresentationPreparer _presentationPreparer = new PlayerPresentationPreparer();
        private readonly IMonotonicClockSource _effectClock = new StopwatchClockSource();
        private long _presentationGeneration;
        private object _bindingEpoch = new object();
        private bool _bindingBusy, _retryRequested;
        private Func<PrototypeProductComposition, VisualElement, bool> _sourceIsCurrent;
        private AudioSourcePresentationFeedback _audio;
        private PrototypeProductComposition _bound, _failed;
        private PlayerGameplayController _controller;
        private PlayerGameplayView _view;
        private VisualElement _documentRoot;
        private VisualElement _savePromptRoot;
        private PlayerSavePrompt _savePrompt;
        private bool _savePromptVisible;
        private bool _modalBlocked;
        private bool InputModalBlocked => _modalBlocked || _savePromptVisible;
        private bool _applicationFocused = true, _applicationPaused;
        private Rect _physicalSafeArea;
        private Vector2Int _screenSize;
        public FeatureDiagnostic LastError { get; private set; }
        private PlayerObservationSession _observation;
        private string _observationStatus = "NotInitialized";
        private bool _observationInitialized;
        public string ObservationStatus { get { return _observation == null ? _observationStatus : _observation.Status; } }

        private void Awake()
        {
            if (_observationInitialized) { return; }
            _observationInitialized = true;
            try
            {
                var asset = Resources.Load<TextAsset>(PlayerObservationProfile.ResourceKey);
                var profile = PlayerObservationProfile.Read(asset == null ? null : asset.text);
                if (!profile.IsValid)
                {
                    _observationStatus = profile.Error.Code;
                    ReportObservationInitializationFailure("InvalidProfile");
                    return;
                }
                _observation = new PlayerObservationSession(profile.Value.Enabled, () => Time.realtimeSinceStartupAsDouble,
                    line => Debug.Log(line, this));
            }
            catch (Exception)
            {
                _observationStatus = "ObservationInitializationFailed";
                ReportObservationInitializationFailure("InitializationFailed");
            }
        }
        private void ReportObservationInitializationFailure(string status)
        {
            // Only the two fixed initialization codes above are accepted here. A broken log handler cannot break gameplay Awake.
            try { Debug.LogWarning("[MorakObservation]{\"schemaVersion\":1,\"status\":\"" + status + "\",\"action\":\"ObservationDisabled\"}", this); }
            catch (Exception) { _observationStatus = "ObservationInitializationLogFailed"; }
        }

        private void LateUpdate()
        {
            if (_bindingBusy) { return; }
            if (_bootstrap == null || _document == null || !_document.isActiveAndEnabled || _document.rootVisualElement.panel == null)
            { DetachSavePrompt(); Detach(); return; }
            PrototypeProductComposition candidate = _bootstrap.Current;
            VisualElement root = _document.rootVisualElement;
            UpdateSavePrompt(root);
            if (_sourceIsCurrent == null) { _sourceIsCurrent = IsCurrentSource; }
            AdvanceBinding(candidate, root, _document.visualTreeAsset, _sourceIsCurrent);
            if (_view != null) { UpdateSafeArea(root, Screen.safeArea, new Vector2Int(Screen.width, Screen.height), ScreenToPanel); }
            AdvanceObservation(_sourceIsCurrent);
        }
        // Called only after the frame's binding, safe-area and presentation phases. The lease is also checked between parts.
        private void AdvanceObservation(Func<PrototypeProductComposition, VisualElement, bool> sourceIsCurrent)
        {
            if (_observation == null || !_observation.Enabled) { return; }
            if (!isActiveAndEnabled || _bindingBusy || !_applicationFocused || _applicationPaused || _bound == null
                || _view == null || _presentation == null || !_presentation.IsPublished || !_bound.Binding.IsActive
                || _documentRoot == null || _documentRoot.panel == null || sourceIsCurrent == null)
            { _observation.Suspend(); return; }
            var bound = _bound; var view = _view; var root = _documentRoot; var owner = _presentation;
            object epoch = _bindingEpoch; long generation = _presentationGeneration;
            var current = bound.Binding.Current;
            Func<bool> lease = () => this != null && isActiveAndEnabled && !_bindingBusy && _applicationFocused && !_applicationPaused
                && ReferenceEquals(epoch, _bindingEpoch) && ReferenceEquals(bound, _bound) && bound.Binding.IsActive
                && ReferenceEquals(view, _view) && ReferenceEquals(root, _documentRoot) && root.panel != null
                && ReferenceEquals(owner, _presentation) && owner.IsPublished && owner.Generation == generation
                && _presentationGeneration == generation && ReferenceEquals(current, bound.Binding.Current) && sourceIsCurrent(bound, root);
            _observation.Advance(epoch, current.Gameplay.State.Stamp, lease,
                () => PlayerObservationCapture.Read(bound.Binding, view, generation, _applicationFocused, _applicationPaused, lease));
        }
        public void StopObservation() { if (_observation != null) { _observation.Stop(); } }
        // Same frame phase as LateUpdate; tests supply fixed screen geometry/projection, never a Scene.
        private void UpdateSafeArea(VisualElement root, Rect safe, Vector2Int size, Func<IPanel, Vector2, Vector2> screenToPanel)
        {
            if (_view != null)
            {
                PlayerGameplayView currentView = _view; PlayerGameplayController currentController = _controller;
                // A proportional resize can leave logical bounds unchanged, but still invalidates the gesture.
                if (_physicalSafeArea != safe || _screenSize != size)
                {
                    currentView.CancelInput();
                    if (!ReferenceEquals(_view, currentView) || !ReferenceEquals(_controller, currentController)) { return; }
                    _physicalSafeArea = safe; _screenSize = size;
                }
                if (root.panel == null) { Detach(); return; }
                Vector2 top = screenToPanel(root.panel, new Vector2(safe.xMin, size.y - safe.yMax));
                Vector2 bottom = screenToPanel(root.panel, new Vector2(safe.xMax, size.y - safe.yMin));
                top = root.WorldToLocal(top); bottom = root.WorldToLocal(bottom);
                currentView.UpdateSafeArea(Rect.MinMaxRect(top.x, top.y, bottom.x, bottom.y));
                if (ReferenceEquals(_view, currentView) && ReferenceEquals(_controller, currentController)) { currentController.AdvancePresentation(); }
            }
        }
        // Shared by LateUpdate and focused EditMode tests; document/environment identity stays at the caller boundary.
        private void AdvanceBinding(PrototypeProductComposition candidate, VisualElement root, VisualTreeAsset sourceAsset,
            Func<PrototypeProductComposition, VisualElement, bool> sourceIsCurrent)
        {
            if (_bindingBusy) { return; }
            if (!isActiveAndEnabled || root == null || root.panel == null || sourceIsCurrent == null) { Detach(); return; }
            if (candidate == null || !candidate.Binding.IsActive) { Detach(); return; }
            if (!ReferenceEquals(root, _documentRoot)) { Detach(); _failed = null; _documentRoot = root; }
            if (_presentation != null && !_presentation.IsValidFor(candidate.Binding.Current.Gameplay.State.Stamp))
            { Detach(); _failed = null; }
            if (_retryRequested || !ReferenceEquals(candidate, _bound) && !ReferenceEquals(candidate, _failed))
            {
                _retryRequested = false; _bindingBusy = true;
                // The same authored tree and native slots cannot have two owners, even while preparing.
                Detach(); object attempt = _bindingEpoch;
                PlayerGameplayPresentation presentation = null; AudioSourcePresentationFeedback audio = null;
                try
                {
                    if (_presentationGeneration == long.MaxValue) { throw new InvalidOperationException("PlayerPresentationGenerationExhausted"); }
                    long generation = ++_presentationGeneration;
                    if (sourceAsset == null) { throw new InvalidOperationException("UIDocument Source Asset must reference the authored PlayerGameplay.uxml."); }
                    if (_themeAudioSource != null) { audio = new AudioSourcePresentationFeedback(_themeAudioSource); }
                    var source = PlayerThemeMediaLoader.ResolveSource(candidate, _themeSelection, _themeDefinitions, _themeCatalogs, _themeCatalogsV2, _themeHostShaders);
                    if (!source.IsValid) { throw new InvalidOperationException(source.Error.Code + " " + source.Error.Field); }
                    var prepared = PlayerGameplayPresentation.Prepare(_presentationPreparer, source.Value, _presentationBindings, root,
                        candidate.Binding, candidate, candidate.Definition.Policy, generation, _effectClock, _themeHostShaders, audio,
                        () => IsCurrentAttempt(attempt, candidate, root, sourceIsCurrent));
                    if (!prepared.IsValid) { throw new InvalidOperationException(prepared.Error.Code + " " + prepared.Error.Field + " " + prepared.Error.Details); }
                    presentation = prepared.Value;
                    if (!presentation.TryPublish(InputModalBlocked, _applicationFocused, _applicationPaused))
                    { throw new InvalidOperationException(presentation.LastError == null ? "PlayerPresentationPublicationFailed" : presentation.LastError.Code + " " + presentation.LastError.Details); }
                    if (!IsCurrentAttempt(attempt, candidate, root, sourceIsCurrent)) { return; }
                    _bound = candidate; _presentation = presentation; _view = presentation.View; _controller = presentation.Controller;
                    _media = presentation.Media; _audio = audio; _documentRoot = root; LastError = null;
                    presentation = null; audio = null;
                }
                catch (Exception error)
                {
                    if (!ReferenceEquals(attempt, _bindingEpoch) || !isActiveAndEnabled) { return; }
                    _failed = candidate; _documentRoot = root;
                    LastError = new FeatureDiagnostic("PlayerViewPreparationFailed", "player.host", details: error.Message);
                    Debug.LogError("[PlayerGameplayHost] " + LastError.Code + " " + LastError.Details, this);
                }
                finally { Release(presentation); Release(audio); _bindingBusy = false; }
            }
        }
        // Modal owners call this before covering the input host; decorative slots never own game commands.
        public void SetModalBlocked(bool blocked) { _modalBlocked = blocked; if (_view != null) { _view.SetModalBlocked(InputModalBlocked); } }

        private void UpdateSavePrompt(VisualElement root)
        {
            if (!ReferenceEquals(root, _savePromptRoot))
            {
                DetachSavePrompt();
                _savePromptRoot = root;
                try { _savePrompt = new PlayerSavePrompt(root, _bootstrap); }
                catch (InvalidOperationException error) { Debug.LogError("[PlayerGameplayHost] " + error.Message, this); }
            }

            _savePromptVisible = _savePrompt != null && _savePrompt.Refresh();
            if (_view != null) { _view.SetModalBlocked(InputModalBlocked); }
        }

        private void DetachSavePrompt()
        {
            if (_savePrompt != null) { _savePrompt.Dispose(); }
            _savePrompt = null;
            _savePromptRoot = null;
            _savePromptVisible = false;
        }
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && _observation != null) { _observation.Suspend(); }
            _applicationFocused = focused; var controller = _controller; var view = _view;
            if (controller != null) { controller.SetApplicationFocused(focused); if (!focused && view != null && ReferenceEquals(_view, view)) { view.CancelInput(); } }
        }
        private void OnApplicationPause(bool paused)
        {
            if (paused && _observation != null) { _observation.Suspend(); }
            _applicationPaused = paused; var controller = _controller; var view = _view;
            if (controller != null) { controller.SetApplicationPaused(paused); if (paused && view != null && ReferenceEquals(_view, view)) { view.CancelInput(); } }
        }
        private void OnDisable() { DetachSavePrompt(); Detach(); _failed = null; }
        private void OnDestroy() { DetachSavePrompt(); Detach(); if (_observation != null) { _observation.Dispose(); } _presentationPreparer.Dispose(); }
        public void RetryPresentationBinding() { _failed = null; _retryRequested = true; _bindingEpoch = new object(); }
        private bool IsCurrentAttempt(object attempt, PrototypeProductComposition candidate, VisualElement root,
            Func<PrototypeProductComposition, VisualElement, bool> sourceIsCurrent)
        {
            return ReferenceEquals(attempt, _bindingEpoch) && isActiveAndEnabled && candidate.Binding.IsActive && root.panel != null
                && sourceIsCurrent(candidate, root);
        }
        private bool IsCurrentSource(PrototypeProductComposition candidate, VisualElement root)
        {
            return _bootstrap != null && ReferenceEquals(_bootstrap.Current, candidate) && _document != null
                && _document.isActiveAndEnabled && ReferenceEquals(_document.rootVisualElement, root);
        }
#if UNITY_EDITOR
        [ContextMenu("Retry Player Presentation")]
        private void RetryPlayerPresentation() { RetryPresentationBinding(); }
        [ContextMenu("Log Player Input Snapshot")]
        private void LogPlayerInputSnapshot()
        {
            if (_view == null || _bound == null)
            {
                Debug.Log("[PlayerGameplayHost] Bound=False Error=" + (LastError == null ? "None" : LastError.Code + " " + LastError.Details), this);
                return;
            }
            Debug.Log("[PlayerGameplayHost] Bound=True Blocked=" + _view.InputBlocked + " Down=" + _view.PointerDownCount
                + " Up=" + _view.PointerUpCount + " LastInput=" + _view.LastPointerOutcome
                + " Balance=" + _bound.Binding.Current.Gameplay.State.Balance + " Display=" + _view.DisplayedBalance
                + " PresentationGeneration=" + (_presentation == null ? -1 : _presentation.Generation), this);
        }
#endif
        private void Detach()
        {
            if (_observation != null) { _observation.Suspend(); }
            var presentation = _presentation; var controller = _controller; var view = _view; var media = _media; var audio = _audio;
            _bindingEpoch = new object(); _presentation = null; _controller = null; _view = null; _media = null; _audio = null;
            _bound = null; _documentRoot = null;
            if (presentation != null) { Release(presentation); if (presentation.CleanupError != null) { LastError = presentation.CleanupError; } }
            else { Release(controller); Release(view); Release(media); } // Also supports standalone/injected legacy bindings.
            Release(audio);
        }
        private void Release(IDisposable resource)
        {
            if (resource == null) { return; }
            try { resource.Dispose(); }
            catch (Exception error) { LastError = new FeatureDiagnostic("PlayerPresentationCleanupFailed", "player.host", details: error.GetType().Name); }
        }
    }
}
