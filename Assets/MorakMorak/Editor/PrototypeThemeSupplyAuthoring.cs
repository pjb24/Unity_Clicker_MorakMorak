using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MorakMorak.Editor
{
    // Explicit Editor action only. Reads imported non-Scene assets; no import callback, visual creation or Scene operations.
    public static class PrototypeThemeSupplyAuthoring
    {
        public const string SupplyRoot = "Assets/MorakMorak/Art/ThemeMediaV2/";
        internal const string DefaultHostShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader";
        internal const string DefaultEffectShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader";
        private const string NativeRoot = "Assets/MorakMorak/Art/ThemePresentation/";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        [Serializable] private sealed class ReferenceRow { public string guid, fileId, typeName, sha256; }
        [Serializable] private sealed class EntryRow { public string key, kind; public ReferenceRow reference; public ReferenceRow[] dependencies; }
        [Serializable] private sealed class EffectRow { public string key = "success-effect", space = "anchor-local"; public int durationMs = 700, maxConcurrent = 4; }
        [Serializable] private sealed class CatalogRow { public int catalogSchema = 2, themeRevision; public string themeId; public EntryRow[] entries; public EffectRow[] effectSettings = { new EffectRow() }; }
        public sealed class Plan : IDisposable
        {
            public string ThemePath { get; internal set; }
            public string CatalogPath { get; internal set; }
            public string TypedPath { get; internal set; }
            public string ThemeJson { get; internal set; }
            public string CatalogJson { get; internal set; }
            public ThemeDefinitionSnapshot Theme { get; internal set; }
            public ThemeAssetCatalogSnapshot Descriptor { get; internal set; }
            public Shader[] Shaders { get; internal set; }
            public ThemeAssetCatalogV2 Catalog { get; internal set; }
            internal TextAsset ThemeText, DescriptorText;
            public void Dispose()
            {
                if (Catalog != null) { Object.DestroyImmediate(Catalog); }
                if (ThemeText != null) { Object.DestroyImmediate(ThemeText); }
                if (DescriptorText != null) { Object.DestroyImmediate(DescriptorText); }
            }
        }
        public static Shader[] HostShaders()
        {
            return new[] {
                Required<Shader>(DefaultHostShaderPath), Required<Shader>(DefaultEffectShaderPath) };
        }
        // Builds/validates entirely in memory. All fileIDs come from AssetDatabase, never conventions or guessed constants.
        public static Plan Prepare(string variant)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("LiveThemeApplyNotSupported"); }
            if (variant != "Warm" && variant != "Cool") { throw new ArgumentException("Unknown prototype variant"); }
            var plan = new Plan();
            try
            {
                string id = variant == "Warm" ? "theme-0001" : "theme-0002", lower = variant.ToLowerInvariant();
                plan.ThemePath = SupplyRoot + id + ".json"; plan.CatalogPath = SupplyRoot + lower + "-catalog-v2.json"; plan.TypedPath = SupplyRoot + lower + "-catalog-v2.asset";
                var codec = new PresentationDataCodec();
                var raw = (IDictionary<string, object>)Value(codec.Parse(PresentationDocumentKind.Theme, Read(plan.ThemePath)));
                if ((string)raw["themeId"] != id) { throw new InvalidOperationException("Theme identity mismatch"); }
                raw["themeSchema"] = 2; raw["themeRevision"] = Math.Max(4, Convert.ToInt32(raw["themeRevision"], CultureInfo.InvariantCulture));
                var roles = new List<object>(); var extension = new HashSet<string> { "tap-surface", "scene-decoration", "tap-success-effect", "purchase-success-effect" };
                foreach (var item in (object[])raw["roles"]) { if (!extension.Contains((string)((IDictionary<string, object>)item)["key"])) { roles.Add(item); } }
                roles.Add(Role("tap-surface", "ui-template", "tap-decoration")); roles.Add(Role("scene-decoration", "object-prefab", "scene-object"));
                roles.Add(Role("tap-success-effect", "effect-prefab", "success-effect")); roles.Add(Role("purchase-success-effect", "effect-prefab", "success-effect")); raw["roles"] = roles.ToArray();
                var profile = Value(new ConfigurationJsonCodec().Parse(Read("Assets/MorakMorak/Policies/IdentifierProfile.json")));
                plan.Theme = Value(new ThemeDefinitionValidator(Value(FeatureCatalog.FromIdentifierProfile(profile))).Validate(raw));
                plan.ThemeJson = Value(codec.EncodeTheme(plan.Theme, true)); plan.Shaders = HostShaders();
                var trusted = new HashSet<string>(Value(ThemeCatalogV2Validation.HostShaderDependencyPaths(plan.Shaders)), StringComparer.Ordinal);
                var entries = new List<EntryRow>();
                foreach (var role in plan.Theme.AssetReferences)
                {
                    string source;
                    switch (role.Kind)
                    {
                        case ThemeRoleKind.Sprite: source = "Assets/MorakMorak/Art/ThemeMedia/" + (variant == "Warm" ? "warm-star.png" : "cool-medal.png"); break;
                        case ThemeRoleKind.Audio: source = "Assets/MorakMorak/Art/ThemeMedia/" + lower + "-click.ogg"; break;
                        case ThemeRoleKind.UiTemplate: source = "Assets/MorakMorak/UI/Themes/" + variant + "TapDecoration.uxml"; break;
                        case ThemeRoleKind.ObjectPrefab: source = NativeRoot + variant + "Decoration.prefab"; break;
                        case ThemeRoleKind.EffectPrefab: source = NativeRoot + variant + "SuccessEffect.prefab"; break;
                        default: throw new InvalidOperationException("Unsupported prototype role");
                    }
                    // Tap/purchase share one catalog entry and physical budget.
                    if (entries.Exists(item => item.key == role.Value)) { continue; }
                    Object primary = role.Kind == ThemeRoleKind.Sprite ? Required<Sprite>(source) : AssetDatabase.LoadMainAssetAtPath(source);
                    if (primary == null || primary.GetType().FullName != ThemeAssetCatalogValidator.TypeName(role.Kind)) { throw new InvalidOperationException("Unexpected imported asset type: " + source); }
                    var dependencies = new SortedDictionary<string, ReferenceRow>(StringComparer.Ordinal);
                    foreach (string path in AssetDatabase.GetDependencies(source, true))
                    {
                        if (Builtin(path) || trusted.Contains(path)) { continue; }
                        if (path == source)
                        {
                            if (role.Kind == ThemeRoleKind.Sprite) { Add(dependencies, Required<Texture2D>(path)); }
                            continue;
                        }
                        Object dependency = AssetDatabase.LoadMainAssetAtPath(path);
                        if (dependency == null) { throw new InvalidOperationException("Missing dependency: " + path); }
                        Add(dependencies, dependency);
                        if (role.Kind == ThemeRoleKind.ObjectPrefab && dependency is Texture2D)
                        { var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path); if (sprite != null) { Add(dependencies, sprite); } }
                    }
                    entries.Add(new EntryRow { key = role.Value, kind = Kind(role.Kind), reference = Reference(primary), dependencies = new List<ReferenceRow>(dependencies.Values).ToArray() });
                }
                entries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
                plan.CatalogJson = JsonUtility.ToJson(new CatalogRow { themeId = id, themeRevision = plan.Theme.Revision, entries = entries.ToArray() }, true) + "\n";
                plan.DescriptorText = new TextAsset(plan.CatalogJson); plan.ThemeText = new TextAsset(plan.ThemeJson); plan.Catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>();
                plan.Catalog.Configure(plan.DescriptorText, new ThemeAssetCatalogV2.Binding[0]);
                plan.Descriptor = Value(ThemeCatalogV2Validation.ValidateAndSeal(plan.Catalog, plan.ThemeText, plan.Shaders));
                return plan;
            }
            catch { plan.Dispose(); throw; }
        }
        [MenuItem("MorakMorak/Presentation/Prepare Prototype v2 Supply")]
        public static void Apply()
        {
            // Preflight both variants before touching persistent content. Existing v1 sources are never targets.
            using (var warm = Prepare("Warm"))
            using (var cool = Prepare("Cool"))
            {
                var plans = new[] { warm, cool }; var backups = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                foreach (var plan in plans)
                {
                    var catalog = Required<ThemeAssetCatalogV2>(plan.TypedPath);
                    if (EditorUtility.IsDirty(catalog)) { throw new InvalidOperationException("Save or revert pending catalog edits before preparing supply: " + plan.TypedPath); }
                    foreach (string path in new[] { plan.ThemePath, plan.CatalogPath, plan.TypedPath }) { backups.Add(path, File.ReadAllBytes(ThemeCatalogV2Validation.PhysicalPath(path))); }
                }
                try
                {
                    foreach (var plan in plans)
                    {
                        File.WriteAllText(ThemeCatalogV2Validation.PhysicalPath(plan.ThemePath), plan.ThemeJson, Utf8);
                        File.WriteAllText(ThemeCatalogV2Validation.PhysicalPath(plan.CatalogPath), plan.CatalogJson, Utf8);
                        AssetDatabase.ImportAsset(plan.ThemePath, ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(plan.CatalogPath, ImportAssetOptions.ForceUpdate);
                    }
                    // All source imports finish first; their postprocessor may invalidate previous proofs.
                    foreach (var plan in plans)
                    {
                        var catalog = Required<ThemeAssetCatalogV2>(plan.TypedPath);
                        catalog.Configure(Required<TextAsset>(plan.CatalogPath), new ThemeAssetCatalogV2.Binding[0]);
                        Value(ThemeCatalogV2Validation.ValidateAndSeal(catalog, Required<TextAsset>(plan.ThemePath), plan.Shaders));
                        AssetDatabase.SaveAssetIfDirty(catalog);
                    }
                }
                catch
                {
                    foreach (var item in backups) { File.WriteAllBytes(ThemeCatalogV2Validation.PhysicalPath(item.Key), item.Value); }
                    foreach (var item in backups) { AssetDatabase.ImportAsset(item.Key, ImportAssetOptions.ForceUpdate); }
                    throw;
                }
                Debug.Log("[PrototypeThemeSupplyAuthoring] Warm/Cool v2 supply prepared and sealed. Roles=11 Entries=5 Effect=700ms/4/anchor-local. No Scene changes.");
            }
        }
        [MenuItem("MorakMorak/Presentation/Prepare Prototype v2 Supply", true)]
        private static bool CanApply() { return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling; }
        private static bool Builtin(string path) { return path == "Resources/unity_builtin_extra" || path == "Library/unity default resources"; }
        private static string Read(string path) { return File.ReadAllText(ThemeCatalogV2Validation.PhysicalPath(path), Utf8); }
        private static T Required<T>(string path) where T : Object
        { var value = AssetDatabase.LoadAssetAtPath<T>(path); if (value == null) { throw new InvalidOperationException("Import required asset: " + path); } return value; }
        private static T Value<T>(FeatureValidationResult<T> result) where T : class
        { if (!result.IsValid) { throw new InvalidOperationException(result.Error.Code + " " + result.Error.Field + " " + result.Error.Details); } return result.Value; }
        private static Dictionary<string, object> Role(string key, string kind, string value)
        { return new Dictionary<string, object> { { "key", key }, { "kind", kind }, { "value", value } }; }
        private static string Kind(ThemeRoleKind kind)
        { switch (kind) { case ThemeRoleKind.Sprite: return "sprite"; case ThemeRoleKind.Audio: return "audio"; case ThemeRoleKind.UiTemplate: return "ui-template"; case ThemeRoleKind.ObjectPrefab: return "object-prefab"; default: return "effect-prefab"; } }
        private static void Add(IDictionary<string, ReferenceRow> dependencies, Object asset)
        { var value = Reference(asset); dependencies[value.guid + ":" + value.fileId] = value; }
        private static ReferenceRow Reference(Object asset)
        {
            string guid; long fileId;
            if (asset == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out guid, out fileId) || fileId == 0) { throw new InvalidOperationException("Missing imported asset identity"); }
            string path = ThemeCatalogV2Validation.PhysicalPath(AssetDatabase.GetAssetPath(asset)); string hash;
            using (var file = File.OpenRead(path)) using (var sha = SHA256.Create()) { hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }
            return new ReferenceRow { guid = guid, fileId = fileId.ToString(CultureInfo.InvariantCulture), typeName = asset.GetType().FullName, sha256 = hash };
        }
    }
}
