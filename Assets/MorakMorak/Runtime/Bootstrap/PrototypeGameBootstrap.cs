using System;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    [DisallowMultipleComponent]
    public sealed class PrototypeGameBootstrap : MonoBehaviour
    {
        [SerializeField] private TextAsset _identifierProfile = null;
        [SerializeField] private TextAsset _featureGraph = null;
        [SerializeField] private TextAsset _gameRegistry = null;
        [SerializeField] private TextAsset _configuration = null;
        [SerializeField] private TextAsset _policy = null;
        [SerializeField] private SessionLifecycleHost _host = null;
        private PrototypeProductController _controller;
        public PrototypeProductComposition Current { get { return _controller == null ? null : _controller.Current; } }
        public FeatureDiagnostic LastInitializationError { get; private set; }

        private void Start() { InitializeNewGame(); }

        public FeatureValidationResult<PrototypeProductComposition> InitializeNewGame()
        {
            if (!isActiveAndEnabled || _host == null) { return Fail("MissingProductHost", "bootstrap.host"); }
            if (Current != null && Current.Binding.Lifecycle.State != "Closed") { return Fail("LiveConfigurationChangeNotSupported", "bootstrap.lifetime"); }
            var profile = ReadText(_identifierProfile, "bootstrap.identifierProfile");
            if (!profile.IsValid) { return Failure(profile.Error); }
            var graph = ReadText(_featureGraph, "bootstrap.featureGraph");
            if (!graph.IsValid) { return Failure(graph.Error); }
            var registry = ReadText(_gameRegistry, "bootstrap.gameRegistry");
            if (!registry.IsValid) { return Failure(registry.Error); }
            var configuration = ReadText(_configuration, "bootstrap.configuration");
            if (!configuration.IsValid) { return Failure(configuration.Error); }
            if (_policy == null) { return Fail("MissingProductAsset", "bootstrap.policy"); }
            bool replacement = _controller == null || _controller.IsDisposed;
            var controller = replacement ? new PrototypeProductController(_host) : _controller;
            var result = controller.InitializeNewGame(profile.Value, graph.Value, registry.Value, configuration.Value,
                new PrototypePolicyTextAssetSource(_policy, new PrototypePolicyJsonCodec(), "product-policy:" + _policy.name), new StopwatchClockSource());
            if (result.IsValid) { _controller = controller; }
            else if (replacement) { controller.Dispose(); }
            LastInitializationError = result.Error;
            if (!result.IsValid) { Debug.LogError("[PrototypeGameBootstrap] " + result.Error.Code + " Field=" + result.Error.Field, this); }
            return result;
        }

        private void OnDisable() { if (_controller != null) { _controller.Dispose(); } }
        private void OnDestroy() { if (_controller != null) { _controller.Dispose(); } }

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
