using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    internal static class PolicyProfileJson
    {
        private const string BudgetCode = "PolicyInputBudgetExceeded";

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly SavePolicyDocumentLimits DocumentLimits = SavePolicyDocumentLimits.Policy;
        private static readonly StrictJson.CollectionLimits CollectionLimits = new StrictJson.CollectionLimits(
            DocumentLimits.MaxValueNodes, DocumentLimits.MaxMembersPerObject, DocumentLimits.MaxItemsPerArray,
            DocumentLimits.MaxPropertyNameUtf16Units, DocumentLimits.MaxStringUtf16Units);

        internal static FeatureValidationResult<object> ParseDocument(string text)
        {
            if (text != null)
            {
                try
                {
                    // Count the transport BOM against the byte limit before removing it for JSON parsing.
                    if (text.Length > DocumentLimits.MaxDecodedUtf16Units || Utf8.GetByteCount(text) > DocumentLimits.MaxUtf8Bytes)
                    {
                        return Failure<object>("PolicyInputBudgetExceeded", "text");
                    }
                }
                catch (EncoderFallbackException)
                {
                    return Failure<object>("InvalidJson", "text");
                }
                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text.Substring(1);
                }
            }

            return StrictJson.Parse(text, DocumentLimits.MaxDecodedUtf16Units, DocumentLimits.MaxContainerDepth,
                BudgetCode, "#", containersOnly: true, collectionLimits: CollectionLimits, preserveNegativeZero: true);
        }

        internal static ExactValue ExactRatio(object value, string path)
        {
            var ratio = Object(value, path);
            Fields(ratio, path, "numericSchema", "numerator", "denominator");
            if (!(ratio["numericSchema"] is long schema) || schema != 1)
            {
                throw new InvalidField("UnsupportedNumericSchema", path + "/numericSchema");
            }
            string numerator = DecimalText(ratio["numerator"], path + "/numerator", false);
            string denominator = DecimalText(ratio["denominator"], path + "/denominator", true);
            try
            {
                return NumericSavePolicy.Restore(schema, numerator, denominator, new NumericBudget());
            }
            catch (PolicyException error)
            {
                throw new InvalidField(error.Code, path);
            }
        }

        internal static string DecimalText(object value, string path, bool positive)
        {
            string text = value as string;
            if (!NumericSavePolicy.IsCanonicalDecimal(text, positive))
            {
                throw new InvalidField("NonCanonical", path);
            }
            if (text.Length > ExactValue.MaximumDigits)
            {
                throw new InvalidField("NumericLimitExceeded", path);
            }
            return text;
        }

        internal static void CheckRules(object value)
        {
            const string path = "#/validationRules";
            var rules = ArrayValue(value, path);
            string[] names = { "id", "scope", "rule", "diagnostic" };
            for (int index = 0; index < rules.Length; index++)
            {
                string field = Item(path, index);
                var rule = Object(rules[index], field);
                Fields(rule, field, names);
                ScalarFields<string>(rule, field, names);
            }
        }

        internal static void ScalarGroup(Dictionary<string, object> value, string path, string[] strings, string[] flags, string[] integers)
        {
            var names = new List<string>(strings);
            names.AddRange(flags);
            names.AddRange(integers);
            Fields(value, path, names.ToArray());
            ScalarFields<string>(value, path, strings);
            ScalarFields<bool>(value, path, flags);
            ScalarFields<long>(value, path, integers);
        }

        internal static void ScalarFields<T>(Dictionary<string, object> value, string path, params string[] names)
        {
            foreach (string name in names)
            {
                Scalar<T>(value[name], Child(path, name));
            }
        }

        internal static void OptionalScalarFields<T>(Dictionary<string, object> value, string path, params string[] names)
        {
            foreach (string name in names)
            {
                if (value.TryGetValue(name, out object scalar))
                {
                    Scalar<T>(scalar, Child(path, name));
                }
            }
        }

        internal static void Scalar<T>(object value, string path)
        {
            if (!(value is T) || (value is string text && string.IsNullOrWhiteSpace(text)))
            {
                throw new InvalidField("InvalidShape", path);
            }
        }

        internal static string Text(object value, string path)
        {
            Scalar<string>(value, path);
            return (string)value;
        }

        internal static void TextArray(object value, string path)
        {
            var items = ArrayValue(value, path);
            for (int index = 0; index < items.Length; index++)
            {
                Text(items[index], Item(path, index));
            }
        }

        internal static void OptionalTextArray(Dictionary<string, object> value, string path, string name)
        {
            if (value.TryGetValue(name, out object array))
            {
                TextArray(array, Child(path, name));
            }
        }

        internal static int Version(Dictionary<string, object> value, string name, string path)
        {
            if (!(Required(value, name, path) is long version) || version < 1 || version > int.MaxValue)
            {
                throw new InvalidField("InvalidVersion", Child(path, name));
            }
            return (int)version;
        }

        internal static Dictionary<string, object> Object(object value, string path)
        {
            return value as Dictionary<string, object> ?? throw new InvalidField("InvalidShape", path);
        }

        internal static object[] ArrayValue(object value, string path)
        {
            return value as object[] ?? throw new InvalidField("InvalidShape", path);
        }

        internal static object Required(Dictionary<string, object> value, string name, string path)
        {
            if (!value.TryGetValue(name, out object field))
            {
                throw new InvalidField("MissingField", Child(path, name));
            }
            return field;
        }

        internal static void Fields(Dictionary<string, object> value, string path, params string[] required)
        {
            Fields(value, path, required, Array.Empty<string>());
        }

        internal static void Fields(Dictionary<string, object> value, string path, string[] required, string[] optional)
        {
            foreach (string name in required)
            {
                Required(value, name, path);
            }
            foreach (string name in value.Keys)
            {
                if (Array.IndexOf(required, name) < 0 && Array.IndexOf(optional, name) < 0)
                {
                    throw new InvalidField("UnknownField", Child(path, name));
                }
            }
        }

        internal static string Child(string path, string name)
        {
            return path + "/" + name.Replace("~", "~0").Replace("/", "~1");
        }

        internal static string Item(string path, int index)
        {
            return path + "/" + index.ToString(CultureInfo.InvariantCulture);
        }

        internal static FeatureValidationResult<T> Failure<T>(string code, string field) where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field));
        }

        internal sealed class InvalidField : Exception
        {
            internal readonly string Code;
            internal readonly string Field;

            internal readonly string Details;

            internal InvalidField(string code, string field, string details = null)
            {
                Code = code;
                Field = field;
                Details = details;
            }
        }
    }
}
