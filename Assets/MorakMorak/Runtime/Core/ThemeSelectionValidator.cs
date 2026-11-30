using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class ThemeSelectionValidator
    {
        private readonly FeatureCatalog _catalog;

        public ThemeSelectionValidator(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        // Null means the caller has established absence of a selection file, never a JSON null token.
        public FeatureValidationResult<ThemeSelectionSnapshot> Validate(object value)
        {
            try
            {
                if (value == null)
                {
                    return FeatureValidationResult<ThemeSelectionSnapshot>.Success(new ThemeSelectionSnapshot(1, ThemeSelectionMode.Configured, null, false));
                }

                ThemeValueReader.CheckBudget(value, "selection", ThemeValidationLimits.MaximumSelectionCharacters, ThemeValidationLimits.MaximumSelectionDepth);
                Dictionary<string, object> shape = FeatureInputReader.Object(value, "selection", true, "selectionSchema", "mode");
                int schema = FeatureInputReader.Version(shape["selectionSchema"], "selection.selectionSchema");
                if (schema != 1)
                {
                    FeatureInputReader.Fail("UnsupportedThemeSelectionSchema", "selection.selectionSchema");
                }

                string mode = FeatureInputReader.Text(shape["mode"], "selection.mode");
                ThemeSelectionMode selection;
                switch (mode)
                {
                    case "Configured": selection = ThemeSelectionMode.Configured; break;
                    case "Off": selection = ThemeSelectionMode.Off; break;
                    case "Explicit": selection = ThemeSelectionMode.Explicit; break;
                    default:
                        FeatureInputReader.Fail("UnknownThemeSelectionMode", "selection.mode");
                        return null;
                }

                ThemeValueReader.Object(shape, "selection", selection == ThemeSelectionMode.Explicit
                    ? new[] { "selectionSchema", "mode", "themeId" } : new[] { "selectionSchema", "mode" });
                string themeId = selection == ThemeSelectionMode.Explicit ? ThemeValueReader.RegisteredId(shape["themeId"], "selection.themeId", _catalog) : null;
                return FeatureValidationResult<ThemeSelectionSnapshot>.Success(new ThemeSelectionSnapshot(schema, selection, themeId, true));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<ThemeSelectionSnapshot>.Failure(error.Diagnostic);
            }
        }
    }
}
