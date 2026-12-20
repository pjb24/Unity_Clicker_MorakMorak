using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    internal static class ProgressSaveFields
    {
        internal sealed class InvalidField : Exception
        {
            internal InvalidField(string code, string field) : base(code)
            {
                Diagnostic = new FeatureDiagnostic(code, field);
            }

            internal FeatureDiagnostic Diagnostic { get; }
        }

        internal static IDictionary<string, object> ReadObject(object value, string path, string invalidCode)
        {
            if (!(value is IDictionary<string, object> fields))
            {
                throw new InvalidField(invalidCode, path);
            }

            return fields;
        }

        internal static void CheckNames(IDictionary<string, object> fields, string path, string missingCode,
            string[] required, string optional = null)
        {
            var names = new HashSet<string>(fields.Keys, StringComparer.Ordinal);
            foreach (string name in required)
            {
                if (!names.Remove(name))
                {
                    throw new InvalidField(missingCode, path + "/" + name);
                }
            }

            if (optional != null)
            {
                names.Remove(optional);
            }

            foreach (string name in names)
            {
                throw new InvalidField("UnknownField", path + "/" + name.Replace("~", "~0").Replace("/", "~1"));
            }
        }

        internal static int ReadVersion(object value, string path, string invalidCode)
        {
            if (value is int number && number > 0)
            {
                return number;
            }

            if (value is long integer && integer > 0 && integer <= int.MaxValue)
            {
                return (int)integer;
            }

            throw new InvalidField(invalidCode, path);
        }
    }
}
