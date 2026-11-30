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
            int characters = 0;
            int nodes = 0;
            Visit(value, field, 0, maximumCharacters, maximumDepth, maximumNodes, ref characters, ref nodes);
        }

        private static void Visit(object value, string field, int parentDepth, int maximumCharacters, int maximumDepth, int maximumNodes,
            ref int characters, ref int nodes)
        {
            if (nodes == maximumNodes)
            {
                FeatureInputReader.Fail("ThemeValueBudgetExceeded", field);
            }

            nodes++;
            string text = value as string;
            if (text != null)
            {
                CountText(text, field, maximumCharacters, ref characters);
                return;
            }

            IDictionary<string, object> map = value as IDictionary<string, object>;
            object[] array = value as object[];
            if (map == null && array == null)
            {
                return;
            }

            if (parentDepth == maximumDepth)
            {
                FeatureInputReader.Fail("ThemeValueBudgetExceeded", field);
            }

            if (map != null)
            {
                if (map.Count > maximumNodes - nodes)
                {
                    FeatureInputReader.Fail("ThemeValueBudgetExceeded", field);
                }

                List<string> keys = new List<string>(map.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    CountText(key, field, maximumCharacters, ref characters);
                    Visit(map[key], field + "." + key, parentDepth + 1, maximumCharacters, maximumDepth, maximumNodes, ref characters, ref nodes);
                }
            }
            else
            {
                if (array.Length > maximumNodes - nodes)
                {
                    FeatureInputReader.Fail("ThemeValueBudgetExceeded", field);
                }

                for (int index = 0; index < array.Length; index++)
                {
                    Visit(array[index], Index(field, index), parentDepth + 1, maximumCharacters, maximumDepth, maximumNodes, ref characters, ref nodes);
                }
            }
        }

        private static void CountText(string text, string field, int maximumCharacters, ref int characters)
        {
            if (text.Length > maximumCharacters - characters)
            {
                FeatureInputReader.Fail("ThemeValueBudgetExceeded", field);
            }

            characters += text.Length;
            for (int index = 0; index < text.Length; index++)
            {
                if (char.IsHighSurrogate(text[index]))
                {
                    if (index + 1 == text.Length || !char.IsLowSurrogate(text[index + 1]))
                    {
                        FeatureInputReader.Fail("InvalidThemeUnicode", field);
                    }

                    index++;
                }
                else if (char.IsLowSurrogate(text[index]))
                {
                    FeatureInputReader.Fail("InvalidThemeUnicode", field);
                }
            }
        }

        internal static FeatureDiagnostic WithTarget(FeatureDiagnostic diagnostic, string targetId)
        {
            return new FeatureDiagnostic(diagnostic.Code, diagnostic.Field, diagnostic.TargetId ?? targetId,
                diagnostic.CauseId, diagnostic.DependencyPath, diagnostic.Revision, diagnostic.Details);
        }
    }
}
