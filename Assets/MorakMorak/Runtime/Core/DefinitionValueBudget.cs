using System;
using System.Collections.Generic;
using System.Globalization;

namespace MorakMorak.Core
{
    internal static class DefinitionValueBudget
    {
        internal static void CheckBudget(object value, string field, int maximumCharacters, int maximumDepth, int maximumNodes, string budgetCode, string unicodeCode)
        {
            int characters = 0;
            int nodes = 0;
            Visit(value, field, 0, maximumCharacters, maximumDepth, maximumNodes, budgetCode, unicodeCode, ref characters, ref nodes);
        }

        private static void Visit(object value, string field, int parentDepth, int maximumCharacters, int maximumDepth, int maximumNodes,
            string budgetCode, string unicodeCode, ref int characters, ref int nodes)
        {
            if (nodes == maximumNodes)
            {
                FeatureInputReader.Fail(budgetCode, field);
            }

            nodes++;
            string text = value as string;
            if (text != null)
            {
                CountText(text, field, maximumCharacters, budgetCode, unicodeCode, ref characters);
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
                FeatureInputReader.Fail(budgetCode, field);
            }

            if (map != null)
            {
                if (map.Count > maximumNodes - nodes)
                {
                    FeatureInputReader.Fail(budgetCode, field);
                }

                List<string> keys = new List<string>(map.Keys);
                keys.Sort(StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    CountText(key, field, maximumCharacters, budgetCode, unicodeCode, ref characters);
                    Visit(map[key], field + "." + key, parentDepth + 1, maximumCharacters, maximumDepth, maximumNodes, budgetCode, unicodeCode, ref characters, ref nodes);
                }
            }
            else
            {
                if (array.Length > maximumNodes - nodes)
                {
                    FeatureInputReader.Fail(budgetCode, field);
                }

                for (int index = 0; index < array.Length; index++)
                {
                    Visit(array[index], field + "[" + index.ToString(CultureInfo.InvariantCulture) + "]", parentDepth + 1, maximumCharacters, maximumDepth, maximumNodes, budgetCode, unicodeCode, ref characters, ref nodes);
                }
            }
        }

        private static void CountText(string text, string field, int maximumCharacters, string budgetCode, string unicodeCode, ref int characters)
        {
            if (text.Length > maximumCharacters - characters)
            {
                FeatureInputReader.Fail(budgetCode, field);
            }

            characters += text.Length;
            for (int index = 0; index < text.Length; index++)
            {
                if (char.IsHighSurrogate(text[index]))
                {
                    if (index + 1 == text.Length || !char.IsLowSurrogate(text[index + 1]))
                    {
                        FeatureInputReader.Fail(unicodeCode, field);
                    }

                    index++;
                }
                else if (char.IsLowSurrogate(text[index]))
                {
                    FeatureInputReader.Fail(unicodeCode, field);
                }
            }
        }

    }
}
