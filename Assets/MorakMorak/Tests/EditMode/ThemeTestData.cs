using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    internal static class ThemeTestData
    {
        internal static FeatureCatalog Catalog()
        {
            FeatureValidationResult<FeatureCatalog> result = FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json"));
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        internal static Dictionary<string, object> Definition(string id = "theme-0001")
        {
            return new Dictionary<string, object>
            {
                { "themeSchema", 1 }, { "themeId", id }, { "themeRevision", 1 },
                { "roles", new object[]
                    {
                        Role("title", "text", "Title"), Role("action-label", "text", "Request"),
                        Role("background", "color", "#EAF4FFFF"), Role("foreground", "color", "#142C46FF"),
                        Role("accent", "color", "#8CBCE6FF")
                    }
                }
            };
        }

        internal static Dictionary<string, object> Role(string key, string kind, string value)
        {
            return new Dictionary<string, object> { { "key", key }, { "kind", kind }, { "value", value } };
        }

        internal static Dictionary<string, object> RoleAt(Dictionary<string, object> definition, int index)
        {
            return (Dictionary<string, object>)((object[])definition["roles"])[index];
        }

        internal static void AddRoles(Dictionary<string, object> definition, params object[] rows)
        {
            List<object> roles = new List<object>((object[])definition["roles"]);
            roles.AddRange(rows);
            definition["roles"] = roles.ToArray();
        }

        internal static Dictionary<string, object> Selection(string mode = "Configured", string id = null)
        {
            Dictionary<string, object> result = new Dictionary<string, object> { { "selectionSchema", 1 }, { "mode", mode } };
            if (id != null)
            {
                result.Add("themeId", id);
            }

            return result;
        }

        internal static FeatureConfigurationSnapshot Configuration(FeatureCatalog catalog, bool resource = true, string theme = "theme-0001")
        {
            Dictionary<string, object> definition = new Dictionary<string, object>
            {
                { "definitionSchema", 1 }, { "gameId", "game-0001" }, { "contentRevision", 1 }, { "themeId", theme },
                { "featureFlags", new object[]
                    {
                        new Dictionary<string, object> { { "id", "feature-0005" }, { "requested", resource } },
                        new Dictionary<string, object> { { "id", "feature-0006" }, { "requested", true } }
                    }
                },
                { "contents", new object[0] }
            };
            FeatureValidationResult<FeatureConfigurationSnapshot> result = new FeatureConfigurationValidator(catalog).Validate(
                definition, ImplementedFeatureRegistry.CreateProductSupport(), new FeatureItemRequirement[0], 1, 1);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        internal static void Error<T>(FeatureValidationResult<T> result, string code, string field = null) where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            if (field != null)
            {
                Assert.That(result.Error.Field, Is.EqualTo(field));
            }
        }
    }
}
