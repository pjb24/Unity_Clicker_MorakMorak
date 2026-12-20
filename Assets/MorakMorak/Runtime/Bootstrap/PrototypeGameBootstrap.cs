using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed class PrototypeGameBootstrap : MonoBehaviour
    {
        internal const string ProgressPolicyResource = "ProgressPolicies/";
        private const string PrototypeSlotId = "slot-0001";
        private static readonly ProgressSaveAdmission ProgressAdmission = new ProgressSaveAdmission();
        private static readonly Lazy<IStoragePort> ProgressStorage = new Lazy<IStoragePort>(
            () => CreateProgressStorage(UnityEngine.Application.persistentDataPath));
        [SerializeField] private TextAsset _identifierProfile = null;
        [SerializeField] private TextAsset _featureGraph = null;
        [SerializeField] private TextAsset _gameRegistry = null;
        [SerializeField] private TextAsset _configuration = null;
        [SerializeField] private TextAsset _policy = null;
        [SerializeField] private SessionLifecycleHost _host = null;
        private PrototypeProductController _controller;
        private string _startupSlotId = PrototypeSlotId;
        private bool _started;
        private bool _restartRequested;
        private bool _quitting;
        public PrototypeProductComposition Current { get { return _controller == null ? null : _controller.Current; } }
        public PrototypeProductController.StartupChoice PendingStartup => _controller == null ? null : _controller.PendingStartup;
        public FeatureDiagnostic LastInitializationError { get; private set; }

        private void Start()
        {
            _started = true;
            InspectStartup(_startupSlotId);
        }

        private void OnEnable() { _restartRequested = _started && !_quitting; }

        private void Update()
        {
            if (!_restartRequested || (_host != null && (!_host.isActiveAndEnabled || _host.IsApplicationPaused))) { return; }
            _restartRequested = false;
            InspectStartup(_startupSlotId);
        }

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame() => InitializeNewGame(PrototypeSlotId);

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame(string slotId)
        {
            var choice = PendingStartup;
            return choice != null && choice.Kind == PrototypeProductController.StartupChoiceKind.NewGame && choice.Owner.SlotId == slotId
                ? ConfirmStartup(choice) : Fail("ProductEmptySlotSelectionRequired", "bootstrap.startup");
        }

        public FeatureValidationResult<PrototypeProductComposition> ConfirmStartup(PrototypeProductController.StartupChoice choice)
        {
            if (_host != null && _host.IsApplicationPaused) { return PausedStartup(); }
            return _controller == null ? Fail("ProductStartupChoiceStale", "bootstrap.startup") : Record(_controller.ConfirmStartup(choice));
        }

        public FeatureValidationResult<PrototypeProductComposition> InspectStartup(string slotId)
        {
            if (_quitting || !isActiveAndEnabled || _host == null || !_host.isActiveAndEnabled) { return Fail("MissingProductHost", "bootstrap.host"); }
            if (Current != null && Current.Binding.Lifecycle.State != "Closed") { return Fail("LiveConfigurationChangeNotSupported", "bootstrap.lifetime"); }
            if (PendingStartup != null && PendingStartup.Owner.SlotId != slotId) { return Fail("ProductStartupChoiceRequired", "bootstrap.startup"); }
            _startupSlotId = slotId;
            if (_host.IsApplicationPaused)
            {
                _restartRequested = true;
                LastInitializationError = null;
                return PausedStartup();
            }
            _restartRequested = false;
            var profile = ReadText(_identifierProfile, "bootstrap.identifierProfile");
            if (!profile.IsValid) { return Failure(profile.Error); }
            var graph = ReadText(_featureGraph, "bootstrap.featureGraph");
            if (!graph.IsValid) { return Failure(graph.Error); }
            var registry = ReadText(_gameRegistry, "bootstrap.gameRegistry");
            if (!registry.IsValid) { return Failure(registry.Error); }
            var configuration = ReadText(_configuration, "bootstrap.configuration");
            if (!configuration.IsValid) { return Failure(configuration.Error); }
            if (_policy == null) { return Fail("MissingProductAsset", "bootstrap.policy"); }
            if (_controller == null || _controller.IsDisposed)
            {
                var owner = SynchronizationContext.Current;
                _controller = owner == null ? new PrototypeProductController(_host, ProgressAdmission)
                    : new PrototypeProductController(_host, ProgressAdmission, work => Task.Run(work), complete => owner.Post(_ => complete(), null));
            }
            return Record(_controller.InspectStartup(profile.Value, graph.Value, registry.Value, configuration.Value,
                new PrototypePolicyTextAssetSource(_policy, new PrototypePolicyJsonCodec(), "product-policy:" + _policy.name), new StopwatchClockSource(),
                LoadProgressPolicies(), slotId, ProgressStorage.Value));
        }

        private FeatureValidationResult<PrototypeProductComposition> Record(FeatureValidationResult<PrototypeProductComposition> result)
        {
            var error = result.IsValid || result.Error.Code == "ProductStartupChoiceRequired" ? null : result.Error;
            if (error != null && error.Code == "SessionHostSuspended" && error.Field == "host.binding")
            {
                _restartRequested = true;
                LastInitializationError = null;
                return result;
            }
            LastInitializationError = error;
            if (error != null) { Debug.LogError("[PrototypeGameBootstrap] " + error.Code + " Field=" + error.Field, this); }
            return result;
        }

        private static FeatureValidationResult<PrototypeProductComposition> PausedStartup() =>
            FeatureValidationResult<PrototypeProductComposition>.Failure(new FeatureDiagnostic("SessionHostSuspended", "host.binding"));

        private void OnGUI()
        {
            var choice = PendingStartup;
            var error = LastInitializationError;
            if ((Current != null && Current.Binding.IsActive) || (choice == null && error == null)) { return; }

            var safe = Screen.safeArea;
            float width = Mathf.Min(380, Mathf.Max(1, safe.width - 32));
            var area = new Rect(safe.center.x - width / 2, Screen.height - safe.center.y - 70, width, 140);
            bool confirm = false;
            bool retry = false;
            GUILayout.BeginArea(area, GUI.skin.box);
            if (choice != null)
            {
                bool empty = choice.Kind == PrototypeProductController.StartupChoiceKind.NewGame;
                GUILayout.Label(choice.Owner.GameId + " / " + choice.Owner.SlotId);
                GUILayout.Label(empty ? "This save slot is empty." : "Restoring the previous save may lose recent progress.");
                confirm = GUILayout.Button(empty ? "Start New Game" : "Restore Previous Save", GUILayout.Height(44));
            }
            else
            {
                GUILayout.Label("The save slot could not be opened.");
                GUILayout.Label(error.Code);
                retry = GUILayout.Button("Retry", GUILayout.Height(44));
            }
            GUILayout.EndArea();
            if (confirm) { ConfirmStartup(choice); }
            if (retry) { InspectStartup(_startupSlotId); }
        }

        private void OnDisable() { ReleaseController(); }
        private void OnDestroy() { ReleaseController(); }
        private void OnApplicationQuit()
        {
            _quitting = true;
            ReleaseController();
        }

        private void ReleaseController()
        {
            _restartRequested = false;
            if (_controller != null) { _controller.Dispose(); }
        }

        private static IStoragePort CreateProgressStorage(string root)
        {
            try { return Path.IsPathRooted(root) ? new ProgressSaveFileStore(root) : null; }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException
                || error is IOException || error is System.Security.SecurityException || error is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static PrototypeProductPolicies.Inputs LoadProgressPolicies() => new PrototypeProductPolicies.Inputs(
            LoadPolicyBytes("SAVE_POLICY"), LoadPolicyBytes("OFFLINE_POLICY"), LoadPolicyBytes("NUMERIC_POLICY"), LoadPolicyBytes("TIME_POLICY"),
            Resources.LoadAll<TextAsset>(ProgressPolicyResource + "History").Select(asset => asset.bytes).ToArray());

        private static byte[] LoadPolicyBytes(string name)
        {
            var asset = Resources.Load<TextAsset>(ProgressPolicyResource + name);
            return asset == null ? null : asset.bytes;
        }

        private static FeatureValidationResult<string> ReadText(TextAsset asset, string field)
        {
            if (asset == null) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("MissingProductAsset", field)); }
            byte[] bytes = asset.bytes;
            if (bytes.Length > ConfigurationJsonCodec.MaximumCharacters * 4) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ConfigurationJsonBudgetExceeded", field)); }
            try
            {
                string text = new UTF8Encoding(false, true).GetString(bytes);
                return FeatureValidationResult<string>.Success(text.Length > 0 && text[0] == '\uFEFF' ? text.Substring(1) : text);
            }
            catch (DecoderFallbackException) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("InvalidConfigurationEncoding", field)); }
        }

        private FeatureValidationResult<PrototypeProductComposition> Fail(string code, string field) { return Failure(new FeatureDiagnostic(code, field)); }
        private FeatureValidationResult<PrototypeProductComposition> Failure(FeatureDiagnostic error)
        {
            LastInitializationError = error;
            Debug.LogError("[PrototypeGameBootstrap] " + error.Code + " Field=" + error.Field, this);
            return FeatureValidationResult<PrototypeProductComposition>.Failure(error);
        }

#if UNITY_EDITOR
        [ContextMenu("Start Explicit New Game")]
        private void StartExplicitNewGame() { InitializeNewGame(); }

        [ContextMenu("Log Product Snapshot")]
        private void LogProductSnapshot()
        {
            if (Current == null) { Debug.Log("[PrototypeGameBootstrap] Uninitialized", this); return; }
            var query = Current.ReadGameplay();
            if (!query.IsValid) { Debug.Log("[PrototypeGameBootstrap] Query=" + query.Error.Code, this); return; }
            Debug.Log("[PrototypeGameBootstrap] Game=" + Current.Definition.Configuration.Revision.GameId + " SupportRevision="
                + Current.Definition.Configuration.Revision.SupportRevision + " Revision=" + query.Value.Source.State.Stamp.Revision
                + " Balance=" + query.Value.Source.State.Balance + " Theme=" + Current.Definition.PresentationSelection.Mode, this);
        }
#endif
    }
}
