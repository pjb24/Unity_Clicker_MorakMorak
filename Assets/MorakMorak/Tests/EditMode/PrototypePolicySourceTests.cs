using System;
using System.IO;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypePolicySourceTests
    {
        [Test]
        public void FileAndInjectedTextAsset_ProvideSameByteVersionAndNoDefaultFallback()
        {
            string text = PrototypePolicyTestData.FixtureText();
            TextAsset asset = new TextAsset(text);
            try
            {
                var source = new PrototypePolicyTextAssetSource(asset, new PrototypePolicyJsonCodec(), "policy.json");
                var document = GameplayModelTestData.Valid(source.Read());
                Assert.That(document.Version, Is.EqualTo(PrototypeSupplyTestData.Hash(text)));
                Assert.That(document.Text, Is.EqualTo(text));
                UnityEngine.Object.DestroyImmediate(asset);
                ConfigurationTestData.Error(source.Read(), "MissingPrototypePolicyAsset");
            }
            finally { if (asset != null) { UnityEngine.Object.DestroyImmediate(asset); } }
        }

        [Test]
        public void AtomicPolicySave_ReopensExactValuesAndRejectsExternalWrites()
        {
            string root = Path.Combine(Path.GetTempPath(), "MorakMorakPolicy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string path = Path.Combine(root, "policy.json");
                File.WriteAllText(path, PrototypePolicyTestData.FixtureText(), new UTF8Encoding(false));
                var store = new ConfigurationFileStore(root);
                var model = new PrototypePolicyEditorModel(store, new PrototypePolicyJsonCodec(), PrototypePolicyTestData.Validator());
                GameplayModelTestData.Valid(model.Open("policy.json")); model.SetNumber("automation-0001", "basePrice", "25/2");
                Assert.That(model.Save().IsValid, Is.True);
                var reader = new PrototypePolicyFileReader(store, "policy.json");
                var document = GameplayModelTestData.Valid(reader.Read());
                Assert.That(PrototypePolicyTestData.Validator().Validate(document.Input).Value.Automations["automation-0001"].BasePrice.ToString(), Is.EqualTo("25/2"));
                Assert.That(document.Version, Is.EqualTo(store.Read("policy.json").Value.Version));
                model.SetNumber("automation-0001", "basePrice", "30");
                File.AppendAllText(path, "\n"); byte[] external = File.ReadAllBytes(path);
                ConfigurationTestData.Error(model.Save(), "ConfigurationWriteConflict");
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(external));
                Assert.That(File.Exists(path + ".lock"), Is.False);
                Assert.That(Directory.GetFiles(root, "*.tmp"), Is.Empty);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestCase("encoding", "InvalidConfigurationEncoding")]
        [TestCase("missing", "ConfigurationFileNotFound")]
        [TestCase("outside", "InvalidConfigurationPath")]
        [TestCase("oversized", "ConfigurationJsonBudgetExceeded")]
        public void FileSourceErrors_DoNotReturnPolicyOrModifyOriginal(string kind, string code)
        {
            string root = Path.Combine(Path.GetTempPath(), "MorakMorakPolicy-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string path = Path.Combine(root, "policy.json");
                byte[] bytes = kind == "oversized" ? new byte[4194305] : new byte[] { 255, 255 };
                File.WriteAllBytes(path, bytes);
                var reader = new PrototypePolicyFileReader(new ConfigurationFileStore(root), kind == "missing" ? "missing.json" : kind == "outside" ? "../policy.json" : "policy.json");
                ConfigurationTestData.Error(reader.Read(), code);
                Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Test]
        public void EncodeRoundTrip_PreservesAllExactValuesAndRejectsDuplicateOrUnknownFields()
        {
            PrototypePolicyJsonCodec codec = new PrototypePolicyJsonCodec();
            PrototypePolicySnapshot policy = PrototypePolicyTestData.Valid();
            string encoded = GameplayModelTestData.Valid(codec.Encode(policy));
            var restored = PrototypePolicyTestData.Validator().Validate(codec.Parse(encoded).Value);
            Assert.That(restored.IsValid, Is.True);
            Assert.That(restored.Value.Automations["automation-0001"].GrowthRatio.ToString(), Is.EqualTo("6/5"));
            Assert.That(restored.Value.Layout["centerWeight"].ToString(), Is.EqualTo("11/25"));
            Assert.That(codec.Parse("{\"x\":1,\"x\":2}").IsValid, Is.False);
            Assert.That(codec.EditNumber(encoded, "automation-0001", "not-a-number-field", "1", 2).IsValid, Is.False);
            Assert.That(codec.EditNumber(encoded, "automation-0099", "basePrice", "1", 2).IsValid, Is.False);
        }
    }
}
