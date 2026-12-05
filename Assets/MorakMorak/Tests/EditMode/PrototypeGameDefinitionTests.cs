using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeGameDefinitionTests
    {
        [Test]
        public void ActualProductSupply_BindsSamePolicyIdsAndEightDerivedItemsWithoutEnablingOptionalSupport()
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var source = new PrototypePolicyFileReader(new ConfigurationFileStore(PrototypeSupplyTestData.Project), "Assets/MorakMorak/Policies/PrototypePolicy.json");
            var loader = new PrototypeGameDefinitionLoader(new ConfigurationJsonCodec(), data.Validator);
            PrototypeGameDefinition result = GameplayModelTestData.Valid(loader.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(PrototypeSupplyTestData.Project, "Assets/MorakMorak/Configuration/PrototypeGame.json")), source,
                ImplementedFeatureRegistry.CreateProductSupport(), ConfigurationLifetime.Initializing));
            Assert.That(result.Configuration.Revision.GameId, Is.EqualTo("game-0003"));
            Assert.That(result.Policy.ResourceId, Is.EqualTo("resource-0001"));
            Assert.That(result.Configuration.Items.Count, Is.EqualTo(8));
            Assert.That(result.Configuration.Support.Count, Is.EqualTo(5));
            Assert.That(result.Configuration.Revision.PolicyRevision, Is.EqualTo(3));
            Assert.That(result.Policy.Revision, Is.EqualTo(new PrototypePolicyValidator(data.Configuration.Catalog).Validate(source.Read().Value.Input).Value.Revision));
            Assert.That(result.PresentationSelection.Mode, Is.EqualTo(ThemeSelectionMode.Off));
            Assert.That(result.PolicySourceVersion, Is.EqualTo(source.Read().Value.Version));
            Assert.That(result.DefinitionIdentity.Length, Is.EqualTo(64));
        }

        [Test]
        public void ChangedFractionalPolicy_IsUsedByPriceProductionAndStateFromOneBoundSnapshot()
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            string text = PrototypePolicyTestData.FixtureText();
            text = data.Codec.EditNumber(text, "automation-0001", "basePrice", "25", 2).Value;
            text = data.Codec.EditNumber(text, "automation-0001", "growthRatio", "3/2", 2).Value;
            text = data.Codec.EditNumber(text, "automation-0001", "production", "2/3", 2).Value;
            text = data.Codec.EditNumber(text, "automation-0001", "periodSeconds", "3/2", 2).Value;
            var definition = GameplayModelTestData.Valid(data.Validator.Bind(new ConfigurationJsonCodec().Parse(PrototypeSupplyTestData.ConfigurationText(2)).Value,
                data.Document(text), ImplementedFeatureRegistry.CreateProductSupport()));
            var row = definition.Policy.Automations["automation-0001"];
            Assert.That(PrototypePolicyMath.Price(row, 2, new NumericBudget()).ToString(), Is.EqualTo("225/4"));
            Assert.That(PrototypePolicyMath.Production(row, ExactValue.Zero, GameplayModelTestData.N("3"), 2, new NumericBudget()).Production.ToString(), Is.EqualTo("8/3"));
            Assert.That(definition.Policy.Automations["automation-0002"].BasePrice.ToString(), Is.EqualTo("100/1"));
        }

        [TestCase("same-policy-version", "PrototypePolicyRevisionConflict")]
        [TestCase("same-content-version", "ConfigurationRevisionConflict")]
        [TestCase("progress", "CompatibilityReviewRequired")]
        [TestCase("unknown-progress", "CompatibilityReviewRequired")]
        [TestCase("test-support", "TestFeatureSupportNotAllowed")]
        [TestCase("example-owner", "UnregisteredProductGame")]
        public void InvalidBindingOrCompatibility_DoesNotReplaceCurrent(string kind, string code)
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var loader = new PrototypeGameDefinitionLoader(new ConfigurationJsonCodec(), data.Validator);
            var source = new PrototypeSupplyTestData.Source { Document = data.Document() };
            var support = ImplementedFeatureRegistry.CreateProductSupport();
            PrototypeGameDefinition before = GameplayModelTestData.Valid(loader.Load(PrototypeSupplyTestData.ConfigurationText(), source, support, ConfigurationLifetime.Editing));
            string text = data.Codec.EditNumber(PrototypePolicyTestData.FixtureText(), "automation-0001", "basePrice", "25", kind == "same-policy-version" ? 1 : 2).Value;
            source.Document = data.Document(text);
            string config = PrototypeSupplyTestData.ConfigurationText(kind == "same-content-version" ? 1 : 2);
            if (kind == "example-owner")
            {
                config = config.Replace("game-0003", "game-0001");
            }
            if (kind == "test-support")
            {
                support = data.Configuration.Support();
            }
            var result = kind == "unknown-progress" ? new PrototypeGameDefinitionLoader(new ConfigurationJsonCodec(), data.Validator).Load(config, source, support, ConfigurationLifetime.Editing, true)
                : loader.Load(config, source, support, ConfigurationLifetime.Editing, kind == "progress");
            ConfigurationTestData.Error(result, code);
            Assert.That(loader.Current, Is.SameAs(before));
        }

        [TestCase(ConfigurationLifetime.Running)]
        [TestCase(ConfigurationLifetime.Suspended)]
        [TestCase(ConfigurationLifetime.Closing)]
        [TestCase(ConfigurationLifetime.Closed)]
        public void LiveSupplyRequests_AreRejectedBeforeReadingSource(ConfigurationLifetime lifetime)
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var source = new PrototypeSupplyTestData.Source { Document = data.Document() };
            ConfigurationTestData.Error(new PrototypeGameDefinitionLoader(new ConfigurationJsonCodec(), data.Validator).Load(
                PrototypeSupplyTestData.ConfigurationText(), source, ImplementedFeatureRegistry.CreateProductSupport(), lifetime), "LiveConfigurationChangeNotSupported");
            Assert.That(source.Reads, Is.Zero);
        }

        [Test]
        public void SameMeaningDifferentWhitespaceOrFractionSpelling_PreservesIdentityAndProgressCompatibility()
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var config = new ConfigurationJsonCodec().Parse(PrototypeSupplyTestData.ConfigurationText()).Value;
            PrototypeGameDefinition before = GameplayModelTestData.Valid(data.Validator.Bind(config, data.Document(), ImplementedFeatureRegistry.CreateProductSupport()));
            string text = "\n" + PrototypePolicyTestData.FixtureText().Replace("\"growthRatio\":\"6/5\"", "\"growthRatio\":\"1.2\"") + "\n";
            PrototypeGameDefinition after = GameplayModelTestData.Valid(data.Validator.Bind(config, data.Document(text), ImplementedFeatureRegistry.CreateProductSupport(), before, true));
            Assert.That(after.PolicyIdentity, Is.EqualTo(before.PolicyIdentity));
            Assert.That(after.DefinitionIdentity, Is.EqualTo(before.DefinitionIdentity));
            Assert.That(after.PolicySourceVersion, Is.Not.EqualTo(before.PolicySourceVersion));
        }

        [TestCase("missing")]
        [TestCase("extra")]
        [TestCase("wrong-resource")]
        public void ContentAndPolicyMismatch_IsRejectedWithoutPartialDefinition(string kind)
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var config = (Dictionary<string, object>)new ConfigurationJsonCodec().Parse(PrototypeSupplyTestData.ConfigurationText()).Value;
            var rows = new List<object>((object[])config["contents"]);
            if (kind == "missing")
            {
                rows.RemoveAt(3);
            }
            if (kind == "extra") { rows.Add(new Dictionary<string, object> { {"id", "resource-0002"}, {"references", new object[0]} }); }
            if (kind == "wrong-resource")
            {
                ((Dictionary<string, object>)((object[])((Dictionary<string, object>)rows[1])["references"])[0])["expectedKind"] = "automation";
            }
            config["contents"] = rows.ToArray();
            var result = data.Validator.Bind(config, data.Document(), ImplementedFeatureRegistry.CreateProductSupport());
            Assert.That(result.IsValid, Is.False); Assert.That(result.Value, Is.Null);
        }

        [Test]
        public void SourceFailureAndReentry_PreserveLastValidDefinitionAndInvokeSourceOncePerOuterCall()
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            var loader = new PrototypeGameDefinitionLoader(new ConfigurationJsonCodec(), data.Validator);
            var source = new PrototypeSupplyTestData.Source { Document = data.Document() };
            var config = PrototypeSupplyTestData.ConfigurationText(); var support = ImplementedFeatureRegistry.CreateProductSupport();
            var before = GameplayModelTestData.Valid(loader.Load(config, source, support, ConfigurationLifetime.Editing));
            source.Error = new FeatureDiagnostic("ConfigurationFileNotFound", "policy");
            ConfigurationTestData.Error(loader.Load(config, source, support, ConfigurationLifetime.Editing), "ConfigurationFileNotFound");
            Assert.That(loader.Current, Is.SameAs(before));
            source.Error = null;
            source.OnRead = () => ConfigurationTestData.Error(loader.Load(config, source, support, ConfigurationLifetime.Editing), "ConfigurationRequestInProgress");
            Assert.That(loader.Load(config, source, support, ConfigurationLifetime.Editing).IsValid, Is.True);
            Assert.That(source.Reads, Is.EqualTo(3));
        }

        [TestCase("duplicate")]
        [TestCase("unknown-version")]
        [TestCase("reused-demo")]
        public void InvalidProductRegistry_IsNotAccepted(string kind)
        {
            PrototypeSupplyTestData data = new PrototypeSupplyTestData();
            string text = PrototypeSupplyTestData.RegistryText();
            if (kind == "duplicate")
            {
                text = text.Replace("game-0003", "game-0001");
            }
            if (kind == "unknown-version")
            {
                text = text.Replace("\"registrySchema\": 1", "\"registrySchema\": 2");
            }
            if (kind == "reused-demo")
            {
                text = text.Replace("\"status\":\"reserved\"", "\"status\":\"active\"");
            }
            var result = ProductGameRegistry.Validate(new ConfigurationJsonCodec().Parse(text).Value, data.Configuration.Catalog);
            Assert.That(result.IsValid, Is.False); Assert.That(result.Value, Is.Null);
        }
    }
}
