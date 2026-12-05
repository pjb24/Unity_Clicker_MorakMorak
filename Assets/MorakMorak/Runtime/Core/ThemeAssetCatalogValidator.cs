using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class ThemeAssetCatalogValidator
    {
        public FeatureValidationResult<ThemeAssetCatalogSnapshot> Validate(object value, ThemeDefinitionSnapshot theme)
        {
            try
            {
                Require(theme != null && theme.Schema == 2, "ThemeCatalogVersionMismatch", "catalog.themeId");
                ThemeValueReader.CheckBudget(value, "catalog", ThemeV2Limits.CatalogCharacters, ThemeV2Limits.CatalogDepth, ThemeV2Limits.CatalogValueNodes);
                var root = ThemeValueReader.Object(value, "catalog", "catalogSchema", "themeId", "themeRevision", "entries", "effectSettings");
                Require(FeatureInputReader.Version(root["catalogSchema"], "catalog.catalogSchema") == 2, "UnsupportedThemeCatalogSchema", "catalog.catalogSchema");
                Require(FeatureInputReader.Text(root["themeId"], "catalog.themeId") == theme.ThemeId, "ThemeAssetOwnerMismatch", "catalog.themeId");
                Require(FeatureInputReader.Version(root["themeRevision"], "catalog.themeRevision") == theme.Revision, "ThemeAssetRevisionMismatch", "catalog.themeRevision");
                object[] rows = FeatureInputReader.ArrayValue(root["entries"], "catalog.entries");
                Require(rows.Length <= ThemeV2Limits.Entries, "ThemeCatalogBudgetExceeded", "catalog.entries");
                var entries = new SortedDictionary<string, ThemeAssetCatalogSnapshot.Entry>(StringComparer.Ordinal);
                var references = new Dictionary<string, ThemeAssetCatalogSnapshot.Reference>(StringComparer.Ordinal);
                var uniqueDependencies = new HashSet<string>(StringComparer.Ordinal);
                var fingerprint = new StringBuilder(theme.ThemeId).Append('|').Append(theme.Revision.ToString(CultureInfo.InvariantCulture));
                foreach (object input in rows)
                {
                    var row = ThemeValueReader.Object(input, "catalog.entry", "key", "kind", "reference", "dependencies");
                    string key = Key(row["key"], "catalog.entry.key");
                    Require(!entries.ContainsKey(key), "DuplicateThemeAssetKey", "catalog.entry.key");
                    ThemeRoleKind kind = Kind(FeatureInputReader.Text(row["kind"], "catalog.entry.kind"));
                    var reference = ReadReference(row["reference"]);
                    Require(reference.TypeName == TypeName(kind), "ThemeAssetTypeMismatch", "catalog.entry.reference");
                    Remember(references, reference);
                    object[] dependencyRows = FeatureInputReader.ArrayValue(row["dependencies"], "catalog.entry.dependencies");
                    Require(dependencyRows.Length <= ThemeV2Limits.EntryDependencies, "ThemeDependencyBudgetExceeded", "catalog.entry.dependencies");
                    var dependencies = new SortedDictionary<string, ThemeAssetCatalogSnapshot.Reference>(StringComparer.Ordinal);
                    int styles = 0;
                    foreach (object dependencyInput in dependencyRows)
                    {
                        var dependency = ReadReference(dependencyInput);
                        Require(DependencyAllowed(kind, dependency.TypeName), "UnsupportedThemeDependencyType", "catalog.entry.dependencies");
                        Require(dependency.Identity != reference.Identity && !dependencies.ContainsKey(dependency.Identity), "CyclicThemeAssetDependency", "catalog.entry.dependencies");
                        Remember(references, dependency); dependencies.Add(dependency.Identity, dependency); uniqueDependencies.Add(dependency.Identity);
                        if (dependency.TypeName == "UnityEngine.UIElements.StyleSheet") { styles++; }
                    }
                    Require(styles <= ThemeV2Limits.StyleSheets && uniqueDependencies.Count <= ThemeV2Limits.TotalDependencies, "ThemeDependencyBudgetExceeded", "catalog.entry.dependencies");
                    entries.Add(key, new ThemeAssetCatalogSnapshot.Entry(key, kind, reference, dependencies.Values));
                }
                // Dependencies are a closed transitive set: linked entries cannot form cycles or omit transitive refs.
                foreach (var entry in entries.Values)
                {
                    foreach (var other in entries.Values)
                    {
                        if (!Contains(entry.Dependencies, other.Asset.Identity)) { continue; }
                        Require(!Contains(other.Dependencies, entry.Asset.Identity), "CyclicThemeAssetDependency", "catalog.entry.dependencies");
                        foreach (var transitive in other.Dependencies)
                        { Require(Contains(entry.Dependencies, transitive.Identity), "IncompleteThemeAssetDependencies", "catalog.entry.dependencies"); }
                    }
                }
                foreach (var role in theme.AssetReferences)
                {
                    ThemeAssetCatalogSnapshot.Entry entry;
                    Require(entries.TryGetValue(role.Value, out entry), "MissingThemeAsset", role.Key);
                    Require(entry.Kind == role.Kind, "ThemeAssetTypeMismatch", role.Key);
                }
                object[] settings = FeatureInputReader.ArrayValue(root["effectSettings"], "catalog.effectSettings");
                Require(settings.Length <= ThemeV2Limits.Entries, "ThemeCatalogBudgetExceeded", "catalog.effectSettings");
                var effects = new SortedDictionary<string, ThemeAssetCatalogSnapshot.Effect>(StringComparer.Ordinal);
                int concurrent = 0;
                foreach (object input in settings)
                {
                    var row = ThemeValueReader.Object(input, "catalog.effect", "key", "durationMs", "maxConcurrent", "space");
                    string key = Key(row["key"], "catalog.effect.key");
                    Require(entries.ContainsKey(key) && entries[key].Kind == ThemeRoleKind.EffectPrefab && !effects.ContainsKey(key), "InvalidThemeEffectSettings", "catalog.effect.key");
                    int duration = Positive(row["durationMs"]), count = Positive(row["maxConcurrent"]);
                    Require(duration <= ThemeV2Limits.EffectDurationMs && count <= ThemeV2Limits.ConcurrentPerRole, "ThemeEffectBudgetExceeded", "catalog.effect");
                    string space = FeatureInputReader.Text(row["space"], "catalog.effect.space");
                    Require(space == "panel-local" || space == "anchor-local", "InvalidThemeEffectSettings", "catalog.effect.space");
                    concurrent += count; effects.Add(key, new ThemeAssetCatalogSnapshot.Effect(key, duration, count, space));
                }
                Require(concurrent <= ThemeV2Limits.ConcurrentPerView, "ThemeEffectBudgetExceeded", "catalog.effectSettings");
                foreach (var entry in entries.Values)
                {
                    Require(entry.Kind != ThemeRoleKind.EffectPrefab || effects.ContainsKey(entry.Key), "MissingThemeEffectSettings", "catalog.effectSettings");
                    fingerprint.Append('|').Append(entry.Key).Append(':').Append(entry.Kind).Append(':').Append(RefText(entry.Asset));
                    foreach (var dependency in entry.Dependencies) { fingerprint.Append(':').Append(RefText(dependency)); }
                }
                foreach (var effect in effects.Values) { fingerprint.Append('|').Append(effect.Key).Append(':').Append(effect.DurationMs.ToString(CultureInfo.InvariantCulture)).Append(':').Append(effect.MaxConcurrent.ToString(CultureInfo.InvariantCulture)).Append(':').Append(effect.Space); }
                string hash;
                using (var sha = SHA256.Create()) { hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(fingerprint.ToString()))).Replace("-", ""); }
                return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Success(new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision, entries.Values, effects.Values, hash));
            }
            catch (FeatureInputReader.InputError error) { return FeatureValidationResult<ThemeAssetCatalogSnapshot>.Failure(error.Diagnostic); }
        }
        private static void Remember(Dictionary<string, ThemeAssetCatalogSnapshot.Reference> values, ThemeAssetCatalogSnapshot.Reference value)
        {
            foreach (var existing in values.Values) { Require(existing.Guid != value.Guid || existing.Sha256 == value.Sha256, "ConflictingThemeAssetReference", "catalog.reference"); }
            ThemeAssetCatalogSnapshot.Reference previous;
            Require(!values.TryGetValue(value.Identity, out previous) || RefText(previous) == RefText(value), "ConflictingThemeAssetReference", "catalog.reference");
            values[value.Identity] = value;
        }
        private static string RefText(ThemeAssetCatalogSnapshot.Reference value) { return value.Identity + ":" + value.TypeName + ":" + value.Sha256; }
        private static bool Contains(IReadOnlyList<ThemeAssetCatalogSnapshot.Reference> values, string identity)
        { foreach (var value in values) { if (value.Identity == identity) { return true; } } return false; }
        private static int Positive(object value)
        {
            Require((value is int || value is long) && Convert.ToInt64(value, CultureInfo.InvariantCulture) >= 1 && Convert.ToInt64(value, CultureInfo.InvariantCulture) <= int.MaxValue, "ThemeEffectBudgetExceeded", "catalog.effect");
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        private static ThemeAssetCatalogSnapshot.Reference ReadReference(object input)
        {
            var row = ThemeValueReader.Object(input, "catalog.reference", "guid", "fileId", "typeName", "sha256");
            string guid = FeatureInputReader.Text(row["guid"], "catalog.reference.guid"), id = FeatureInputReader.Text(row["fileId"], "catalog.reference.fileId");
            string type = FeatureInputReader.Text(row["typeName"], "catalog.reference.typeName"), hash = FeatureInputReader.Text(row["sha256"], "catalog.reference.sha256");
            long number;
            Require(Regex.IsMatch(guid, "\\A[a-f0-9]{32}\\z") && Regex.IsMatch(id, "\\A-?[1-9][0-9]*\\z") && long.TryParse(id, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number) && number != 0 && Regex.IsMatch(hash, "\\A[A-F0-9]{64}\\z"), "InvalidThemeAssetReference", "catalog.reference");
            return new ThemeAssetCatalogSnapshot.Reference(guid, id, type, hash);
        }
        private static string Key(object input, string field)
        {
            string key = FeatureInputReader.Text(input, field);
            Require(key.Length <= ThemeValidationLimits.MaximumAssetKeyCharacters && Regex.IsMatch(key, "\\A[a-z]+(-[a-z]+)*\\z"), "InvalidThemeAssetKey", field); return key;
        }
        public static ThemeRoleKind Kind(string text)
        {
            switch (text) { case "sprite": return ThemeRoleKind.Sprite; case "audio": return ThemeRoleKind.Audio; case "ui-template": return ThemeRoleKind.UiTemplate; case "object-prefab": return ThemeRoleKind.ObjectPrefab; case "effect-prefab": return ThemeRoleKind.EffectPrefab; default: FeatureInputReader.Fail("ThemeAssetTypeMismatch", "catalog.entry.kind"); return ThemeRoleKind.Text; }
        }
        public static string TypeName(ThemeRoleKind kind)
        {
            switch (kind) { case ThemeRoleKind.Sprite: return "UnityEngine.Sprite"; case ThemeRoleKind.Audio: return "UnityEngine.AudioClip"; case ThemeRoleKind.UiTemplate: return "UnityEngine.UIElements.VisualTreeAsset"; case ThemeRoleKind.ObjectPrefab: case ThemeRoleKind.EffectPrefab: return "UnityEngine.GameObject"; default: return ""; }
        }
        private static bool DependencyAllowed(ThemeRoleKind kind, string type)
        {
            if (kind == ThemeRoleKind.Audio) { return false; }
            if (type == "UnityEngine.Texture2D") { return true; }
            if (kind == ThemeRoleKind.Sprite) { return false; }
            if (kind == ThemeRoleKind.UiTemplate) { return type == "UnityEngine.UIElements.StyleSheet" || type == "UnityEngine.Sprite"; }
            return type == "UnityEngine.Material" || type == "UnityEngine.Mesh" || type == "UnityEngine.Sprite" || type == "UnityEngine.GameObject";
        }
        private static void Require(bool value, string code, string field) { if (!value) { FeatureInputReader.Fail(code, field); } }
    }
}
