using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MorakMorak.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Reuse one preparer per view owner. Returned candidates own their resources independently.
    public sealed class PlayerPresentationPreparer : IDisposable
    {
        private sealed class Marker { }
        private readonly ConditionalWeakTable<object, Marker> _seen = new ConditionalWeakTable<object, Marker>();
        private long _lastGeneration;
        private bool _busy;
        public bool IsClosed { get; private set; }
        public FeatureDiagnostic CleanupError { get; private set; }
        public FeatureValidationResult<PreparedPlayerPresentation> Prepare(PlayerThemeSource source, PlayerPresentationBindings bindings,
            VisualElement root, GameplayStamp execution, long generation, string[] automationIds, Shader[] shaders, IUnityPresentationFeedbackFactory audio = null)
        {
            if (IsClosed) { return Fail("PlayerPresentationPreparerClosed"); }
            if (_busy) { return Fail("PlayerPresentationPreparerBusy"); }
            if (source == null || bindings == null || execution == null || automationIds == null || shaders == null) { return Fail("InvalidPlayerPresentationInput"); }
            if (generation <= _lastGeneration) { return Fail("StalePlayerPresentationGeneration"); }
            if (!ValidExpected(source)) { return Fail("MissingThemeAssetProvenance"); }
            if (source.Theme != null && source.Resolver == null) { return Fail("MissingThemeAssetResolver"); }
            automationIds = (string[])automationIds.Clone(); shaders = (Shader[])shaders.Clone();
            _busy = true; _lastGeneration = generation;
            IPreparedThemeAssets owned = null; PlayerThemeMedia media = null;
            try
            {
                PreparedUnityThemeAssets assets = null;
                if (source.Theme != null)
                {
                    var prepared = source.Resolver.Prepare(source.Theme);
                    if (prepared == null) { return Fail("MissingThemeAssetResult"); }
                    if (!prepared.IsValid) { return FeatureValidationResult<PreparedPlayerPresentation>.Failure(prepared.Error); }
                    Marker marker;
                    if (_seen.TryGetValue(prepared.Value, out marker)) { return Fail("PlayerPresentationAssetLeaseReuseNotAllowed"); }
                    _seen.Add(prepared.Value, new Marker()); owned = prepared.Value;
                    assets = owned as PreparedUnityThemeAssets;
                    if (assets == null || !assets.IsValid) { return Fail("MissingUnityPresentationAssets"); }
                    if (assets.ThemeId != source.Theme.ThemeId || assets.ThemeRevision != source.Theme.Revision
                        || source.ExpectedCatalog != null && (assets.Catalog == null || assets.Catalog.Fingerprint != source.ExpectedCatalog.Fingerprint
                            || assets.Catalog.ThemeId != source.Theme.ThemeId || assets.Catalog.ThemeRevision != source.Theme.Revision)) { return Fail("ThemeAssetIdentityMismatch"); }
                }
                if (IsClosed) { return Fail("PlayerPresentationPreparerClosed"); }
                var resolved = bindings.Resolve(source.Theme, assets, root, execution, automationIds, shaders);
                if (!resolved.IsValid) { return FeatureValidationResult<PreparedPlayerPresentation>.Failure(resolved.Error); }
                var preparedMedia = PlayerThemeMedia.PrepareBorrowed(source.Theme, assets, audio, execution);
                if (!preparedMedia.IsValid) { return FeatureValidationResult<PreparedPlayerPresentation>.Failure(preparedMedia.Error); } media = preparedMedia.Value;
                var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>(StringComparer.Ordinal);
                if (source.Theme != null)
                {
                    foreach (string name in new[] { "tap-success-effect", "purchase-success-effect" })
                    {
                        ThemeRoleValue role; if (!source.Theme.Roles.TryGetValue(name, out role)) { continue; }
                        foreach (var setting in assets.Catalog.Effects) { if (setting.Key == role.Value) { settings.Add(name, setting); break; } }
                    }
                }
                if (IsClosed || assets != null && !assets.IsValid) { return Fail("PlayerPresentationPreparationCancelled"); }
                var candidate = new PreparedPlayerPresentation(source.Theme, execution, generation, assets, media, resolved.Value, automationIds, settings);
                owned = null; media = null;
                return FeatureValidationResult<PreparedPlayerPresentation>.Success(candidate);
            }
            catch (Exception error) { return FeatureValidationResult<PreparedPlayerPresentation>.Failure(new FeatureDiagnostic("PlayerPresentationPreparationFailed", "player.presentation", details: error.GetType().Name)); }
            finally
            {
                Release(media); Release(owned); _busy = false;
            }
        }
        private static bool ValidExpected(PlayerThemeSource source)
        {
            var theme = source.Theme; var catalog = source.ExpectedCatalog;
            if (theme == null) { return catalog == null; }
            if (theme.Schema != 1 && theme.Schema != 2) { return false; }
            if (catalog != null && (theme.Schema != 2 || catalog.ThemeId != theme.ThemeId || catalog.ThemeRevision != theme.Revision
                || string.IsNullOrWhiteSpace(catalog.Fingerprint))) { return false; }
            return theme.Schema != 2 || theme.AssetReferences.Count == 0 || catalog != null;
        }
        private void Release(IDisposable owned)
        {
            if (owned == null) { return; }
            try { owned.Dispose(); } catch (Exception error) { CleanupError = new FeatureDiagnostic("PlayerPresentationCleanupFailed", "player.presentation", details: error.GetType().Name); }
        }
        // Closing the factory cancels in-flight preparation, not candidates already transferred to the caller.
        public void Dispose() { IsClosed = true; }
        private static FeatureValidationResult<PreparedPlayerPresentation> Fail(string code)
        { return FeatureValidationResult<PreparedPlayerPresentation>.Failure(new FeatureDiagnostic(code, "player.presentation")); }
    }
}
