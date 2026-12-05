using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    public static class PresentationPackageV2Exporter
    {
        private sealed class Supply : IPresentationPackageSource
        {
            internal readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public FeatureValidationResult<PresentationPackageFile> ReadManifest() { return Read("manifest.json"); }
            public FeatureValidationResult<PresentationPackageFile> Read(string path)
            { byte[] bytes; return Files.TryGetValue(path, out bytes) ? FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(bytes)) : FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic("MissingPresentationPayload", path)); }
        }
        // Explicit new-directory export. Existing originals, old packages and current-package pointer are untouched.
        public static FeatureValidationResult<string> Export(string seedRoot, string output, TextAsset themeFile, ThemeAssetCatalogV2 unityCatalog = null, Shader[] hostShaders = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return Fail("LiveThemeApplyNotSupported"); }
            if (themeFile == null || string.IsNullOrWhiteSpace(output)) { return Fail("MissingThemeDefinition"); }
            string staging = null;
            try
            {
                output = Path.GetFullPath(output);
                string project = Path.GetFullPath(Path.GetDirectoryName(UnityEngine.Application.dataPath)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!output.StartsWith(project, StringComparison.OrdinalIgnoreCase) || Directory.Exists(output) || File.Exists(output)) { return Fail("ThemeExportTargetExists"); }
                string legacyGenerated = Path.Combine(project, "Assets/MorakMorak/Generated") + Path.DirectorySeparatorChar;
                string legacyAuthoring = Path.Combine(project, "Assets/MorakMorak/Authoring") + Path.DirectorySeparatorChar;
                if (output.StartsWith(legacyGenerated, StringComparison.OrdinalIgnoreCase) || output.StartsWith(legacyAuthoring, StringComparison.OrdinalIgnoreCase)) { return Fail("ReservedPresentationOutput"); }
                var data = new PresentationDataCodec(); var seedSource = new PresentationPackageFileSource(seedRoot);
                var seed = new PresentationPackageLoader(data).Load(seedSource);
                if (!seed.IsValid) { return FeatureValidationResult<string>.Failure(seed.Error); }
                var rawTheme = data.Parse(PresentationDocumentKind.Theme, themeFile.text);
                if (!rawTheme.IsValid) { return FeatureValidationResult<string>.Failure(rawTheme.Error); }
                var theme = new ThemeDefinitionValidator(seed.Value.Catalog).Validate(rawTheme.Value);
                if (!theme.IsValid) { return FeatureValidationResult<string>.Failure(theme.Error); }
                if (theme.Value.Schema != 2) { return Fail("ExplicitThemeExportRequired"); }
                ThemeAssetCatalogSnapshot descriptor = null;
                if (unityCatalog != null)
                {
                    var validated = ThemeCatalogV2Validation.ValidateAndSeal(unityCatalog, themeFile, hostShaders);
                    if (!validated.IsValid) { return FeatureValidationResult<string>.Failure(validated.Error); }
                    descriptor = validated.Value;
                }
                if (theme.Value.AssetReferences.Count > 0 && descriptor == null) { return Fail("MissingThemeAssetProvenance"); }
                var entries = new List<PresentationPackageEntry>(); var supply = new Supply();
                foreach (var entry in seed.Value.Manifest.Entries)
                {
                    if (entry.Kind == PresentationDocumentKind.Theme && entry.Key == theme.Value.ThemeId || entry.Kind == PresentationDocumentKind.ThemeAssets && (entry.Key == theme.Value.ThemeId || entry.Key.StartsWith(theme.Value.ThemeId + "/", StringComparison.Ordinal))) { continue; }
                    var file = seedSource.Read(entry.PayloadPath);
                    if (!file.IsValid) { return FeatureValidationResult<string>.Failure(file.Error); }
                    byte[] bytes = file.Value.CopyBytes(); supply.Files.Add(entry.PayloadPath, bytes);
                    int schema = entry.DocumentSchema;
                    if (seed.Value.Manifest.Schema == 1 && entry.Kind != PresentationDocumentKind.ThemeAssets)
                    {
                        var parsed = data.Decode(entry.Kind, bytes);
                        if (!parsed.IsValid) { return FeatureValidationResult<string>.Failure(parsed.Error); }
                        string field = SchemaField(entry.Kind);
                        schema = Convert.ToInt32(((Dictionary<string, object>)parsed.Value)[field], CultureInfo.InvariantCulture);
                    }
                    entries.Add(new PresentationPackageEntry(entry.Kind, entry.Key, entry.SourcePath, entry.SourceSha256, entry.PayloadPath, entry.PayloadSha256, schema));
                }
                Add(supply, entries, data, PresentationDocumentKind.Theme, theme.Value.ThemeId, AssetDatabase.GetAssetPath(themeFile), "themes/" + theme.Value.ThemeId + ".json", 2);
                if (descriptor != null)
                {
                    Add(supply, entries, data, PresentationDocumentKind.ThemeAssets, theme.Value.ThemeId, AssetDatabase.GetAssetPath(unityCatalog.Descriptor), "catalogs/" + theme.Value.ThemeId + ".json", 2);
                    var guids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var entry in descriptor.Entries)
                    {
                        AddSource(entry.Asset, theme.Value.ThemeId, guids, supply, entries, data);
                        foreach (var dependency in entry.Dependencies) { AddSource(dependency, theme.Value.ThemeId, guids, supply, entries, data); }
                    }
                }
                supply.Files.Add("manifest.json", Encoding.UTF8.GetBytes(Manifest(entries, seed.Value.Manifest.Scope)));
                var checkedPackage = new PresentationPackageLoader(data).Load(supply);
                if (!checkedPackage.IsValid) { return FeatureValidationResult<string>.Failure(checkedPackage.Error); }
                string parent = Path.GetDirectoryName(output); Directory.CreateDirectory(parent);
                staging = output + ".stage-" + Guid.NewGuid().ToString("N"); Directory.CreateDirectory(staging);
                foreach (var file in supply.Files)
                {
                    string target = Path.Combine(staging, file.Key.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)); File.WriteAllBytes(target, file.Value);
                }
                var verified = new PresentationPackageLoader(data).Load(new PresentationPackageFileSource(staging));
                if (!verified.IsValid) { return FeatureValidationResult<string>.Failure(verified.Error); }
                Directory.Move(staging, output); staging = null;
                return FeatureValidationResult<string>.Success(output);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is InvalidCastException)
            { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ThemePackageExportFailed", "package", details: error.Message)); }
            finally { if (staging != null && Directory.Exists(staging) && Path.GetFullPath(staging).StartsWith(output + ".stage-", StringComparison.OrdinalIgnoreCase)) { Directory.Delete(staging, true); } }
        }
        private static void AddSource(ThemeAssetCatalogSnapshot.Reference reference, string themeId, HashSet<string> guids, Supply supply, List<PresentationPackageEntry> entries, PresentationDataCodec data)
        {
            if (!guids.Add(reference.Guid)) { return; }
            string source = AssetDatabase.GUIDToAssetPath(reference.Guid);
            Add(supply, entries, data, PresentationDocumentKind.ThemeAssets, themeId + "/source-" + reference.Guid, source, "sources/" + themeId + "/" + reference.Guid + ".bin", 1);
        }
        private static void Add(Supply supply, List<PresentationPackageEntry> entries, PresentationDataCodec data, PresentationDocumentKind kind, string key, string source, string target, int schema)
        {
            byte[] bytes = File.ReadAllBytes(ThemeCatalogV2Validation.PhysicalPath(source));
            string hash = data.Hash(bytes); supply.Files.Add(target, bytes); entries.Add(new PresentationPackageEntry(kind, key, source, hash, target, hash, schema));
        }
        private static string Manifest(List<PresentationPackageEntry> entries, string scope)
        {
            var text = new StringBuilder("{\"packageSchema\":2,\"scope\":").Append(Quote(scope)).Append(",\"entries\":["); bool first = true;
            foreach (var entry in entries)
            {
                if (!first) { text.Append(','); } first = false;
                text.Append("{\"kind\":").Append(Quote(Kind(entry.Kind))).Append(",\"key\":").Append(Quote(entry.Key)).Append(",\"sourcePath\":").Append(Quote(entry.SourcePath))
                    .Append(",\"sourceSha256\":").Append(Quote(entry.SourceSha256)).Append(",\"payloadPath\":").Append(Quote(entry.PayloadPath)).Append(",\"payloadSha256\":").Append(Quote(entry.PayloadSha256))
                    .Append(",\"documentSchema\":").Append(entry.DocumentSchema.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
            return text.Append("]}").ToString();
        }
        private static string Quote(string value)
        {
            var text = new StringBuilder("\"");
            foreach (char c in value) { if (c == '"' || c == '\\') { text.Append('\\').Append(c); } else if (c < 32) { text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); } else { text.Append(c); } }
            return text.Append('"').ToString();
        }
        private static string Kind(PresentationDocumentKind kind)
        { switch (kind) { case PresentationDocumentKind.IdentifierProfile: return "identifier-profile"; case PresentationDocumentKind.FeatureGraph: return "feature-graph"; case PresentationDocumentKind.Configuration: return "configuration"; case PresentationDocumentKind.Theme: return "theme"; case PresentationDocumentKind.Selection: return "selection"; default: return "theme-assets"; } }
        private static string SchemaField(PresentationDocumentKind kind)
        { switch (kind) { case PresentationDocumentKind.IdentifierProfile: return "identifierPolicySchema"; case PresentationDocumentKind.FeatureGraph: return "graphSchema"; case PresentationDocumentKind.Configuration: return "definitionSchema"; case PresentationDocumentKind.Theme: return "themeSchema"; default: return "selectionSchema"; } }
        private static FeatureValidationResult<string> Fail(string code) { return FeatureValidationResult<string>.Failure(new FeatureDiagnostic(code, "package.export")); }
    }
}
