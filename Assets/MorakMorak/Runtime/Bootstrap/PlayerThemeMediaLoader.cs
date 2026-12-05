using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using UnityEngine;

namespace MorakMorak.Bootstrap
{
    public static class PlayerThemeMediaLoader
    {
        public static FeatureValidationResult<PlayerThemeMedia> Prepare(PrototypeProductComposition product, TextAsset selection,
            TextAsset[] definitions, ThemeAssetCatalog[] catalogs, IUnityPresentationFeedbackFactory audio, ThemeAssetCatalogV2[] catalogsV2 = null, Shader[] hostShaders = null)
        {
            var source = ResolveSource(product, selection, definitions, catalogs, catalogsV2, hostShaders);
            if (!source.IsValid) { return FeatureValidationResult<PlayerThemeMedia>.Failure(source.Error); }
            return PlayerThemeMedia.PrepareWithResolver(source.Value.Theme, source.Value.Resolver, audio, product.Binding.Current.Gameplay.State.Stamp);
        }
        public static FeatureValidationResult<PlayerThemeSource> ResolveSource(PrototypeProductComposition product, TextAsset selection,
            TextAsset[] definitions, ThemeAssetCatalog[] catalogs, ThemeAssetCatalogV2[] catalogsV2 = null, Shader[] hostShaders = null)
        {
            if (product == null || definitions == null || catalogs == null) { return Fail("InvalidPlayerThemeInput"); }
            var codec = new ConfigurationJsonCodec();
            object selectionValue;
            if (selection != null)
            {
                var parsed = codec.Parse(selection.text);
                if (!parsed.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(parsed.Error); }
                selectionValue = parsed.Value;
            }
            else
            {
                ThemeSelectionSnapshot current = product.Definition.PresentationSelection;
                var value = new Dictionary<string, object> { { "selectionSchema", 1 }, { "mode", current.Mode.ToString() } };
                if (current.Mode == ThemeSelectionMode.Explicit) { value.Add("themeId", current.ThemeId); }
                selectionValue = value;
            }
            var selected = new ThemeSelectionValidator(product.Catalog).Validate(selectionValue);
            if (!selected.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(selected.Error); }
            if (selected.Value.Mode == ThemeSelectionMode.Off)
            {
                return FeatureValidationResult<PlayerThemeSource>.Success(new PlayerThemeSource(null, null));
            }
            if (definitions.Length > ThemeValidationLimits.MaximumCatalogThemes) { return Fail("ThemeCatalogBudgetExceeded"); }
            var values = new object[definitions.Length];
            for (int index = 0; index < definitions.Length; index++)
            {
                if (definitions[index] == null) { return Fail("MissingPlayerThemeDefinition"); }
                var parsed = codec.Parse(definitions[index].text);
                if (!parsed.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(parsed.Error); }
                values[index] = parsed.Value;
            }
            var themes = ThemeCatalog.FromDefinitions(product.Catalog, values);
            if (!themes.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(themes.Error); }
            var plan = new ThemeSelectionResolver(product.Catalog).Resolve(product.Definition.Configuration, selectionValue, themes.Value);
            if (!plan.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(plan.Error); }
            var descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot>(System.StringComparer.Ordinal);
            if (plan.Value.Theme != null && plan.Value.Theme.Schema == 2 && catalogsV2 != null)
            {
                if (catalogsV2.Length > PresentationDataLimits.MaximumEntries) { return Fail("ThemeCatalogBudgetExceeded"); }
                var data = new PresentationDataCodec();
                foreach (var source in catalogsV2)
                {
                    if (source == null || source.Descriptor == null) { return Fail("MissingUnityThemeCatalog"); }
                    var parsed = data.Parse(PresentationDocumentKind.ThemeAssets, source.Descriptor.text);
                    if (!parsed.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(parsed.Error); }
                    var root = parsed.Value as Dictionary<string, object>;
                    object owner;
                    if (root == null || !root.TryGetValue("themeId", out owner)) { return Fail("InvalidUnityThemeCatalog"); }
                    if (owner as string != plan.Value.Theme.ThemeId) { continue; }
                    var validated = new ThemeAssetCatalogValidator().Validate(parsed.Value, plan.Value.Theme);
                    if (!validated.IsValid) { return FeatureValidationResult<PlayerThemeSource>.Failure(validated.Error); }
                    if (descriptors.ContainsKey(validated.Value.ThemeId)) { return Fail("DuplicateUnityThemeCatalog"); }
                    descriptors.Add(validated.Value.ThemeId, validated.Value);
                }
            }
            ThemeAssetCatalogSnapshot expected;
            descriptors.TryGetValue(plan.Value.Theme == null ? string.Empty : plan.Value.Theme.ThemeId, out expected);
            return FeatureValidationResult<PlayerThemeSource>.Success(new PlayerThemeSource(plan.Value.Theme,
                new VersionedUnityThemeAssetResolver(catalogs, catalogsV2, descriptors, hostShaders), expected));
        }
        private static FeatureValidationResult<PlayerThemeSource> Fail(string code)
        {
            return FeatureValidationResult<PlayerThemeSource>.Failure(new FeatureDiagnostic(code, "player.theme"));
        }
    }
}
