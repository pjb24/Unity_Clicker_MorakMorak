using System;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class ThemeSelectionResolver
    {
        private readonly FeatureCatalog _catalog;

        public ThemeSelectionResolver(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        public FeatureValidationResult<DerivedPresentationSnapshot> Resolve(FeatureConfigurationSnapshot configuration, object selectionValue, ThemeCatalog themes)
        {
            if (configuration == null)
            {
                return FeatureValidationResult<DerivedPresentationSnapshot>.Failure(new FeatureDiagnostic("MissingFeatureConfiguration", "configuration"));
            }

            try
            {
                // Even Off cannot turn an invalid mandatory configuration themeId into a valid definition.
                ThemeValueReader.RegisteredId(configuration.ThemeId, "configuration.themeId", _catalog);
                FeatureValidationResult<ThemeSelectionSnapshot> result = new ThemeSelectionValidator(_catalog).Validate(selectionValue);
                if (!result.IsValid)
                {
                    return FeatureValidationResult<DerivedPresentationSnapshot>.Failure(result.Error);
                }

                ThemeSelectionSnapshot selection = result.Value;
                if (selection.Mode == ThemeSelectionMode.Off)
                {
                    return FeatureValidationResult<DerivedPresentationSnapshot>.Success(new DerivedPresentationSnapshot(configuration, selection,
                        ThemePresentationState.NeutralOff, null, null, new FeatureDiagnostic("ThemeOff", "selection.mode")));
                }

                string id = selection.Mode == ThemeSelectionMode.Explicit ? selection.ThemeId : configuration.ThemeId;
                if (themes == null || !ReferenceEquals(themes.Owner, _catalog))
                {
                    FeatureInputReader.Fail("ThemeCatalogMismatch", "themes", id);
                }

                ThemeDefinitionSnapshot theme;
                if (themes.Themes.TryGetValue(id, out theme))
                {
                    return FeatureValidationResult<DerivedPresentationSnapshot>.Success(new DerivedPresentationSnapshot(configuration, selection,
                        ThemePresentationState.Themed, theme, id, null));
                }

                if (selection.Mode == ThemeSelectionMode.Explicit)
                {
                    FeatureInputReader.Fail("MissingExplicitTheme", "selection.themeId", id);
                }

                return FeatureValidationResult<DerivedPresentationSnapshot>.Success(new DerivedPresentationSnapshot(configuration, selection,
                    ThemePresentationState.NeutralUnassigned, null, id, new FeatureDiagnostic("ThemeUnassigned", "configuration.themeId", id)));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<DerivedPresentationSnapshot>.Failure(error.Diagnostic);
            }
        }
    }
}
