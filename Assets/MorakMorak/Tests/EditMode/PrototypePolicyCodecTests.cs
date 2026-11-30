using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypePolicyCodecTests
    {
        [TestCase("{\"x\":1,\"x\":2}", "DuplicateJsonKey")]
        [TestCase("{\"x\":{\"y\":1,\"y\":2}}", "DuplicateJsonKey")]
        [TestCase("{\"x\":1,}", "InvalidJson")]
        [TestCase("{\"x\":\"\\ud800\"}", "InvalidJson")]
        [TestCase("null", "InvalidShape")]
        [TestCase("", "InvalidJson")]
        public void MalformedOrDuplicateJson_RejectsWithoutCandidate(string text, string code)
        {
            FeatureValidationResult<object> result = new PrototypePolicyJsonCodec().Parse(text);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        }

        [TestCase("1.0")]
        [TestCase("1e0")]
        [TestCase("9223372036854775808")]
        public void NonIntegerSchemaTokens_AreNotRoundedOrCoerced(string token)
        {
            string text = PrototypePolicyTestData.FixtureText().Replace("\"prototypePolicySchema\": 1", "\"prototypePolicySchema\": " + token);
            FeatureValidationResult<object> parsed = new PrototypePolicyJsonCodec().Parse(text);
            Assert.That(parsed.IsValid, Is.True);
            Assert.That(PrototypePolicyTestData.Validator().Validate(parsed.Value).Error.Code, Is.EqualTo("InvalidVersion"));
        }

        [Test]
        public void JsonCharacterAndDepthBounds_RejectBeforeSemanticValidation()
        {
            PrototypePolicyJsonCodec codec = new PrototypePolicyJsonCodec();
            Assert.That(codec.Parse("{}".PadRight(PrototypePolicyLimits.MaximumCharacters)).IsValid, Is.True);
            FeatureValidationResult<object> tooLong = codec.Parse(new string(' ', PrototypePolicyLimits.MaximumCharacters + 1));
            Assert.That(tooLong.IsValid, Is.False);
            Assert.That(tooLong.Value, Is.Null);
            Assert.That(tooLong.Error.Code, Is.EqualTo("PrototypePolicyJsonBudgetExceeded"));
            foreach (string leaf in new[] { "{}", "[]", "0" })
            {
                // StrictJson starts the root at depth zero and rejects depth > MaximumDepth.
                string nested = leaf;
                for (int index = 0; index < PrototypePolicyLimits.MaximumDepth; index++)
                {
                    nested = "{\"x\":" + nested + "}";
                }

                Assert.That(codec.Parse(nested).IsValid, Is.True, "Leaf at the maximum depth: " + leaf);
                FeatureValidationResult<object> tooDeep = codec.Parse("{\"x\":" + nested + "}");
                Assert.That(tooDeep.IsValid, Is.False, "Leaf beyond the maximum depth: " + leaf);
                Assert.That(tooDeep.Value, Is.Null);
                Assert.That(tooDeep.Error.Code, Is.EqualTo("PrototypePolicyJsonBudgetExceeded"));
            }
        }

        [Test]
        public void JsonRootArrayOrScalar_IsNotAValidPolicy()
        {
            PrototypePolicyJsonCodec codec = new PrototypePolicyJsonCodec();
            foreach (string text in new[] { "[]", "[{}]", "true", "1", "\"policy\"" })
            {
                Assert.That(PrototypePolicyTestData.Validator().Validate(codec.Parse(text).Value).IsValid, Is.False);
            }
        }

        [Test]
        public void ActualFileAdapter_UsesExistingRootedStoreAndPolicyCodecWithoutWrites()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            PrototypePolicyFileReader reader = new PrototypePolicyFileReader(new ConfigurationFileStore(Path.Combine(project, "Assets/MorakMorak/Policies")));
            FeatureValidationResult<object> parsed = reader.Read("PrototypePolicy.json");
            Assert.That(parsed.IsValid, Is.True);
            Assert.That(PrototypePolicyTestData.Validator().Validate(parsed.Value).IsValid, Is.True);
            Assert.That(reader.Read("../PrototypePolicy.json").Error.Code, Is.EqualTo("InvalidConfigurationPath"));
            Assert.That(reader.Read("not-present.json").Error.Code, Is.EqualTo("ConfigurationFileNotFound"));
        }

        [TestCase("ConfigurationFileNotFound")]
        [TestCase("InvalidConfigurationEncoding")]
        [TestCase("ConfigurationReadFailed")]
        public void ReaderFailure_IsPropagatedWithoutDefaultPolicyOrCommit(string code)
        {
            ReadOnlyStore store = new ReadOnlyStore { ReadError = code };
            FeatureValidationResult<object> result = new PrototypePolicyFileReader(store).Read("policy.json");
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(store.Reads, Is.EqualTo(1));
            Assert.That(store.Commits, Is.EqualTo(0));
        }

        [Test]
        public void ReaderInvalidPolicyText_DoesNotCommitOrChangeSource()
        {
            ReadOnlyStore store = new ReadOnlyStore { Text = "{\"duplicate\":1,\"duplicate\":2}" };
            Assert.That(new PrototypePolicyFileReader(store).Read("policy.json").Error.Code, Is.EqualTo("DuplicateJsonKey"));
            Assert.That(store.Text, Is.EqualTo("{\"duplicate\":1,\"duplicate\":2}"));
            Assert.That(store.Commits, Is.EqualTo(0));
        }

        private sealed class ReadOnlyStore : IConfigurationStore
        {
            internal string ReadError;
            internal string Text = "{}";
            internal int Reads;
            internal int Commits;

            public FeatureValidationResult<ConfigurationFileSnapshot> Read(string key)
            {
                Reads++;
                if (ReadError != null)
                {
                    return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic(ReadError, key));
                }

                return FeatureValidationResult<ConfigurationFileSnapshot>.Success(new ConfigurationFileSnapshot(Text, "test-version"));
            }

            public FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string validatedText, string expectedVersion)
            {
                Commits++;
                throw new InvalidOperationException("The policy reader must never write.");
            }
        }
    }
}
