using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ConfigurationJsonCodecTests
    {
        [TestCase("{\"a\":1,\"a\":2}", "DuplicateJsonKey")]
        [TestCase("{\"x\":{\"a\":1,\"a\":2}}", "DuplicateJsonKey")]
        [TestCase("{\"a\":1,}", "InvalidJson")]
        [TestCase("[true,]", "InvalidJson")]
        [TestCase("01", "InvalidJson")]
        [TestCase("1e+", "InvalidJson")]
        [TestCase("+1", "InvalidJson")]
        [TestCase("true false", "InvalidJson")]
        [TestCase("{", "InvalidJson")]
        [TestCase("\"\\uD800\"", "InvalidJson")]
        [TestCase("\"\\uDC00\"", "InvalidJson")]
        [TestCase("\"\\x00\"", "InvalidJson")]
        [TestCase("\"raw\nnewline\"", "InvalidJson")]
        [TestCase("", "InvalidJson")]
        public void Parse_MalformedOrDuplicateJson_IsRejected(string text, string code)
        {
            ConfigurationTestData.Error(new ConfigurationJsonCodec().Parse(text), code);
        }

        [TestCase("1.0")]
        [TestCase("1e0")]
        [TestCase("9223372036854775808")]
        public void Parse_NonIntegerOrOversizedVersion_PreservesExactTokenAndCoreRejects(string token)
        {
            ConfigurationJsonCodec codec = new ConfigurationJsonCodec();
            string text = ConfigurationTestData.Definition().Replace("\"contentRevision\":1", "\"contentRevision\":" + token);
            FeatureValidationResult<object> parsed = codec.Parse(text);
            Assert.That(parsed.IsValid, Is.True);
            ConfigurationJsonNumber number = (ConfigurationJsonNumber)((IDictionary<string, object>)parsed.Value)["contentRevision"];
            Assert.That(number.Token, Is.EqualTo(token));
            ConfigurationTestData data = new ConfigurationTestData();
            ConfigurationTestData.Error(new FeatureConfigurationValidator(data.Catalog).Validate(parsed.Value, data.Support(), new FeatureItemRequirement[0], 1, 1), "InvalidVersion");
        }

        [Test]
        public void Parse_StringsEscapesUnicodeAndBooleans_AreExact()
        {
            FeatureValidationResult<object> parsed = new ConfigurationJsonCodec().Parse("{\"text\":\"a\\t\\n\\\"\\\\\\uD83D\\uDE00\",\"yes\":true,\"no\":false,\"nil\":null}");
            Assert.That(parsed.IsValid, Is.True);
            IDictionary<string, object> value = (IDictionary<string, object>)parsed.Value;
            Assert.That(value["text"], Is.EqualTo("a\t\n\"\\\uD83D\uDE00"));
            Assert.That(value["yes"], Is.EqualTo(true));
            Assert.That(value["no"], Is.EqualTo(false));
            Assert.That(value["nil"], Is.Null);
        }

        [Test]
        public void Encode_RoundTrip_PreservesParentOffChildOnExplicitOffAndMissingFlags()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationSnapshot source = data.Open(ConfigurationTestData.Workspace(), ConfigurationTestData.Definition(1, false, true, false)).Configuration;
            ConfigurationJsonCodec codec = new ConfigurationJsonCodec();
            string text = codec.Encode(source).Value;
            FeatureValidationResult<FeatureConfigurationSnapshot> result = new FeatureConfigurationValidator(data.Catalog).Validate(codec.Parse(text).Value, data.Support(), source.Items, 1, 1);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Features["feature-0005"].Requested, Is.False);
            Assert.That(result.Value.Features["feature-0007"].Requested, Is.True);
            Assert.That(result.Value.Features["feature-0030"].IsExplicit, Is.True);
            Assert.That(result.Value.Features["feature-0030"].Requested, Is.False);
            Assert.That(result.Value.Features["feature-0006"].IsExplicit, Is.False);
            Assert.That(((object[])((IDictionary<string, object>)codec.Parse(text).Value)["featureFlags"]).Length, Is.EqualTo(4));
            Assert.That(source.Features["feature-0007"].Requested, Is.True);
        }

        [Test]
        public void Parse_CaseDistinctKeys_AreNotMergedAndUnknownSchemaFieldFailsCore()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            string text = ConfigurationTestData.Definition().Replace("\"gameId\":\"game-0001\"", "\"gameId\":\"game-0001\",\"GameId\":\"game-0002\"");
            FeatureValidationResult<object> parsed = new ConfigurationJsonCodec().Parse(text);
            Assert.That(parsed.IsValid, Is.True);
            ConfigurationTestData.Error(new FeatureConfigurationValidator(data.Catalog).Validate(parsed.Value, data.Support(), new FeatureItemRequirement[0], 1, 1), "UnknownConfigurationField");
        }

        [Test]
        public void Codec_DepthAndLengthBudgets_AreExplicitFailures()
        {
            ConfigurationJsonCodec codec = new ConfigurationJsonCodec();
            ConfigurationTestData.Error(codec.Parse(new string ('[', 66) + "0" + new string (']', 66)), "ConfigurationJsonBudgetExceeded");
            ConfigurationTestData.Error(codec.Parse(new string (' ', ConfigurationJsonCodec.MaximumCharacters + 1)), "ConfigurationJsonBudgetExceeded");
        }

        [Test]
        public void Codec_TurkishCulture_DoesNotChangeVersionOrSelectionValues()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                ConfigurationTestData data = new ConfigurationTestData();
                FeatureConfigurationSnapshot source = data.Open(ConfigurationTestData.Workspace(), ConfigurationTestData.Definition(int.MaxValue)).Configuration;
                string encoded = new ConfigurationJsonCodec().Encode(source).Value;
                Assert.That(encoded, Does.Contain("\"contentRevision\":2147483647"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
