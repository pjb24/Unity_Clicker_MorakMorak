using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public sealed class UnityThemeAssetResolver : IThemeAssetResolver
    {
        private readonly ThemeAssetCatalog[] _catalogs;
        public UnityThemeAssetResolver(ThemeAssetCatalog[] catalogs)
        {
            if (catalogs == null)
            {
                throw new ArgumentNullException(nameof(catalogs));
            }

            _catalogs = (ThemeAssetCatalog[])catalogs.Clone();
        }

        public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
        {
            if (theme == null)
            {
                return Fail("MissingThemeDefinition", "theme");
            }
            if (theme.Schema != 1) { return Fail("ThemeCatalogVersionMismatch", "theme.themeSchema"); }

            if (_catalogs.Length > PresentationDataLimits.MaximumEntries)
            {
                return Fail("UnityThemeCatalogBudgetExceeded", "catalogs");
            }

            ThemeAssetCatalog found = null;
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (ThemeAssetCatalog catalog in _catalogs)
            {
                if (catalog == null || string.IsNullOrEmpty(catalog.ThemeId))
                {
                    return Fail("InvalidUnityThemeCatalog", "catalogs");
                }

                if (!ids.Add(catalog.ThemeId))
                {
                    return Fail("DuplicateUnityThemeCatalog", "catalogs", catalog.ThemeId);
                }

                if (catalog.ThemeId == theme.ThemeId)
                {
                    found = catalog;
                }
            }

            Dictionary<string, UnityEngine.Object> roles = new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal);
            if (found == null)
            {
                if (theme.AssetReferences.Count != 0)
                {
                    return Fail("MissingUnityThemeCatalog", "catalogs", theme.ThemeId);
                }

                return FeatureValidationResult<IPreparedThemeAssets>.Success(new PreparedUnityThemeAssets(theme, null, roles));
            }

            ThemeAssetCatalog.Entry[] entries = found.CopyEntries();
            if (entries == null || entries.Length > 7)
            {
                return Fail("InvalidUnityThemeCatalog", "catalog.entries", theme.ThemeId);
            }

            Dictionary<string, ThemeAssetCatalog.Entry> map = new Dictionary<string, ThemeAssetCatalog.Entry>(StringComparer.Ordinal);
            foreach (ThemeAssetCatalog.Entry entry in entries)
            {
                if (entry == null || !ValidKey(entry.Key) || map.ContainsKey(entry.Key))
                {
                    return Fail("InvalidUnityThemeCatalog", "catalog.entries", theme.ThemeId);
                }

                if (entry.Asset == null || !(entry.Kind == ThemeRoleKind.Sprite && entry.Asset is Sprite || entry.Kind == ThemeRoleKind.Audio && entry.Asset is AudioClip))
                {
                    return Fail("UnityThemeAssetTypeMismatch", "catalog.entries", theme.ThemeId);
                }

                map.Add(entry.Key, entry);
            }

            foreach (ThemeRoleValue reference in theme.AssetReferences)
            {
                ThemeAssetCatalog.Entry entry;
                if (!map.TryGetValue(reference.Value, out entry))
                {
                    return Fail("MissingUnityThemeAsset", reference.Key, theme.ThemeId);
                }

                if (entry.Kind != reference.Kind)
                {
                    return Fail("UnityThemeAssetTypeMismatch", reference.Key, theme.ThemeId);
                }

                roles.Add(reference.Key, entry.Asset);
            }

            return FeatureValidationResult<IPreparedThemeAssets>.Success(new PreparedUnityThemeAssets(theme, found, roles));
        }

        private static bool ValidKey(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > 64)
            {
                return false;
            }

            bool needsLetter = true;
            foreach (char letter in key)
            {
                if (letter >= 'a' && letter <= 'z')
                {
                    needsLetter = false;
                }
                else if (letter == '-' && !needsLetter)
                {
                    needsLetter = true;
                }
                else
                {
                    return false;
                }
            }

            return !needsLetter;
        }

        private static FeatureValidationResult<IPreparedThemeAssets> Fail(string code, string field, string target = null)
        {
            return FeatureValidationResult<IPreparedThemeAssets>.Failure(new FeatureDiagnostic(code, field, target));
        }
    }
}
