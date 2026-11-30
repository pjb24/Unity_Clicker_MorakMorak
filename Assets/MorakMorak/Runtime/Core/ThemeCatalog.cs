using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Only complete, registered, validated definitions can enter this catalog.
    public sealed class ThemeCatalog
    {
        internal FeatureCatalog Owner { get; }
        public IReadOnlyDictionary<string, ThemeDefinitionSnapshot> Themes { get; }

        private ThemeCatalog(FeatureCatalog owner, SortedDictionary<string, ThemeDefinitionSnapshot> themes)
        {
            Owner = owner;
            Themes = new ReadOnlyDictionary<string, ThemeDefinitionSnapshot>(themes);
        }

        public static FeatureValidationResult<ThemeCatalog> FromDefinitions(FeatureCatalog catalog, object[] definitions)
        {
            if (catalog == null || definitions == null)
            {
                return FeatureValidationResult<ThemeCatalog>.Failure(new FeatureDiagnostic("MissingThemeCatalogInput", "themes"));
            }

            if (definitions.Length > ThemeValidationLimits.MaximumCatalogThemes)
            {
                return FeatureValidationResult<ThemeCatalog>.Failure(new FeatureDiagnostic("ThemeCatalogBudgetExceeded", "themes"));
            }

            SortedDictionary<string, ThemeDefinitionSnapshot> themes = new SortedDictionary<string, ThemeDefinitionSnapshot>(StringComparer.Ordinal);
            ThemeDefinitionValidator validator = new ThemeDefinitionValidator(catalog);
            for (int index = 0; index < definitions.Length; index++)
            {
                string path = ThemeValueReader.Index("themes", index);
                FeatureValidationResult<ThemeDefinitionSnapshot> result = validator.ValidateAt(definitions[index], path);
                if (!result.IsValid)
                {
                    return FeatureValidationResult<ThemeCatalog>.Failure(result.Error);
                }

                if (themes.ContainsKey(result.Value.ThemeId))
                {
                    return FeatureValidationResult<ThemeCatalog>.Failure(new FeatureDiagnostic("DuplicateThemeDefinition", path + ".themeId", result.Value.ThemeId));
                }

                themes.Add(result.Value.ThemeId, result.Value);
            }

            return FeatureValidationResult<ThemeCatalog>.Success(new ThemeCatalog(catalog, themes));
        }
    }
}
