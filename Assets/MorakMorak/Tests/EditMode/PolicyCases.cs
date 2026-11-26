using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public static class PolicyCases
    {
        public static IEnumerable Numeric
        {
            get
            {
                return Cases("NumericPolicyCases.json", "Numeric");
            }
        }

        public static IEnumerable Time
        {
            get
            {
                return Cases("TimePolicyCases.json", "Time");
            }
        }

        public static IEnumerable Identifier
        {
            get
            {
                return Cases("IdentifierPolicyCases.json", "Identifier");
            }
        }

        private static IEnumerable Cases(string file, string group)
        {
            Dictionary<string, object> fixture = Read("Tools/Validation/Fixtures/" + file);
            HashSet<string> usedNames = new HashSet<string>(StringComparer.Ordinal);
            int caseNumber = 0;
            foreach (object raw in (object[])fixture["cases"])
            {
                caseNumber++;
                Dictionary<string, object> document = (Dictionary<string, object>)raw;
                string name = Text(document, "id") ?? Text(document, "name");
                string outcome = Text(document, "error") ?? "ExpectedValue";
                string baseName = group + "_" + Regex.Replace(name, "[^a-zA-Z0-9]+", "_") + "_" + outcome;
                string uniqueName = baseName;
                int suffix = 0;
                while (!usedNames.Add(uniqueName))
                {
                    suffix++;
                    uniqueName = baseName + "_Case" + caseNumber.ToString("D3", CultureInfo.InvariantCulture) + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                }
                yield return new TestCaseData(document).SetName(uniqueName);
            }
        }

        internal static Dictionary<string, object> Read(string relative)
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return (Dictionary<string, object>)FixtureJson.Parse(File.ReadAllText(Path.Combine(project, relative)));
        }

        internal static object Get(IDictionary<string, object> value, string key)
        {
            object result;
            return value.TryGetValue(key, out result) ? result : null;
        }

        internal static string Text(IDictionary<string, object> value, string key)
        {
            object result = Get(value, key);
            return result == null ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
        }

        internal static Dictionary<string, object> Object(object value)
        {
            return (Dictionary<string, object>)value;
        }

        internal static void AssertCase(Dictionary<string, object> document, Func<string> evaluate)
        {
            string before = FixtureJson.Snapshot(document);
            string error = Text(document, "error");
            try
            {
                if (error == null)
                {
                    Assert.That(evaluate(), Is.EqualTo(Text(document, "expected")));
                }
                else
                {
                    MorakMorak.Contracts.PolicyException caught = Assert.Throws<MorakMorak.Contracts.PolicyException>(() => evaluate());
                    Assert.That(caught.Code, Is.EqualTo(error));
                }
            }
            finally
            {
                Assert.That(FixtureJson.Snapshot(document), Is.EqualTo(before), "Input document changed");
            }
        }
    }
}
