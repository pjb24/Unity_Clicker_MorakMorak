using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeDefinitionValidatorTests
    {
        private FeatureCatalog _catalog;
        private ThemeDefinitionValidator _validator;

        [SetUp]
        public void SetUp()
        {
            _catalog = ThemeTestData.Catalog();
            _validator = new ThemeDefinitionValidator(_catalog);
        }

        [Test]
        public void Validate_MinimalDefinition_PreservesExactChannelsAndSortedRoles()
        {
            ThemeDefinitionSnapshot value = Valid(ThemeTestData.Definition());
            Assert.That(value.Schema, Is.EqualTo(1));
            Assert.That(value.ThemeId, Is.EqualTo("theme-0001"));
            Assert.That(value.Revision, Is.EqualTo(1));
            Assert.That(value.Roles.Keys, Is.EqualTo(new[] { "accent", "action-label", "background", "foreground", "title" }));
            Assert.That(value.Roles["title"].Value, Is.EqualTo("Title"));
            ThemeRgba color = value.Roles["foreground"].Color;
            Assert.That(new[] { color.Red, color.Green, color.Blue, color.Alpha }, Is.EqualTo(new byte[] { 20, 44, 70, 255 }));
            Assert.That(value.Roles["title"].Color, Is.Null);
            Assert.That(value.AssetReferences, Is.Empty);
        }

        [Test]
        public void Validate_SevenRoles_ReturnsTypedReferencesWithoutResolvingAssets()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-sound", "audio", "request-tone"), ThemeTestData.Role("action-icon", "sprite", "request-icon"));
            ThemeDefinitionSnapshot value = Valid(input);
            Assert.That(value.Roles.Count, Is.EqualTo(7));
            Assert.That(value.AssetReferences[0].Key, Is.EqualTo("action-icon"));
            Assert.That(value.AssetReferences[0].Kind, Is.EqualTo(ThemeRoleKind.Sprite));
            Assert.That(value.AssetReferences[0].Value, Is.EqualTo("request-icon"));
            Assert.That(value.AssetReferences[1].Kind, Is.EqualTo(ThemeRoleKind.Audio));
        }

        [TestCase("themeSchema")]
        [TestCase("themeId")]
        [TestCase("themeRevision")]
        [TestCase("roles")]
        public void Validate_MissingRootField_ReturnsOriginalFieldWithoutCandidate(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            input.Remove(field);
            ThemeTestData.Error(_validator.Validate(input), "MissingField", "theme." + field);
            Assert.That(input.ContainsKey(field), Is.False);
        }

        [TestCase("themeSchema", 2, "UnsupportedThemeSchema")]
        [TestCase("themeSchema", true, "InvalidVersion")]
        [TestCase("themeSchema", "1", "InvalidVersion")]
        [TestCase("themeRevision", 0, "InvalidVersion")]
        [TestCase("themeRevision", -1, "InvalidVersion")]
        [TestCase("themeRevision", true, "InvalidVersion")]
        [TestCase("themeRevision", null, "InvalidVersion")]
        [TestCase("themeRevision", 2147483648L, "InvalidVersion")]
        public void Validate_InvalidVersion_RejectsRatherThanCoercing(string field, object value, string code)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            input[field] = value;
            ThemeTestData.Error(_validator.Validate(input), code, "theme." + field);
            Assert.That(input[field], Is.EqualTo(value));
        }

        [Test]
        public void Validate_ExactNumberTokensAndMaximumRevision_KeepIntegerContract()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            input["themeRevision"] = int.MaxValue;
            Assert.That(Valid(input).Revision, Is.EqualTo(2147483647));
            input["themeRevision"] = 1L;
            Assert.That(Valid(input).Revision, Is.EqualTo(1));
            foreach (string token in new[] { "1.0", "1e0", "9223372036854775808" })
            {
                input["themeRevision"] = new ConfigurationJsonNumber(token);
                ThemeTestData.Error(_validator.Validate(input), "InvalidVersion", "theme.themeRevision");
            }
        }

        [TestCase("theme-0000", "InvalidIdentifier")]
        [TestCase("theme-1", "InvalidIdentifier")]
        [TestCase("theme-00001", "InvalidIdentifier")]
        [TestCase("Theme-0001", "InvalidIdentifier")]
        [TestCase(" theme-0001", "InvalidIdentifier")]
        [TestCase("theme-０００１", "InvalidIdentifier")]
        [TestCase("resource-0001", "InvalidIdentifier")]
        [TestCase("theme-9999", "UnknownTheme")]
        public void Validate_UnregisteredOrNoncanonicalId_RejectsWithoutNormalization(string id, string code)
        {
            ThemeTestData.Error(_validator.Validate(ThemeTestData.Definition(id)), code, "theme.themeId");
        }

        [TestCase(0, "title")]
        [TestCase(1, "action-label")]
        [TestCase(2, "background")]
        [TestCase(3, "foreground")]
        [TestCase(4, "accent")]
        public void Validate_MissingRequiredRole_ReportsThemeAndRole(int index, string key)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            List<object> rows = new List<object>((object[])input["roles"]);
            rows.RemoveAt(index);
            input["roles"] = rows.ToArray();
            FeatureValidationResult<ThemeDefinitionSnapshot> result = _validator.Validate(input);
            ThemeTestData.Error(result, "MissingThemeRole", "theme.roles");
            Assert.That(result.Error.TargetId, Is.EqualTo("theme-0001"));
            Assert.That(result.Error.CauseId, Is.EqualTo(key));
            Assert.That(rows.Count, Is.EqualTo(4));
        }

        [TestCase("key")]
        [TestCase("kind")]
        [TestCase("value")]
        public void Validate_MissingRoleField_ReportsSourceIndex(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.RoleAt(input, 2).Remove(field);
            ThemeTestData.Error(_validator.Validate(input), "MissingField", "theme.roles[2]." + field);
        }

        [Test]
        public void Validate_DuplicateRole_RejectsInsteadOfOverwriting()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("title", "text", "Replacement"));
            ThemeTestData.Error(_validator.Validate(input), "DuplicateThemeRole", "theme.roles[5].key");
            Assert.That(ThemeTestData.RoleAt(input, 0)["value"], Is.EqualTo("Title"));
        }

        [TestCase("Title", "text", "UnknownThemeRole", "key")]
        [TestCase("price", "text", "UnknownThemeRole", "key")]
        [TestCase("title", "Text", "ThemeRoleKindMismatch", "kind")]
        [TestCase("title", "color", "ThemeRoleKindMismatch", "kind")]
        [TestCase("title", "audio", "ThemeRoleKindMismatch", "kind")]
        public void Validate_WrongRoleOrKind_ReportsOriginalRow(string key, string kind, string code, string field)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.RoleAt(input, 0)["key"] = key;
            ThemeTestData.RoleAt(input, 0)["kind"] = kind;
            ThemeTestData.Error(_validator.Validate(input), code, "theme.roles[0]." + field);
        }

        [TestCase("price")]
        [TestCase("production")]
        [TestCase("probability")]
        [TestCase("featureFlags")]
        [TestCase("saveKey")]
        [TestCase("contents")]
        public void Validate_BehaviorFieldAtRootOrRole_RejectsAndPreservesInput(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            input[field] = 7;
            ThemeTestData.Error(_validator.Validate(input), "UnknownThemeField", "theme." + field);
            Assert.That(input[field], Is.EqualTo(7));
            input.Remove(field);
            ThemeTestData.RoleAt(input, 0)[field] = 8;
            ThemeTestData.Error(_validator.Validate(input), "UnknownThemeField", "theme.roles[0]." + field);
            Assert.That(ThemeTestData.RoleAt(input, 0)[field], Is.EqualTo(8));
        }

        [TestCase("#142c46FF")]
        [TestCase("#142C46")]
        [TestCase("#142C4600")]
        [TestCase("#142C46FE")]
        [TestCase("#GG2C46FF")]
        [TestCase(" #142C46FF")]
        public void Validate_InvalidColor_RejectsWithoutRoundingOrNormalization(string color)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.RoleAt(input, 3)["value"] = color;
            ThemeTestData.Error(_validator.Validate(input), "InvalidThemeColor", "theme.roles[3].value");
        }

        [TestCase(1, true)]
        [TestCase(256, true)]
        [TestCase(257, false)]
        public void Validate_TextLengthBoundary_MatchesContract(int length, bool valid)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.RoleAt(input, 0)["value"] = new string('x', length);
            if (valid)
            {
                Assert.That(Valid(input).Roles["title"].Value.Length, Is.EqualTo(length));
            }
            else
            {
                ThemeTestData.Error(_validator.Validate(input), "InvalidThemeText", "theme.roles[0].value");
            }
        }

        [TestCase("", "InvalidShape")]
        [TestCase("  ", "InvalidShape")]
        [TestCase("a\0b", "InvalidThemeText")]
        [TestCase("a\r\nb", "InvalidThemeText")]
        [TestCase("a\rb", "InvalidThemeText")]
        public void Validate_InvalidText_RejectsRatherThanRepairing(string text, string code)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.RoleAt(input, 0)["value"] = text;
            ThemeTestData.Error(_validator.Validate(input), code, "theme.roles[0].value");
        }

        [Test]
        public void Validate_UnicodeAndLf_PreservesLiteralTextButRejectsUnpairedSurrogates()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            string text = "한글\n\t\U0001F600<b>literal</b>";
            ThemeTestData.RoleAt(input, 0)["value"] = text;
            Assert.That(Valid(input).Roles["title"].Value, Is.EqualTo(text));
            foreach (string invalid in new[] { "\uD800", "\uDC00", "\uD800x" })
            {
                ThemeTestData.RoleAt(input, 0)["value"] = invalid;
                ThemeTestData.Error(_validator.Validate(input), "InvalidThemeUnicode", "theme.roles[0].value");
            }

            foreach (char newline in new[] { '\v', '\f', '\u0085', '\u2028', '\u2029' })
            {
                ThemeTestData.RoleAt(input, 0)["value"] = "a" + newline + "b";
                ThemeTestData.Error(_validator.Validate(input), "InvalidThemeText", "theme.roles[0].value");
            }
        }

        [TestCase("request-icon")]
        [TestCase("x")]
        [TestCase("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijkl")]
        public void Validate_ValidAssetKey_PreservesReference(string key)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", key));
            Assert.That(Valid(input).AssetReferences[0].Value, Is.EqualTo(key));
        }

        [TestCase("Icon")]
        [TestCase("../icon")]
        [TestCase("request--icon")]
        [TestCase("-icon")]
        [TestCase("icon-")]
        [TestCase("icon1")]
        [TestCase("icon_key")]
        [TestCase("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyzabcdefghijklm")]
        public void Validate_InvalidAssetKey_RejectsPathsAndNoncanonicalKeys(string key)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", key));
            ThemeTestData.Error(_validator.Validate(input), "InvalidThemeAssetKey", "theme.roles[5].value");
        }

        [Test]
        public void Validate_ConflictingReferenceKinds_RejectsBeforeAssetResolution()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "shared"), ThemeTestData.Role("action-sound", "audio", "shared"));
            ThemeTestData.Error(_validator.Validate(input), "ConflictingThemeAssetReference", "theme.roles[6].value");
        }

        [Test]
        public void Validate_EighthRole_RejectsEntireCandidate()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "icon"), ThemeTestData.Role("action-sound", "audio", "sound"), ThemeTestData.Role("title", "text", "extra"));
            ThemeTestData.Error(_validator.Validate(input), "ThemeRoleBudgetExceeded", "theme.roles");
        }

        [TestCase(65318, "UnknownThemeField")]
        [TestCase(65319, "ThemeValueBudgetExceeded")]
        public void Validate_DetachedCharacterBudgetBoundary_DistinguishesBudgetFromSchemaFailure(int padding, string code)
        {
            // The fixed valid fixture has 211 string units; the added key contributes 7.
            Dictionary<string, object> input = ThemeTestData.Definition();
            input["padding"] = new string('x', padding);
            ThemeTestData.Error(_validator.Validate(input), code, code == "UnknownThemeField" ? "theme.padding" : "theme");
        }

        [TestCase(7, "UnknownThemeField")]
        [TestCase(8, "ThemeValueBudgetExceeded")]
        public void Validate_ContainerDepthBoundary_BoundsBeforeInspectingUnknownField(int arrays, string code)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            object nested = 1;
            for (int index = 0; index < arrays; index++)
            {
                nested = new object[] { nested };
            }

            input["padding"] = nested;
            ThemeTestData.Error(_validator.Validate(input), code);
        }

        [Test]
        public void Validate_CyclicOrOversizedValueGraph_FailsWithoutRecursingIndefinitely()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            input["padding"] = input;
            ThemeTestData.Error(_validator.Validate(input), "ThemeValueBudgetExceeded");
            input["padding"] = new object[4096];
            ThemeTestData.Error(_validator.Validate(input), "ThemeValueBudgetExceeded");
            // The fixed definition has 25 nodes; padding adds one array plus its scalar entries.
            input["padding"] = new object[4070];
            ThemeTestData.Error(_validator.Validate(input), "UnknownThemeField", "theme.padding");
            input["padding"] = new object[4071];
            ThemeTestData.Error(_validator.Validate(input), "ThemeValueBudgetExceeded");
        }

        [TestCase("roles")]
        [TestCase("key")]
        [TestCase("kind")]
        [TestCase("value")]
        public void Validate_WrongValueType_FailsWithoutPartialResult(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            if (field == "roles")
            {
                input[field] = "not-an-array";
            }
            else
            {
                ThemeTestData.RoleAt(input, 0)[field] = true;
            }

            ThemeTestData.Error(_validator.Validate(input), "InvalidShape");
        }

        [Test]
        public void Validate_NullRootOrRole_ReportsShapeFailure()
        {
            ThemeTestData.Error(_validator.Validate(null), "InvalidShape", "theme");
            Dictionary<string, object> input = ThemeTestData.Definition();
            ((object[])input["roles"])[0] = null;
            ThemeTestData.Error(_validator.Validate(input), "InvalidShape", "theme.roles[0]");
        }

        [Test]
        public void Snapshot_SourceMutationAndCollectionWrites_CannotChangeValidatedValues()
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "request-icon"));
            ThemeDefinitionSnapshot value = Valid(input);
            ThemeTestData.RoleAt(input, 0)["value"] = "Changed";
            ThemeTestData.RoleAt(input, 5)["value"] = "changed-icon";
            ((object[])input["roles"])[3] = null;
            input["themeRevision"] = 2;
            Assert.That(value.Roles["title"].Value, Is.EqualTo("Title"));
            Assert.That(value.AssetReferences[0].Value, Is.EqualTo("request-icon"));
            Assert.That(value.Revision, Is.EqualTo(1));
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ThemeRoleValue>)value.Roles).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<ThemeRoleValue>)value.AssetReferences).Clear());
        }

        [TestCase("en-US")]
        [TestCase("tr-TR")]
        [TestCase("ko-KR")]
        public void Validate_InputOrderAndCulture_ProduceOrdinalSnapshotAndDiagnostics(string culture)
        {
            CultureInfo previous = CultureInfo.CurrentCulture;
            CultureInfo previousUi = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                Dictionary<string, object> input = ThemeTestData.Definition();
                Array.Reverse((object[])input["roles"]);
                ThemeDefinitionSnapshot value = Valid(input);
                Assert.That(value.Roles.Keys, Is.EqualTo(new[] { "accent", "action-label", "background", "foreground", "title" }));
                Assert.That(value.Roles["foreground"].Color.Blue, Is.EqualTo(70));
                input["z-extra"] = true;
                input["a-extra"] = true;
                ThemeTestData.Error(_validator.Validate(input), "UnknownThemeField", "theme.a-extra");
                ThemeTestData.Error(_validator.Validate(ThemeTestData.Definition("THEME-0001")), "InvalidIdentifier");
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
                CultureInfo.CurrentUICulture = previousUi;
            }
        }

        private ThemeDefinitionSnapshot Valid(object input)
        {
            FeatureValidationResult<ThemeDefinitionSnapshot> result = _validator.Validate(input);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + ":" + result.Error.Field);
            return result.Value;
        }
    }
}
