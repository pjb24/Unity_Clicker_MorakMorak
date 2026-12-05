using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;

namespace MorakMorak.Tests.EditMode
{
    internal static class ThemeV2TestData
    {
        internal static Dictionary<string, object> Fixtures() { return PolicyCases.Read("Tools/Validation/Fixtures/ThemeSchemaV2Cases.json"); }
        internal static Dictionary<string, object> Base(string name)
        { return (Dictionary<string, object>)((Dictionary<string, object>)Fixtures()["bases"])[name]; }
        internal static ThemeDefinitionSnapshot Theme(string name = "v2full")
        { return new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(Base(name)["theme"]).Value; }
        internal static void Patch(Dictionary<string, object> root, Dictionary<string, object> patch)
        {
            string[] parts = ((string)patch["path"]).Split('.'); object target = root, parent = null; string parentKey = null;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                parent = target; parentKey = parts[i];
                target = target is object[] ? ((object[])target)[int.Parse(parts[i], CultureInfo.InvariantCulture)] : ((Dictionary<string, object>)target)[parts[i]];
            }
            string key = parts[parts.Length - 1]; bool remove = patch.ContainsKey("remove") && (bool)patch["remove"];
            if (target is object[])
            {
                var rows = new List<object>((object[])target); int index = int.Parse(key, CultureInfo.InvariantCulture);
                if (remove) { rows.RemoveAt(index); } else { rows[index] = patch["value"]; }
                if (parent is object[]) { ((object[])parent)[int.Parse(parentKey, CultureInfo.InvariantCulture)] = rows.ToArray(); }
                else { ((Dictionary<string, object>)parent)[parentKey] = rows.ToArray(); }
            }
            else if (remove) { ((Dictionary<string, object>)target).Remove(key); }
            else { ((Dictionary<string, object>)target)[key] = patch["value"]; }
        }
        internal static string Text(int schema = 2, int revision = 1, string title = "Title")
        {
            var input = ThemeTestData.Definition(); input["themeSchema"] = schema; input["themeRevision"] = revision; ThemeTestData.RoleAt(input, 0)["value"] = title;
            var theme = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(input);
            return new PresentationDataCodec().EncodeTheme(theme.Value).Value;
        }
    }
}
