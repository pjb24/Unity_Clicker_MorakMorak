using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    internal static class ThemeValueReader
    {
        internal static Dictionary<string, object> Object(object value, string field, params string[] fields)
        {
            Dictionary<string, object> result = FeatureInputReader.Object(value, field, true, fields);
            List<string> names = new List<string>(result.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (string name in names)
            {
                if (Array.IndexOf(fields, name) < 0)
                {
                    FeatureInputReader.Fail("UnknownThemeField", field + "." + name);
                }
            }

            return result;
        }

        internal static string RegisteredId(object value, string field, FeatureCatalog catalog)
        {
            string id = FeatureInputReader.Identifier(value, "theme", field, catalog.IdentifierRules);
            if (!catalog.Identifiers.HasTheme(id))
            {
                FeatureInputReader.Fail("UnknownTheme", field, id);
            }

            return id;
        }

        internal static string Index(string field, int index)
        {
            return field + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
        }

        // Bounds detached value graphs, including cycles, before schema-specific inspection.
        // Actual serialized byte/character limits and duplicate JSON keys belong to the codec.
        internal static void CheckBudget(object value, string field, int maximumCharacters, int maximumDepth, int maximumNodes = ThemeValidationLimits.MaximumValueNodes)
        {
            DefinitionValueBudget.CheckBudget(value, field, maximumCharacters, maximumDepth, maximumNodes,
                "ThemeValueBudgetExceeded", "InvalidThemeUnicode");
        }

        internal static FeatureDiagnostic WithTarget(FeatureDiagnostic diagnostic, string targetId)
        {
            return new FeatureDiagnostic(diagnostic.Code, diagnostic.Field, diagnostic.TargetId ?? targetId,
                diagnostic.CauseId, diagnostic.DependencyPath, diagnostic.Revision, diagnostic.Details);
        }
    }
}
