using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeSchemaV2Tests
    {
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)]
        [TestCase(6)] [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(11)]
        [TestCase(12)] [TestCase(13)] [TestCase(14)] [TestCase(15)] [TestCase(16)] [TestCase(17)]
        [TestCase(18)] [TestCase(19)] [TestCase(20)] [TestCase(21)] [TestCase(22)] [TestCase(23)]
        [TestCase(24)] [TestCase(25)] [TestCase(26)] [TestCase(27)] [TestCase(28)] [TestCase(29)]
        public void DesignedDescriptorCases_UseProductionValidatorsAndPreserveInputs(int index)
        {
            var fixture = ThemeV2TestData.Fixtures(); var row = (Dictionary<string, object>)((object[])fixture["cases"])[index];
            var model = (Dictionary<string, object>)((Dictionary<string, object>)fixture["bases"])[(string)row["base"]];
            foreach (var patch in (object[])row["patches"]) { ThemeV2TestData.Patch(model, (Dictionary<string, object>)patch); }
            string before = FixtureJson.Snapshot(model); string actual;
            if (index == 5)
            {
                var result = new PresentationPackageValidator().Validate(model["manifest"]); actual = result.IsValid ? "None" : result.Error.Code;
            }
            else
            {
                var theme = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(model["theme"]);
                actual = theme.IsValid ? "None" : theme.Error.Code;
                if (theme.IsValid && model["catalog"] != null)
                { var result = new ThemeAssetCatalogValidator().Validate(model["catalog"], theme.Value); actual = result.IsValid ? "None" : result.Error.Code; }
            }
            Assert.That(actual, Is.EqualTo(((Dictionary<string, object>)row["expected"])["diagnostic"]), (string)row["name"]);
            Assert.That(FixtureJson.Snapshot(model), Is.EqualTo(before));
        }
        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void DesignedRawFixtures_UseStrictCodecThenVersionValidator(int index)
        {
            var row = (Dictionary<string, object>)((object[])ThemeV2TestData.Fixtures()["rawCodecFixtures"])[index];
            var parsed = new PresentationDataCodec().Decode(PresentationDocumentKind.Theme, Encoding.UTF8.GetBytes((string)row["raw"]));
            var result = parsed.IsValid ? new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(parsed.Value) : FeatureValidationResult<ThemeDefinitionSnapshot>.Failure(parsed.Error);
            Assert.That(result.IsValid, Is.False); Assert.That(result.Error.Code, Is.EqualTo(row["expected"]));
        }
        [Test]
        public void FullV2_EncodesAllKindsAndDetachedCatalogFingerprintIgnoresEntryOrder()
        {
            var source = ThemeV2TestData.Base("v2full"); var theme = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(source["theme"]).Value;
            var codec = new PresentationDataCodec(); var reopened = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(codec.Parse(PresentationDocumentKind.Theme, codec.EncodeTheme(theme).Value).Value);
            Assert.That(reopened.IsValid, Is.True); Assert.That(reopened.Value.Roles.Count, Is.EqualTo(14)); Assert.That(reopened.Value.AssetReferences.Count, Is.EqualTo(9));
            var validator = new ThemeAssetCatalogValidator(); var first = validator.Validate(source["catalog"], theme);
            Assert.That(first.IsValid, Is.True, first.Error == null ? "" : first.Error.Code);
            var raw = (Dictionary<string, object>)source["catalog"]; Array.Reverse((object[])raw["entries"]);
            Assert.That(validator.Validate(raw, theme).Value.Fingerprint, Is.EqualTo(first.Value.Fingerprint));
            raw["entries"] = new object[0]; Assert.That(first.Value.Entries.Count, Is.EqualTo(9));
        }
        [TestCase("0")] [TestCase("01")] [TestCase("+1")] [TestCase("-0")] [TestCase("9223372036854775808")]
        public void Catalog_FileIdentifiersAreCanonicalNonzeroInt64Strings(string token)
        {
            var source = ThemeV2TestData.Base("v2full");
            ThemeV2TestData.Patch(source, new Dictionary<string, object> { { "path", "catalog.entries.0.reference.fileId" }, { "value", token } });
            ThemeTestData.Error(new ThemeAssetCatalogValidator().Validate(source["catalog"], ThemeV2TestData.Theme()), "InvalidThemeAssetReference");
        }
        [TestCase(PresentationDocumentKind.ThemeAssets, 131072, 12)]
        public void DescriptorCodec_EnforcesItsOwnCharacterAndDepthBudgets(PresentationDocumentKind kind, int characters, int depth)
        {
            var codec = new PresentationDataCodec(); Assert.That(codec.Parse(kind, "{}" + new string(' ', characters - 2)).IsValid, Is.True);
            ThemeTestData.Error(codec.Parse(kind, "{}" + new string(' ', characters - 1)), "PresentationJsonBudgetExceeded");
            string nested = "0"; for (int i = 1; i < depth; i++) { nested = "[" + nested + "]"; }
            Assert.That(codec.Parse(kind, "{\"x\":" + nested + "}").IsValid, Is.True);
            ThemeTestData.Error(codec.Parse(kind, "{\"x\":[" + nested + "]}"), "PresentationJsonBudgetExceeded");
        }
        [Test]
        public void Catalog_ConflictingSourceHashesAndSelfDependencyFailWithoutPartialSnapshot()
        {
            var source = ThemeV2TestData.Base("v2full"); var raw = (Dictionary<string, object>)source["catalog"];
            var entry = (Dictionary<string, object>)((object[])raw["entries"])[0];
            entry["dependencies"] = new object[] { entry["reference"] };
            // A sprite cannot declare another Sprite dependency, even if it is self-referential.
            Assert.That(new ThemeAssetCatalogValidator().Validate(raw, ThemeV2TestData.Theme()).IsValid, Is.False);
            source = ThemeV2TestData.Base("v2full");
            var entries = (object[])((Dictionary<string, object>)source["catalog"])["entries"];
            var original = (Dictionary<string, object>)((Dictionary<string, object>)entries[0])["reference"];
            var conflict = (Dictionary<string, object>)((Dictionary<string, object>)entries[2])["reference"];
            conflict["guid"] = original["guid"]; conflict["sha256"] = new string('B', 64);
            ThemeTestData.Error(new ThemeAssetCatalogValidator().Validate(source["catalog"], ThemeV2TestData.Theme()), "ConflictingThemeAssetReference");
        }
        [TestCase(64, true)] [TestCase(65, false)]
        public void Catalog_EntryBudgetAcceptsBoundaryThenRejectsOverflow(int count, bool valid)
        {
            var rows = new object[count];
            for (int i = 0; i < count; i++)
            {
                rows[i] = new Dictionary<string, object> { { "key", "asset-" + (char)('a' + i / 26) + (char)('a' + i % 26) }, { "kind", "sprite" },
                    { "reference", Reference("UnityEngine.Sprite", 1) }, { "dependencies", new object[0] } };
            }
            var raw = new Dictionary<string, object> { { "catalogSchema", 2 }, { "themeId", "theme-0001" }, { "themeRevision", 1 }, { "entries", rows }, { "effectSettings", new object[0] } };
            var result = new ThemeAssetCatalogValidator().Validate(raw, ThemeV2TestData.Theme("v2minimal"));
            Assert.That(result.IsValid, Is.EqualTo(valid)); if (!valid) { Assert.That(result.Error.Code, Is.EqualTo("ThemeCatalogBudgetExceeded")); }
        }
        [TestCase(16, true)] [TestCase(17, false)]
        public void Catalog_PerEntryDependencyBudgetIsEnforced(int count, bool valid)
        {
            var dependencies = new object[count]; for (int i = 0; i < count; i++) { dependencies[i] = Reference("UnityEngine.Texture2D", i + 2); }
            var entry = new Dictionary<string, object> { { "key", "icon" }, { "kind", "sprite" }, { "reference", Reference("UnityEngine.Sprite", 1) }, { "dependencies", dependencies } };
            var raw = new Dictionary<string, object> { { "catalogSchema", 2 }, { "themeId", "theme-0001" }, { "themeRevision", 1 }, { "entries", new object[] { entry } }, { "effectSettings", new object[0] } };
            var result = new ThemeAssetCatalogValidator().Validate(raw, ThemeV2TestData.Theme("v2minimal"));
            Assert.That(result.IsValid, Is.EqualTo(valid)); if (!valid) { Assert.That(result.Error.Code, Is.EqualTo("ThemeDependencyBudgetExceeded")); }
        }
        private static Dictionary<string, object> Reference(string type, int id)
        { return new Dictionary<string, object> { { "guid", "00000000000000000000000000000001" }, { "fileId", id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, { "typeName", type }, { "sha256", new string('A', 64) } }; }
    }
}
