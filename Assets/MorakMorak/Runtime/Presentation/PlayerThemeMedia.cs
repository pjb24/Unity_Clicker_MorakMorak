using System;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // Borrows shared assets. Owns only the resolver/feedback leases, never the original Unity objects.
    public sealed class PlayerThemeMedia : IDisposable
    {
        private readonly PreparedUnityThemeAssets _assets;
        private readonly IUnityPresentationFeedbackFactory _audio;
        private readonly GameplayStamp _execution;
        private IUnityPresentationFeedback _playing;
        private long _lastRevision;
        private bool _disposed;
        private readonly bool _ownsAssets;
        private bool _ready;
        public Sprite Icon { get { return _assets == null ? null : _assets.GetSprite("action-icon"); } }
        public bool IsValid { get { return !_disposed && (_assets == null || _assets.IsValid); } }

        private PlayerThemeMedia(PreparedUnityThemeAssets assets, IUnityPresentationFeedbackFactory audio, GameplayStamp execution, bool ownsAssets = true)
        {
            _assets = assets; _audio = audio; _execution = execution; _lastRevision = execution.Revision;
            _ownsAssets = ownsAssets; _ready = ownsAssets;
        }

        public static FeatureValidationResult<PlayerThemeMedia> Prepare(ThemeDefinitionSnapshot theme,
            ThemeAssetCatalog[] catalogs, IUnityPresentationFeedbackFactory audio, GameplayStamp execution)
        {
            if (execution == null || catalogs == null) { return Fail("InvalidPlayerThemeInput"); }
            return PrepareWithResolver(theme, new UnityThemeAssetResolver(catalogs), audio, execution);
        }
        public static FeatureValidationResult<PlayerThemeMedia> PrepareWithResolver(ThemeDefinitionSnapshot theme,
            IThemeAssetResolver resolver, IUnityPresentationFeedbackFactory audio, GameplayStamp execution)
        {
            if (execution == null) { return Fail("InvalidPlayerThemeInput"); }
            if (theme == null) { return FeatureValidationResult<PlayerThemeMedia>.Success(new PlayerThemeMedia(null, null, execution)); }
            if (resolver == null) { return Fail("MissingThemeAssetResolver"); }
            var prepared = resolver.Prepare(theme);
            if (prepared == null) { return Fail("MissingThemeAssetResult"); }
            if (!prepared.IsValid) { return FeatureValidationResult<PlayerThemeMedia>.Failure(prepared.Error); }
            var assets = prepared.Value as PreparedUnityThemeAssets;
            if (assets == null || !assets.IsValid) { if (prepared.Value != null) { prepared.Value.Dispose(); } return Fail("MissingUnityPresentationAssets"); }
            var result = FromAssets(theme, assets, audio, execution, true);
            if (!result.IsValid) { assets.Dispose(); } return result;
        }
        internal static FeatureValidationResult<PlayerThemeMedia> PrepareBorrowed(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets,
            IUnityPresentationFeedbackFactory audio, GameplayStamp execution)
        {
            if (execution == null) { return Fail("InvalidPlayerThemeInput"); }
            if (theme == null) { return assets == null ? FeatureValidationResult<PlayerThemeMedia>.Success(new PlayerThemeMedia(null, null, execution, false)) : Fail("ThemeAssetIdentityMismatch"); }
            if (assets == null || !assets.IsValid) { return Fail("MissingUnityPresentationAssets"); }
            return FromAssets(theme, assets, audio, execution, false);
        }
        private static FeatureValidationResult<PlayerThemeMedia> FromAssets(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets,
            IUnityPresentationFeedbackFactory audio, GameplayStamp execution, bool ownsAssets)
        {
            if (assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision || theme.Schema == 2 && theme.AssetReferences.Count > 0
                && (assets.Catalog == null || assets.Catalog.ThemeId != theme.ThemeId || assets.Catalog.ThemeRevision != theme.Revision))
            { return Fail("ThemeAssetIdentityMismatch"); }
            if (assets.GetAudio("action-sound") != null && audio == null)
            {
                return Fail("MissingPlayerThemeAudioOutput");
            }
            return FeatureValidationResult<PlayerThemeMedia>.Success(new PlayerThemeMedia(assets, audio, execution, ownsAssets));
        }

        // Called only after a published input. Consumes the stamp before external feedback can throw.
        internal bool ActivatePrepared()
        { if (!IsValid || _ownsAssets) { return false; } _ready = true; return true; }

        public bool PublishedSuccess(string action, GameplayStamp stamp)
        {
            if (!_ready || !IsValid || action != PlayerPointerModel.TapAction || stamp == null
                || !_execution.SameExecution(stamp) || stamp.Revision <= _lastRevision) { return false; }
            _lastRevision = stamp.Revision;
            AudioClip clip = _assets == null ? null : _assets.GetAudio("action-sound");
            if (clip == null) { return false; }
            Cancel();
            var prepared = _audio.Prepare(clip);
            if (!prepared.IsValid) { throw new InvalidOperationException(prepared.Error.Code); }
            _playing = prepared.Value;
            if (_playing == null || !_playing.IsValid) { Cancel(); throw new InvalidOperationException("InvalidPlayerThemeFeedback"); }
            try { _playing.Play(); }
            catch { Cancel(); throw; }
            return true;
        }

        public void Cancel()
        {
            IUnityPresentationFeedback playing = _playing; _playing = null;
            if (playing != null) { playing.Dispose(); }
        }
        public void Dispose()
        {
            if (_disposed) { return; }
            _disposed = true;
            try { Cancel(); } finally { if (_ownsAssets && _assets != null) { _assets.Dispose(); } }
        }
        private static FeatureValidationResult<PlayerThemeMedia> Fail(string code)
        {
            return FeatureValidationResult<PlayerThemeMedia>.Failure(new FeatureDiagnostic(code, "player.theme"));
        }
    }
}
