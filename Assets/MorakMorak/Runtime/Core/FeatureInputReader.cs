using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Parsed values only. JSON token parsing and duplicate object-key detection belong to the loader.
    internal static class FeatureInputReader
    {
        internal const int MaximumFeatures = FeatureGraphLimits.MaximumFeatures;
        internal const int MaximumItems = 4096;
        internal const int MaximumItemRequirements = 256;

        internal static Dictionary<string, object> Object(object value, string field, bool allowExtra, params string[] required)
        {
            IDictionary<string, object> source = value as IDictionary<string, object>;
            if (source == null)
            {
                Fail("InvalidShape", field);
            }

            Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> entry in source)
            {
                result.Add(entry.Key, entry.Value);
            }

            foreach (string name in required)
            {
                if (!result.ContainsKey(name))
                {
                    Fail("MissingField", field + "." + name);
                }
            }

            if (!allowExtra)
            {
                foreach (string name in result.Keys)
                {
                    if (Array.IndexOf(required, name) < 0)
                    {
                        Fail("UnknownConfigurationField", field + "." + name);
                    }
                }
            }

            return result;
        }

        internal static object[] ArrayValue(object value, string field)
        {
            object[] array = value as object[];
            if (array == null)
            {
                Fail("InvalidShape", field);
            }

            return array;
        }

        internal static string Text(object value, string field)
        {
            string text = value as string;
            if (string.IsNullOrWhiteSpace(text))
            {
                Fail("InvalidShape", field);
            }

            return text;
        }

        internal static int Version(object value, string field)
        {
            if (!(value is int || value is long))
            {
                Fail("InvalidVersion", field);
            }

            long number = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            if (number < 1 || number > int.MaxValue)
            {
                Fail("InvalidVersion", field);
            }

            return (int)number;
        }

        internal static string Identifier(object value, string kind, string field, IdentifierPolicy policy)
        {
            try
            {
                policy.Validate(value, kind);
            }
            catch (PolicyException error)
            {
                Fail(error.Code, field, value as string);
            }

            return (string)value;
        }

        internal static void Fail(string code, string field, string targetId = null, string causeId = null)
        {
            throw new InputError(new FeatureDiagnostic(code, field, targetId, causeId));
        }

        internal sealed class InputError : Exception
        {
            internal FeatureDiagnostic Diagnostic { get; }

            internal InputError(FeatureDiagnostic diagnostic) : base(diagnostic.Code)
            {
                Diagnostic = diagnostic;
            }
        }
    }
}
