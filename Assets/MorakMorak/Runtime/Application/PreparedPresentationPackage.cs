using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class PreparedPresentationPackage
    {
        public IReadOnlyDictionary<string, ThemeAssetCatalogSnapshot> AssetCatalogs { get; }
        public PresentationPackageManifest Manifest
        {
            get;
        }

        public FeatureCatalog Catalog
        {
            get;
        }

        public FeatureDependencyGraph Graph
        {
            get;
        }

        public ThemeCatalog Themes
        {
            get;
        }

        public IReadOnlyDictionary<string, FeatureConfigurationSnapshot> Configurations
        {
            get;
        }

        public IReadOnlyDictionary<string, ThemeSelectionSnapshot> Selections
        {
            get;
        }

        internal PreparedPresentationPackage(PresentationPackageManifest manifest, FeatureCatalog catalog, FeatureDependencyGraph graph, ThemeCatalog themes, IDictionary<string, FeatureConfigurationSnapshot> configurations, IDictionary<string, ThemeSelectionSnapshot> selections, IDictionary<string, ThemeAssetCatalogSnapshot> assetCatalogs = null)
        {
            Manifest = manifest;
            Catalog = catalog;
            Graph = graph;
            Themes = themes;
            Configurations = new ReadOnlyDictionary<string, FeatureConfigurationSnapshot>(new SortedDictionary<string, FeatureConfigurationSnapshot>(configurations, StringComparer.Ordinal));
            Selections = new ReadOnlyDictionary<string, ThemeSelectionSnapshot>(new SortedDictionary<string, ThemeSelectionSnapshot>(selections, StringComparer.Ordinal));
            AssetCatalogs = new ReadOnlyDictionary<string, ThemeAssetCatalogSnapshot>(new SortedDictionary<string, ThemeAssetCatalogSnapshot>(assetCatalogs ?? new Dictionary<string, ThemeAssetCatalogSnapshot>(), StringComparer.Ordinal));
        }

        public FeatureValidationResult<DerivedPresentationSnapshot> Resolve(string gameId, string selectionKey = null)
        {
            FeatureConfigurationSnapshot configuration;
            if (gameId == null || !Configurations.TryGetValue(gameId, out configuration))
            {
                return FeatureValidationResult<DerivedPresentationSnapshot>.Failure(new FeatureDiagnostic("UnknownPackageConfiguration", "gameId", gameId));
            }

            return ResolveConfiguration(configuration, selectionKey);
        }

        internal FeatureValidationResult<DerivedPresentationSnapshot> ResolveConfiguration(FeatureConfigurationSnapshot configuration, string selectionKey)
        {
            object input = null;
            if (selectionKey != null)
            {
                ThemeSelectionSnapshot selection;
                if (!Selections.TryGetValue(selectionKey, out selection))
                {
                    return FeatureValidationResult<DerivedPresentationSnapshot>.Failure(new FeatureDiagnostic("UnknownPackageSelection", "selectionKey", selectionKey));
                }

                Dictionary<string, object> row = new Dictionary<string, object>(StringComparer.Ordinal)
                {{"selectionSchema", selection.Schema}, {"mode", selection.Mode.ToString()}};
                if (selection.Mode == ThemeSelectionMode.Explicit)
                {
                    row.Add("themeId", selection.ThemeId);
                }

                input = row;
            }

            return new ThemeSelectionResolver(Catalog).Resolve(configuration, input, Themes);
        }

        public FeatureValidationResult<PreparedPresentationResources> PreparePresentation(string gameId, string selectionKey, IThemeAssetResolver resolver)
        {
            var plan = Resolve(gameId, selectionKey);
            var result = PrepareResolved(plan, resolver);
            if (result.IsValid && plan.Value.Theme != null && plan.Value.Theme.Schema == 2 && plan.Value.Theme.AssetReferences.Count > 0)
            {
                ThemeAssetCatalogSnapshot expected;
                var v2 = result.Value.Assets as IPreparedThemeAssetsV2;
                if (!AssetCatalogs.TryGetValue(plan.Value.Theme.ThemeId, out expected) || v2 == null || v2.Catalog == null || v2.Catalog.Fingerprint != expected.Fingerprint)
                { result.Value.Dispose(); return FeatureValidationResult<PreparedPresentationResources>.Failure(new FeatureDiagnostic("ThemeAssetIdentityMismatch", "catalog")); }
            }
            return result;
        }

        internal static FeatureValidationResult<PreparedPresentationResources> PrepareResolved(FeatureValidationResult<DerivedPresentationSnapshot> plan, IThemeAssetResolver resolver)
        {
            if (!plan.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationResources>.Failure(plan.Error);
            }

            if (plan.Value.Theme == null)
            {
                return FeatureValidationResult<PreparedPresentationResources>.Success(new PreparedPresentationResources(plan.Value, new NeutralAssets()));
            }

            if (resolver == null)
            {
                return FeatureValidationResult<PreparedPresentationResources>.Failure(new FeatureDiagnostic("MissingThemeAssetResolver", "assets"));
            }

            FeatureValidationResult<IPreparedThemeAssets> result = resolver.Prepare(plan.Value.Theme);
            if (result == null)
            {
                return FeatureValidationResult<PreparedPresentationResources>.Failure(new FeatureDiagnostic("MissingThemeAssetResult", "assets"));
            }

            if (!result.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationResources>.Failure(result.Error);
            }

            IPreparedThemeAssets assets = result.Value;
            if (plan.Value.Theme.Schema == 2 && plan.Value.Theme.AssetReferences.Count > 0)
            {
                var extended = assets as IPreparedThemeAssetsV2;
                if (extended == null || extended.Catalog == null || extended.Catalog.ThemeId != plan.Value.Theme.ThemeId || extended.Catalog.ThemeRevision != plan.Value.Theme.Revision)
                { assets.Dispose(); return FeatureValidationResult<PreparedPresentationResources>.Failure(new FeatureDiagnostic("ThemeAssetIdentityMismatch", "catalog")); }
            }
            if (!assets.IsValid || assets.ThemeId != plan.Value.Theme.ThemeId || assets.ThemeRevision != plan.Value.Theme.Revision)
            {
                assets.Dispose();
                return FeatureValidationResult<PreparedPresentationResources>.Failure(new FeatureDiagnostic("ThemeAssetIdentityMismatch", "assets", plan.Value.Theme.ThemeId));
            }

            return FeatureValidationResult<PreparedPresentationResources>.Success(new PreparedPresentationResources(plan.Value, assets));
        }

        private sealed class NeutralAssets : IPreparedThemeAssets
        {
            private bool _disposed;
            public string ThemeId
            {
                get
                {
                    return null;
                }
            }

            public int ThemeRevision
            {
                get
                {
                    return 0;
                }
            }

            public bool IsValid
            {
                get
                {
                    return !_disposed;
                }
            }

            public void Dispose()
            {
                _disposed = true;
            }
        }
    }
}
