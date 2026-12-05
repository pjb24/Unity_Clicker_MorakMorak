using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    // Validates persistent non-Scene assets only. Never creates/clones a visual tree or prefab instance.
    public static class ThemeCatalogV2Validation
    {
        public static FeatureValidationResult<ThemeAssetCatalogSnapshot> ValidateAndSeal(ThemeAssetCatalogV2 catalog, TextAsset themeFile, Shader[] hostShaders = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return Fail("LiveThemeApplyNotSupported"); }
            if (catalog == null || themeFile == null || catalog.Descriptor == null) { return Fail("MissingThemeAsset"); }
            try
            {
                var data = new PresentationDataCodec();
                string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
                var profile = new ConfigurationJsonCodec().Parse(File.ReadAllText(Path.Combine(project, "Assets/MorakMorak/Policies/IdentifierProfile.json")));
                if (!profile.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(profile.Error); }
                var features = FeatureCatalog.FromIdentifierProfile(profile.Value);
                if (!features.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(features.Error); }
                var input = data.Parse(PresentationDocumentKind.Theme, themeFile.text);
                if (!input.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(input.Error); }
                var theme = new ThemeDefinitionValidator(features.Value).Validate(input.Value);
                if (!theme.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(theme.Error); }
                var raw = data.Parse(PresentationDocumentKind.ThemeAssets, catalog.Descriptor.text);
                if (!raw.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(raw.Error); }
                var descriptor = new ThemeAssetCatalogValidator().Validate(raw.Value, theme.Value);
                if (!descriptor.IsValid) { return descriptor; }
                var references = new Dictionary<string, ThemeAssetCatalogSnapshot.Reference>(StringComparer.Ordinal);
                foreach (var entry in descriptor.Value.Entries)
                {
                    references[entry.Asset.Identity] = entry.Asset;
                    foreach (var dependency in entry.Dependencies) { references[dependency.Identity] = dependency; }
                }
                var bindings = new List<ThemeAssetCatalogV2.Binding>(); var assets = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
                long totalBytes = 0; var files = new HashSet<string>(StringComparer.Ordinal);
                foreach (var reference in references.Values)
                {
                    string path = AssetDatabase.GUIDToAssetPath(reference.Guid);
                    if (!AllowedPath(path)) { return Fail("InvalidThemeAssetReference"); }
                    string physical = PhysicalPath(path);
                    if (new FileInfo(physical).Length > PresentationDataLimits.MaximumAssetBytes || Hash(physical) != reference.Sha256) { return Fail("ThemeAssetSourceHashMismatch"); }
                    if (files.Add(path)) { totalBytes += new FileInfo(physical).Length; }
                    if (totalBytes > PresentationDataLimits.MaximumPackageBytes) { return Fail("PresentationPayloadBudgetExceeded"); }
                    UnityEngine.Object found = null;
                    foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        string guid; long id;
                        if (asset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out guid, out id) && guid == reference.Guid && id.ToString(CultureInfo.InvariantCulture) == reference.FileId) { found = asset; break; }
                    }
                    if (found == null || found.GetType().FullName != reference.TypeName) { return Fail("UnityThemeAssetTypeMismatch"); }
                    assets.Add(reference.Identity, found); bindings.Add(new ThemeAssetCatalogV2.Binding(reference.Guid, reference.FileId, found));
                }
                var trusted = HostShaderDependencyPaths(hostShaders);
                if (!trusted.IsValid) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(trusted.Error); }
                var hostDependencies = new HashSet<string>(trusted.Value, StringComparer.Ordinal);
                foreach (var entry in descriptor.Value.Entries)
                {
                    string primary = AssetDatabase.GetAssetPath(assets[entry.Asset.Identity]);
                    var paths = new HashSet<string>(StringComparer.Ordinal) { primary };
                    foreach (var dependency in entry.Dependencies) { paths.Add(AssetDatabase.GetAssetPath(assets[dependency.Identity])); }
                    foreach (string dependency in AssetDatabase.GetDependencies(primary, true))
                    {
                        if (Builtin(dependency) || hostDependencies.Contains(dependency)) { continue; }
                        if (!AllowedPath(dependency) || !paths.Contains(dependency)) { return Fail("IncompleteThemeAssetDependencies"); }
                    }
                    if (entry.Kind == ThemeRoleKind.UiTemplate)
                    {
                        FeatureDiagnostic error = CheckUi(primary, paths);
                        if (error != null) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(error); }
                    }
                    if (entry.Kind == ThemeRoleKind.ObjectPrefab || entry.Kind == ThemeRoleKind.EffectPrefab)
                    {
                        var error = ThemePrefabRules.Check(assets[entry.Asset.Identity] as GameObject, hostShaders);
                        if (error != null) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(error); }
                    }
                }
                Undo.RecordObject(catalog, "Validate v2 theme catalog");
                catalog.Configure(catalog.Descriptor, bindings.ToArray()); catalog.RecordEditorValidation(descriptor.Value.Fingerprint); EditorUtility.SetDirty(catalog);
                return descriptor;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is XmlException || error is ArgumentException)
            { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(new FeatureDiagnostic("ThemeAssetInspectionFailed", "catalog", details: error.Message)); }
        }
        private static bool Builtin(string path) { return path == "Resources/unity_builtin_extra" || path == "Library/unity default resources"; }
        // Host-owned shader code is not theme payload. Only explicit URP/Core shaders and their package closure qualify.
        public static FeatureValidationResult<string[]> HostShaderDependencyPaths(Shader[] shaders)
        {
            var paths = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var shader in shaders ?? new Shader[0])
            {
                if (shader == null) { return ShaderFailure(); }
                string path = AssetDatabase.GetAssetPath(shader);
                if (Builtin(path)) { paths.Add(path); continue; }
                foreach (string dependency in AssetDatabase.GetDependencies(path, true))
                {
                    if (Builtin(dependency)) { paths.Add(dependency); continue; }
                    var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(dependency);
                    if (package == null || package.name != "com.unity.render-pipelines.universal" && package.name != "com.unity.render-pipelines.core") { return ShaderFailure(); }
                    paths.Add(dependency);
                }
                if (!paths.Contains(path)) { return ShaderFailure(); }
            }
            // URP import adds this hidden version subasset to materials. It is importer metadata, not theme code.
            const string versionScript = "Packages/com.unity.render-pipelines.universal/Editor/AssetVersion.cs";
            bool urp = false;
            foreach (string path in paths) { if (path.StartsWith("Packages/com.unity.render-pipelines.universal/", StringComparison.Ordinal)) { urp = true; break; } }
            if (urp && AssetDatabase.AssetPathToGUID(versionScript) == "d0353a89b1f911e48b9e16bdc9f2e058")
            { paths.Add(versionScript); }
            return FeatureValidationResult<string[]>.Success(new List<string>(paths).ToArray());
        }
        private static FeatureValidationResult<string[]> ShaderFailure()
        { return FeatureValidationResult<string[]>.Failure(new FeatureDiagnostic("UnsupportedThemeShader", "catalog")); }
        private static bool AllowedPath(string path)
        { return !string.IsNullOrEmpty(path) && (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal)) && !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".unity.meta", StringComparison.OrdinalIgnoreCase); }
        public static string PhysicalPath(string path)
        {
            if (!AllowedPath(path)) { throw new ArgumentException("Only non-Scene asset files are allowed."); }
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            return package == null ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), path)) : Path.Combine(package.resolvedPath, path.Substring(package.assetPath.Length).TrimStart('/'));
        }
        private static string Hash(string path)
        { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) { return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); } }
        public static FeatureDiagnostic CheckUi(string assetPath, HashSet<string> declared)
        {
            string physical = PhysicalPath(assetPath);
            if (new FileInfo(physical).Length > ThemeV2Limits.UiSourceBytes) { return Error("ThemeUiBudgetExceeded"); }
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = ThemeV2Limits.UiSourceBytes };
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(physical, settings)) { document.Load(reader); }
            var root = document.DocumentElement;
            if (root == null || root.LocalName != "UXML" || root.NamespaceURI != "UnityEngine.UIElements") { return Error("MissingThemeDecorationRoot"); }
            XmlElement visual = null; int styles = 0;
            foreach (XmlNode child in root.ChildNodes)
            {
                var element = child as XmlElement; if (element == null) { continue; }
                if (element.LocalName == "Style")
                {
                    if (++styles > ThemeV2Limits.StyleSheets || element.Attributes.Count != 1 || !element.HasAttribute("src")) { return Error("ThemeUiBudgetExceeded"); }
                    string stylePath = ResolveSource(assetPath, element.GetAttribute("src"));
                    if (!declared.Contains(stylePath)) { return Error("IncompleteThemeAssetDependencies"); }
                    var styleError = CheckStyle(stylePath, declared); if (styleError != null) { return styleError; }
                }
                else { if (visual != null) { return Error("MissingThemeDecorationRoot"); } visual = element; }
            }
            if (visual == null || visual.LocalName != "VisualElement" || visual.GetAttribute("name") != "theme-decoration-root" || Array.IndexOf(visual.GetAttribute("class").Split(' '), "theme-decoration") < 0) { return Error("MissingThemeDecorationRoot"); }
            var names = new HashSet<string>(StringComparer.Ordinal); int nodes = 0;
            return CheckElement(visual, 1, names, ref nodes);
        }
        private static FeatureDiagnostic CheckElement(XmlElement element, int depth, HashSet<string> names, ref int nodes)
        {
            if (++nodes > ThemeV2Limits.UiNodes || depth > ThemeV2Limits.UiDepth) { return Error("ThemeUiBudgetExceeded"); }
            if (element.NamespaceURI != "UnityEngine.UIElements" || element.LocalName != "VisualElement" && element.LocalName != "Label" && element.LocalName != "Image") { return Error("UnsupportedThemeUiElement"); }
            foreach (XmlAttribute attribute in element.Attributes)
            {
                bool basic = attribute.Name == "name" || attribute.Name == "class" || attribute.Name == "picking-mode";
                bool label = element.LocalName == "Label" && (attribute.Name == "text" || attribute.Name == "enable-rich-text" && attribute.Value.Equals("false", StringComparison.OrdinalIgnoreCase));
                if (!basic && !label) { return Error("UnsupportedThemeUiAttribute"); }
            }
            string name = element.GetAttribute("name");
            if (name.StartsWith("player-", StringComparison.Ordinal) || name.Length > 0 && !names.Add(name)) { return Error("ThemeBindingTypeMismatch"); }
            if (name == "theme-action-icon" && element.LocalName != "Image" || (name == "theme-action-label" || name == "theme-content-name" || name == "theme-owned-text" || name == "theme-price-text" || name == "theme-production-text" || name == "theme-reason-text") && element.LocalName != "Label") { return Error("ThemeBindingTypeMismatch"); }
            if (element.LocalName == "Label" && !element.GetAttribute("enable-rich-text").Equals("false", StringComparison.OrdinalIgnoreCase)) { return Error("UnsupportedThemeUiAttribute"); }
            if (element.LocalName == "Label" && element.GetAttribute("text").Length > 256) { return Error("InvalidThemeText"); }
            foreach (XmlNode child in element.ChildNodes)
            { var next = child as XmlElement; if (next != null) { var error = CheckElement(next, depth + 1, names, ref nodes); if (error != null) { return error; } } }
            return null;
        }
        private static FeatureDiagnostic CheckStyle(string path, HashSet<string> declared)
        {
            string physical = PhysicalPath(path);
            if (new FileInfo(physical).Length > ThemeV2Limits.UiSourceBytes) { return Error("ThemeUiBudgetExceeded"); }
            string text = Regex.Replace(File.ReadAllText(physical), @"/\*.*?\*/", "", RegexOptions.Singleline);
            if (text.Contains("@") || text.Contains("player-") || text.Contains(":root")) { return Error("UnscopedThemeStyle"); }
            var rules = Regex.Matches(text, @"([^{}]+)\{([^{}]*)\}"); int consumed = 0;
            foreach (Match rule in rules)
            {
                if (!string.IsNullOrWhiteSpace(text.Substring(consumed, rule.Index - consumed))) { return Error("InvalidThemeStyle"); }
                consumed = rule.Index + rule.Length;
                foreach (string selector in rule.Groups[1].Value.Split(','))
                { if (!Regex.IsMatch(selector.Trim(), @"\A\.theme-decoration($|[\s.:#>])") || selector.Contains("+") || selector.Contains("~")) { return Error("UnscopedThemeStyle"); } }
                foreach (Match url in Regex.Matches(rule.Groups[2].Value, @"url\(([^)]*)\)"))
                { if (!declared.Contains(ResolveSource(path, url.Groups[1].Value.Trim().Trim('\'', '"')))) { return Error("IncompleteThemeAssetDependencies"); } }
                foreach (string declaration in rule.Groups[2].Value.Split(';'))
                {
                    if (string.IsNullOrWhiteSpace(declaration)) { continue; }
                    int colon = declaration.IndexOf(':'); if (colon <= 0) { return Error("InvalidThemeStyle"); }
                    string property = declaration.Substring(0, colon).Trim(), value = declaration.Substring(colon + 1).Trim();
                    if (!Regex.IsMatch(property, @"\A(color|background-(color|image|position|size|repeat)|font-size|-unity-font-style|-unity-text-align|white-space|opacity|border-(left|right|top|bottom)-(color|width)|border-(top|bottom)-(left|right)-radius|margin(-left|-right|-top|-bottom)?|padding(-left|-right|-top|-bottom)?|width|height|min-width|min-height|max-width|max-height|position|left|right|top|bottom|flex-direction|justify-content|align-items|align-self|flex-grow|flex-shrink|flex-basis|display|visibility|overflow)\z")) { return Error("UnsupportedThemeStyleProperty"); }
                    string numeric = Regex.Replace(Regex.Replace(value, @"url\([^)]*\)", ""), @"#[A-Fa-f0-9]{3,8}", "");
                    if (Regex.IsMatch(numeric, @"(?i)NaN|Infinity")) { return Error("ThemeUiBudgetExceeded"); }
                    foreach (Match token in Regex.Matches(numeric, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?"))
                    {
                        double number;
                        if (!double.TryParse(token.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) || Math.Abs(number) > 4096 || property == "opacity" && (number < 0 || number > 1) || property == "font-size" && (number < 1 || number > 128)) { return Error("ThemeUiBudgetExceeded"); }
                    }
                }
            }
            return string.IsNullOrWhiteSpace(text.Substring(consumed)) ? null : Error("InvalidThemeStyle");
        }
        private static string ResolveSource(string owner, string source)
        {
            source = Uri.UnescapeDataString(source.Split('?')[0].Split('#')[0]);
            if (source.StartsWith("project://database/", StringComparison.Ordinal)) { return source.Substring("project://database/".Length); }
            if (source.Contains(":") || source.StartsWith("/", StringComparison.Ordinal)) { throw new ArgumentException("Invalid theme resource URI."); }
            if (source.StartsWith("Assets/", StringComparison.Ordinal) || source.StartsWith("Packages/", StringComparison.Ordinal)) { return source; }
            string path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(PhysicalPath(owner)), source));
            string project = Path.GetFullPath(Path.GetDirectoryName(UnityEngine.Application.dataPath)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (path.StartsWith(project, StringComparison.OrdinalIgnoreCase)) { return path.Substring(project.Length).Replace('\\', '/'); }
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(owner);
            string packageRoot = package == null ? null : Path.GetFullPath(package.resolvedPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (packageRoot != null && path.StartsWith(packageRoot, StringComparison.OrdinalIgnoreCase)) { return package.assetPath + "/" + path.Substring(packageRoot.Length).Replace('\\', '/'); }
            throw new ArgumentException("Theme resource escaped its asset root.");
        }
        private static FeatureDiagnostic Error(string code) { return new FeatureDiagnostic(code, "theme.ui"); }
        private static FeatureValidationResult<ThemeAssetCatalogSnapshot> Fail(string code) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(new FeatureDiagnostic(code, "catalog")); }
    }
}
