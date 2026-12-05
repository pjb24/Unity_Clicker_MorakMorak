using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    public sealed class VersionedUnityThemeAssetResolver : IThemeAssetResolver
    {
        private readonly UnityThemeAssetResolver _legacy;
        private readonly ThemeAssetCatalogV2[] _catalogs;
        private readonly IReadOnlyDictionary<string, ThemeAssetCatalogSnapshot> _descriptors;
        private readonly UnityEngine.Shader[] _hostShaders;
        public VersionedUnityThemeAssetResolver(ThemeAssetCatalog[] legacy, ThemeAssetCatalogV2[] catalogs,
            IReadOnlyDictionary<string, ThemeAssetCatalogSnapshot> descriptors, UnityEngine.Shader[] hostShaders = null)
        {
            // A v2-only supply has no legacy catalogs; keep the legacy resolver's own input contract strict.
            _legacy = new UnityThemeAssetResolver(legacy ?? new ThemeAssetCatalog[0]); _catalogs = catalogs == null ? new ThemeAssetCatalogV2[0] : (ThemeAssetCatalogV2[])catalogs.Clone();
            var copied = new Dictionary<string, ThemeAssetCatalogSnapshot>(StringComparer.Ordinal);
            if (descriptors != null) { foreach (var item in descriptors) { copied.Add(item.Key, item.Value); } }
            _descriptors = copied; _hostShaders = hostShaders == null ? new UnityEngine.Shader[0] : (UnityEngine.Shader[])hostShaders.Clone();
        }
        public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
        {
            if (theme == null) { return Fail("MissingThemeDefinition"); }
            if (theme.Schema == 1) { return _legacy.Prepare(theme); }
            if (theme.Schema != 2) { return Fail("UnsupportedThemeSchema"); }
            ThemeAssetCatalogSnapshot descriptor;
            if (_descriptors == null || !_descriptors.TryGetValue(theme.ThemeId, out descriptor))
            {
                return theme.AssetReferences.Count == 0 ? FeatureValidationResult<IPreparedThemeAssets>.Success(new PreparedUnityThemeAssets(theme, null, new Dictionary<string, UnityEngine.Object>())) : Fail("MissingUnityThemeCatalog");
            }
            if (descriptor.ThemeId != theme.ThemeId) { return Fail("ThemeAssetOwnerMismatch"); }
            if (descriptor.ThemeRevision != theme.Revision) { return Fail("ThemeAssetRevisionMismatch"); }
            if (_catalogs.Length > PresentationDataLimits.MaximumEntries) { return Fail("ThemeCatalogBudgetExceeded"); }
            ThemeAssetCatalogV2 found = null;
            foreach (var candidate in _catalogs)
            {
                if (candidate == null) { return Fail("InvalidUnityThemeCatalog"); }
                if (candidate.IsValidatedFor(descriptor)) { if (found != null) { return Fail("DuplicateUnityThemeCatalog"); } found = candidate; }
            }
            if (found == null) { return Fail("UnvalidatedUnityThemeCatalog"); }
            var bindings = found.CopyBindings();
            if (bindings == null || bindings.Length > ThemeV2Limits.Entries + ThemeV2Limits.TotalDependencies) { return Fail("ThemeCatalogBudgetExceeded"); }
            var objects = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            foreach (var binding in bindings)
            {
                if (binding == null || binding.Asset == null || objects.ContainsKey(binding.Identity)) { return Fail("InvalidUnityThemeCatalog"); }
                objects.Add(binding.Identity, binding.Asset);
            }
            var required = new HashSet<string>(StringComparer.Ordinal);
            var keys = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            var kinds = new Dictionary<string, ThemeRoleKind>(StringComparer.Ordinal);
            foreach (var entry in descriptor.Entries)
            {
                if (!CheckReference(entry.Asset, objects, required)) { return Fail("UnityThemeAssetTypeMismatch"); }
                foreach (var dependency in entry.Dependencies) { if (!CheckReference(dependency, objects, required)) { return Fail("UnityThemeAssetTypeMismatch"); } }
                UnityEngine.Object asset = objects[entry.Asset.Identity];
                if (entry.Kind == ThemeRoleKind.ObjectPrefab || entry.Kind == ThemeRoleKind.EffectPrefab)
                {
                    var error = ThemePrefabRules.Check(asset as UnityEngine.GameObject, _hostShaders);
                    if (error != null) { return FeatureValidationResult<IPreparedThemeAssets>.Failure(error); }
                }
                keys.Add(entry.Key, asset);
                kinds.Add(entry.Key, entry.Kind);
            }
            if (required.Count != objects.Count) { return Fail("UnexpectedThemeAssetBinding"); }
            var roles = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            foreach (var role in theme.AssetReferences)
            {
                UnityEngine.Object asset;
                if (!keys.TryGetValue(role.Value, out asset)) { return Fail("MissingUnityThemeAsset"); }
                if (kinds[role.Value] != role.Kind) { return Fail("UnityThemeAssetTypeMismatch"); }
                roles.Add(role.Key, asset);
            }
            // Include dependency liveness as well as top-level roles, without exposing dependency names as roles.
            return FeatureValidationResult<IPreparedThemeAssets>.Success(new PreparedUnityThemeAssets(theme, found, roles, descriptor,
                () => found != null && found.IsValidatedFor(descriptor) && AllAlive(objects)));
        }
        private static bool AllAlive(Dictionary<string, UnityEngine.Object> objects)
        { foreach (var asset in objects.Values) { if (asset == null) { return false; } } return true; }
        private static bool CheckReference(ThemeAssetCatalogSnapshot.Reference reference, Dictionary<string, UnityEngine.Object> objects, HashSet<string> required)
        {
            UnityEngine.Object asset; required.Add(reference.Identity);
            return objects.TryGetValue(reference.Identity, out asset) && asset != null && asset.GetType().FullName == reference.TypeName;
        }
        private static FeatureValidationResult<IPreparedThemeAssets> Fail(string code)
        { return FeatureValidationResult<IPreparedThemeAssets>.Failure(new FeatureDiagnostic(code, "theme.assets")); }
    }
}
