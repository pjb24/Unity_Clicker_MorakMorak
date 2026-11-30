using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationCodecTests
    {
        private readonly PresentationDataCodec _codec = new PresentationDataCodec();
        [Test]
        public void Theme_EncodeParseValidate_RoundTripsRolesUnicodeAndExactRevision()
        {
            FeatureCatalog catalog = ThemeTestData.Catalog();
            Dictionary<string, object> input = ThemeTestData.Definition();
            input["themeRevision"] = int.MaxValue;
            ThemeTestData.RoleAt(input, 0)["value"] = "문구\n\"quoted\" \\ \U0001F600";
            ThemeDefinitionSnapshot theme = new ThemeDefinitionValidator(catalog).Validate(input).Value;
            string encoded = _codec.EncodeTheme(theme).Value;
            object parsed = _codec.Parse(PresentationDocumentKind.Theme, encoded).Value;
            FeatureValidationResult<ThemeDefinitionSnapshot> result = new ThemeDefinitionValidator(catalog).Validate(parsed);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Revision, Is.EqualTo(2147483647));
            Assert.That(result.Value.Roles["title"].Value, Is.EqualTo("문구\n\"quoted\" \\ \U0001F600"));
            Assert.That(result.Value.Roles["foreground"].Color.Blue, Is.EqualTo(70));
            Assert.That(_codec.EncodeTheme(result.Value).Value, Is.EqualTo(encoded));
        }

        [TestCase("Configured")]
        [TestCase("Off")]
        [TestCase("Explicit")]
        public void Selection_EncodeParseValidate_RoundTripsModes(string mode)
        {
            ThemeSelectionValidator validator = new ThemeSelectionValidator(ThemeTestData.Catalog());
            ThemeSelectionSnapshot source = validator.Validate(ThemeTestData.Selection(mode, mode == "Explicit" ? "theme-0002" : null)).Value;
            string encoded = _codec.EncodeSelection(source).Value;
            ThemeSelectionSnapshot reopened = validator.Validate(_codec.Decode(PresentationDocumentKind.Selection, Encoding.UTF8.GetBytes(encoded)).Value).Value;
            Assert.That(reopened.Mode.ToString(), Is.EqualTo(mode));
            Assert.That(reopened.ThemeId, Is.EqualTo(mode == "Explicit" ? "theme-0002" : null));
            Assert.That(reopened.IsSpecified, Is.True);
            Assert.That(encoded.Contains("themeId"), Is.EqualTo(mode == "Explicit"));
        }

        [TestCase("{\"a\":1,\"a\":2}", "DuplicateJsonKey")]
        [TestCase("{\"a\":1,\"\\u0061\":2}", "DuplicateJsonKey")]
        [TestCase("{\"a\":{\"x\":1,\"x\":2}}", "DuplicateJsonKey")]
        [TestCase("{\"a\":01}", "InvalidJson")]
        [TestCase("{\"a\":1,}", "InvalidJson")]
        [TestCase("{\"a\":[1,]}", "InvalidJson")]
        [TestCase("{\"a\":NaN}", "InvalidJson")]
        [TestCase("{}{}", "InvalidJson")]
        [TestCase("{\"a\":\"\\uD800\"}", "InvalidJson")]
        [TestCase("{\"a\":\"\\uDC00\"}", "InvalidJson")]
        [TestCase("null", "InvalidShape")]
        [TestCase("[]", "InvalidShape")]
        [TestCase("true", "InvalidShape")]
        [TestCase("\"Off\"", "InvalidShape")]
        public void Parser_MalformedOrNonObjectInput_FailsForEveryJsonKind(string text, string code)
        {
            foreach (PresentationDocumentKind kind in new[]{PresentationDocumentKind.Theme, PresentationDocumentKind.Selection, PresentationDocumentKind.Manifest, PresentationDocumentKind.Configuration})
            {
                ThemeTestData.Error(_codec.Parse(kind, text), code);
            }
        }

        [TestCase(PresentationDocumentKind.Theme, 65536)]
        [TestCase(PresentationDocumentKind.Selection, 4096)]
        [TestCase(PresentationDocumentKind.Manifest, 262144)]
        public void Parser_CharacterBoundary_AllowsExactSyntaxBudgetThenRejectsExtra(PresentationDocumentKind kind, int maximum)
        {
            string text = "{}" + new string (' ', maximum - 2);
            Assert.That(_codec.Parse(kind, text).IsValid, Is.True);
            ThemeTestData.Error(_codec.Parse(kind, text + " "), "PresentationJsonBudgetExceeded");
        }

        [TestCase(PresentationDocumentKind.Theme, 8)]
        [TestCase(PresentationDocumentKind.Selection, 4)]
        [TestCase(PresentationDocumentKind.Manifest, 8)]
        public void Parser_ContainerDepthBoundary_DoesNotCountScalarAsContainer(PresentationDocumentKind kind, int maximum)
        {
            string nested = "1";
            for (int index = 0; index < maximum - 1; index++)
            {
                nested = "[" + nested + "]";
            }

            Assert.That(_codec.Parse(kind, "{\"x\":" + nested + "}").IsValid, Is.True);
            ThemeTestData.Error(_codec.Parse(kind, "{\"x\":[" + nested + "]}"), "PresentationJsonBudgetExceeded");
        }

        [Test]
        public void Decoder_Utf8BomAndInvalidBytes_RespectByteBudgetAndHashRawBytes()
        {
            byte[] plain = Encoding.UTF8.GetBytes("{}");
            byte[] bom = {239, 187, 191, 123, 125};
            Assert.That(_codec.Decode(PresentationDocumentKind.Theme, bom).IsValid, Is.True);
            Assert.That(_codec.Hash(plain), Is.Not.EqualTo(_codec.Hash(bom)));
            ThemeTestData.Error(_codec.Decode(PresentationDocumentKind.Theme, new byte[]{255, 254, 123, 0}), "InvalidPresentationEncoding");
            ThemeTestData.Error(_codec.Decode(PresentationDocumentKind.Theme, new byte[262145]), "PresentationJsonBudgetExceeded");
            ThemeTestData.Error(_codec.Decode(PresentationDocumentKind.Selection, new byte[16385]), "PresentationJsonBudgetExceeded");
            ThemeTestData.Error(_codec.Parse(PresentationDocumentKind.Theme, "{\"x\":\"\uD800\"}"), "InvalidPresentationEncoding");
            Assert.That(_codec.Hash(Encoding.ASCII.GetBytes("abc")), Is.EqualTo("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"));
        }

        [Test]
        public void Parser_ExactNumberTokens_RejectedByPureVersionValidator()
        {
            ThemeDefinitionSnapshot source = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(ThemeTestData.Definition()).Value;
            string encoded = _codec.EncodeTheme(source).Value;
            foreach (string token in new[]{"1.0", "1e0", "true", "2147483648"})
            {
                object parsed = _codec.Parse(PresentationDocumentKind.Theme, encoded.Replace("\"themeRevision\":1", "\"themeRevision\":" + token)).Value;
                ThemeTestData.Error(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(parsed), "InvalidVersion", "theme.themeRevision");
            }
        }

        [Test]
        public void Codec_UnsupportedKindsAndVersionedWrites_DoNotSilentlyDowngrade()
        {
            ThemeTestData.Error(_codec.Parse(PresentationDocumentKind.ThemeAssets, "{}"), "UnsupportedPresentationDocumentKind");
            ThemeTestData.Error(_codec.Decode((PresentationDocumentKind)99, new byte[0]), "UnsupportedPresentationDocumentKind");
            ThemeTestData.Error(_codec.EncodeTheme(new ThemeDefinitionSnapshot(2, "theme-0001", 1, new ThemeRoleValue[0])), "UnsupportedThemeSchema");
            ThemeTestData.Error(_codec.EncodeSelection(new ThemeSelectionSnapshot(2, ThemeSelectionMode.Off, null, true)), "UnsupportedThemeSelectionSchema");
            ThemeTestData.Error(_codec.EncodeSelection(new ThemeSelectionSnapshot(1, ThemeSelectionMode.Off, "theme-0001", true)), "InvalidThemeSelection");
        }
    }
}
