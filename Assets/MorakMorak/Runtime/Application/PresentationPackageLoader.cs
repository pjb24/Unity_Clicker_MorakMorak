using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class PresentationPackageLoader
    {
        private readonly IPresentationDataCodec _codec;
        private readonly int _policyRevision;
        public PreparedPresentationPackage Current
        {
            get;
            private set;
        }

        public PresentationPackageLoader(IPresentationDataCodec codec, int policyRevision = 1)
        {
            if (codec == null)
            {
                throw new ArgumentNullException(nameof(codec));
            }

            if (policyRevision < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(policyRevision));
            }

            _codec = codec;
            _policyRevision = policyRevision;
        }

        // Builds a complete detached supply snapshot. Does not Apply a workspace or activate a view.
        public FeatureValidationResult<PreparedPresentationPackage> Load(IPresentationPackageSource source)
        {
            if (source == null)
            {
                return Fail("MissingPresentationSource", "source");
            }

            FeatureValidationResult<PresentationPackageFile> manifestFile = source.ReadManifest();
            if (manifestFile == null)
            {
                return Fail("MissingPresentationSourceResult", "manifest");
            }

            if (!manifestFile.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(manifestFile.Error);
            }

            FeatureValidationResult<object> manifestValue = _codec.Decode(PresentationDocumentKind.Manifest, manifestFile.Value.CopyBytes());
            if (!manifestValue.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(manifestValue.Error);
            }

            FeatureValidationResult<PresentationPackageManifest> manifest = new PresentationPackageValidator().Validate(manifestValue.Value);
            if (!manifest.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(manifest.Error);
            }

            Dictionary<PresentationPackageEntry, object> values = new Dictionary<PresentationPackageEntry, object>();
            object profile = null, graphValue = null;
            int totalBytes = manifestFile.Value.Length;
            foreach (PresentationPackageEntry entry in manifest.Value.Entries)
            {
                FeatureValidationResult<PresentationPackageFile> file = source.Read(entry.PayloadPath);
                if (file == null)
                {
                    return Fail("MissingPresentationSourceResult", entry.PayloadPath);
                }

                if (!file.IsValid)
                {
                    return FeatureValidationResult<PreparedPresentationPackage>.Failure(file.Error);
                }

                if (file.Value.Length > PresentationDataLimits.MaximumAssetBytes || file.Value.Length > PresentationDataLimits.MaximumPackageBytes - totalBytes)
                {
                    return Fail("PresentationPayloadBudgetExceeded", entry.PayloadPath);
                }

                totalBytes += file.Value.Length;
                if (entry.Kind == PresentationDocumentKind.ThemeAssets && manifest.Value.Schema == 2 && entry.DocumentSchema != 1 && entry.DocumentSchema != 2)
                { return Fail("UnsupportedThemeCatalogSchema", entry.PayloadPath); }
                byte[] bytes = file.Value.CopyBytes();
                if (_codec.Hash(bytes) != entry.PayloadSha256)
                {
                    return Fail("PresentationPayloadHashMismatch", entry.PayloadPath);
                }

                if (entry.Kind == PresentationDocumentKind.ThemeAssets && (manifest.Value.Schema == 1 || entry.DocumentSchema == 1))
                {
                    continue;
                }

                FeatureValidationResult<object> parsed = _codec.Decode(entry.Kind, bytes);
                if (!parsed.IsValid)
                {
                    return FeatureValidationResult<PreparedPresentationPackage>.Failure(new FeatureDiagnostic(parsed.Error.Code, entry.PayloadPath + ":" + parsed.Error.Field, entry.Key));
                }

                values.Add(entry, parsed.Value);
                if (manifest.Value.Schema == 2 && !MatchesDocumentSchema(entry, parsed.Value))
                { return Fail("PresentationDocumentVersionMismatch", entry.PayloadPath); }
                if (entry.Kind == PresentationDocumentKind.IdentifierProfile)
                {
                    profile = parsed.Value;
                }

                if (entry.Kind == PresentationDocumentKind.FeatureGraph)
                {
                    graphValue = parsed.Value;
                }
            }

            FeatureValidationResult<FeatureCatalog> catalog = FeatureCatalog.FromIdentifierProfile(profile);
            if (!catalog.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(catalog.Error);
            }

            // No issued product game/theme registry exists yet. Demo records cannot grant product support.
            if (manifest.Value.Scope == "product")
            {
                return Fail("ProductPresentationCatalogNotIssued", "package.scope");
            }

            FeatureValidationResult<FeatureDependencyGraph> graph = FeatureDependencyGraph.FromDefinition(graphValue, catalog.Value);
            if (!graph.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(graph.Error);
            }

            List<object> themeInputs = new List<object>();
            Dictionary<string, FeatureConfigurationSnapshot> configurations = new Dictionary<string, FeatureConfigurationSnapshot>(StringComparer.Ordinal);
            Dictionary<string, ThemeSelectionSnapshot> selections = new Dictionary<string, ThemeSelectionSnapshot>(StringComparer.Ordinal);
            foreach (PresentationPackageEntry entry in manifest.Value.Entries)
            {
                if (entry.Kind == PresentationDocumentKind.ThemeAssets)
                {
                    continue;
                }

                object input = values[entry];
                if (entry.Kind == PresentationDocumentKind.Theme)
                {
                    FeatureValidationResult<ThemeDefinitionSnapshot> theme = new ThemeDefinitionValidator(catalog.Value).Validate(input);
                    if (!theme.IsValid)
                    {
                        return FeatureValidationResult<PreparedPresentationPackage>.Failure(theme.Error);
                    }

                    if (theme.Value.ThemeId != entry.Key)
                    {
                        return Fail("PresentationEntryIdentityMismatch", entry.PayloadPath);
                    }
                    if (manifest.Value.Schema == 1 && theme.Value.Schema != 1) { return Fail("PresentationPackageVersionMismatch", entry.PayloadPath); }

                    themeInputs.Add(input);
                }
                else if (entry.Kind == PresentationDocumentKind.Configuration)
                {
                    FeatureValidationResult<FeatureConfigurationSnapshot> configuration = new FeatureConfigurationValidator(catalog.Value).Validate(input, ImplementedFeatureRegistry.CreatePreviewSupport(), new FeatureItemRequirement[0], graph.Value.Revision, _policyRevision);
                    if (!configuration.IsValid)
                    {
                        return FeatureValidationResult<PreparedPresentationPackage>.Failure(configuration.Error);
                    }

                    if (configuration.Value.Revision.GameId != entry.Key)
                    {
                        return Fail("PresentationEntryIdentityMismatch", entry.PayloadPath);
                    }

                    configurations.Add(entry.Key, configuration.Value);
                }
                else if (entry.Kind == PresentationDocumentKind.Selection)
                {
                    FeatureValidationResult<ThemeSelectionSnapshot> selection = new ThemeSelectionValidator(catalog.Value).Validate(input);
                    if (!selection.IsValid)
                    {
                        return FeatureValidationResult<PreparedPresentationPackage>.Failure(selection.Error);
                    }

                    selections.Add(entry.Key, selection.Value);
                }
            }

            FeatureValidationResult<ThemeCatalog> themes = ThemeCatalog.FromDefinitions(catalog.Value, themeInputs.ToArray());
            if (!themes.IsValid)
            {
                return FeatureValidationResult<PreparedPresentationPackage>.Failure(themes.Error);
            }

            HashSet<string> assetKeys = new HashSet<string>(StringComparer.Ordinal);
            var assetCatalogs = new Dictionary<string, ThemeAssetCatalogSnapshot>(StringComparer.Ordinal);
            foreach (PresentationPackageEntry entry in manifest.Value.Entries)
            {
                if (entry.Kind != PresentationDocumentKind.ThemeAssets)
                {
                    continue;
                }

                string themeId = entry.Key.Split('/')[0];
                if (!themes.Value.Themes.ContainsKey(themeId))
                {
                    return Fail("UnknownThemeAssetOwner", entry.PayloadPath, themeId);
                }

                assetKeys.Add(entry.Key);
                if (manifest.Value.Schema == 2 && entry.DocumentSchema == 2)
                {
                    if (entry.Key != themeId) { return Fail("InvalidThemeCatalogEntryKey", entry.PayloadPath); }
                    var descriptor = new ThemeAssetCatalogValidator().Validate(values[entry], themes.Value.Themes[themeId]);
                    if (!descriptor.IsValid) { return FeatureValidationResult<PreparedPresentationPackage>.Failure(descriptor.Error); }
                    assetCatalogs.Add(themeId, descriptor.Value);
                }
            }

            foreach (ThemeDefinitionSnapshot theme in themes.Value.Themes.Values)
            {
                if (theme.Schema == 2)
                {
                    if (theme.AssetReferences.Count > 0 && !assetCatalogs.ContainsKey(theme.ThemeId)) { return Fail("MissingThemeAssetProvenance", "package.entries", theme.ThemeId); }
                    ThemeAssetCatalogSnapshot descriptor;
                    if (assetCatalogs.TryGetValue(theme.ThemeId, out descriptor))
                    {
                        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
                        foreach (var asset in descriptor.Entries)
                        {
                            hashes[asset.Asset.Guid] = asset.Asset.Sha256;
                            foreach (var dependency in asset.Dependencies) { hashes[dependency.Guid] = dependency.Sha256; }
                        }
                        foreach (var hash in hashes)
                        {
                            bool found = false;
                            foreach (var provenance in manifest.Value.Entries)
                            {
                                if (provenance.Kind == PresentationDocumentKind.ThemeAssets && provenance.DocumentSchema == 1 && provenance.Key == theme.ThemeId + "/source-" + hash.Key && provenance.PayloadSha256 == hash.Value) { found = true; break; }
                            }
                            if (!found) { return Fail("MissingThemeAssetProvenance", "package.entries", hash.Key); }
                        }
                    }
                    continue;
                }
                if (theme.AssetReferences.Count != 0 && !assetKeys.Contains(theme.ThemeId))
                {
                    return Fail("MissingThemeAssetProvenance", "package.entries", theme.ThemeId);
                }

                foreach (ThemeRoleValue reference in theme.AssetReferences)
                {
                    if (!assetKeys.Contains(theme.ThemeId + "/" + reference.Value))
                    {
                        return Fail("MissingThemeAssetProvenance", "package.entries", reference.Value);
                    }
                }
            }

            foreach (ThemeSelectionSnapshot selection in selections.Values)
            {
                if (selection.Mode == ThemeSelectionMode.Explicit && !themes.Value.Themes.ContainsKey(selection.ThemeId))
                {
                    return Fail("MissingExplicitTheme", "selection.themeId", selection.ThemeId);
                }
            }

            PreparedPresentationPackage prepared = new PreparedPresentationPackage(manifest.Value, catalog.Value, graph.Value, themes.Value, configurations, selections, assetCatalogs);
            Current = prepared;
            return FeatureValidationResult<PreparedPresentationPackage>.Success(prepared);
        }

        private static FeatureValidationResult<PreparedPresentationPackage> Fail(string code, string field, string target = null)
        {
            return FeatureValidationResult<PreparedPresentationPackage>.Failure(new FeatureDiagnostic(code, field, target));
        }
        private static bool MatchesDocumentSchema(PresentationPackageEntry entry, object value)
        {
            var root = value as IDictionary<string, object>;
            if (root == null) { return false; }
            string key;
            switch (entry.Kind)
            {
                case PresentationDocumentKind.IdentifierProfile: key = "identifierPolicySchema"; break;
                case PresentationDocumentKind.FeatureGraph: key = "graphSchema"; break;
                case PresentationDocumentKind.Configuration: key = "definitionSchema"; break;
                case PresentationDocumentKind.Theme: key = "themeSchema"; break;
                case PresentationDocumentKind.Selection: key = "selectionSchema"; break;
                case PresentationDocumentKind.ThemeAssets: key = "catalogSchema"; break;
                default: return false;
            }
            object schema;
            return root.TryGetValue(key, out schema) && (schema is int || schema is long) && Convert.ToInt64(schema) == entry.DocumentSchema;
        }
    }
}
