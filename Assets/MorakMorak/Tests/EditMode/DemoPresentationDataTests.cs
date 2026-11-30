using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class DemoPresentationDataTests
    {
        [Test]
        public void ActualInputs_AllNormalDefinitions_HaveExactValuesAndNoExternalAssets()
        {
            PreparedPresentationPackage package = LoadActual();
            Assert.That(package.Manifest.Scope, Is.EqualTo("editor-demo"));
            Assert.That(package.Manifest.Entries.Count, Is.EqualTo(10));
            Assert.That(package.Configurations.Keys, Is.EqualTo(new[] { "game-0001", "game-0002" }));
            Assert.That(package.Themes.Themes.Keys, Is.EqualTo(new[] { "theme-0001", "theme-0002" }));
            Assert.That(package.Selections.Keys, Is.EqualTo(new[] { "configured", "cool", "off", "warm" }));
            AssertTheme(package.Themes.Themes["theme-0001"], "Warm", "실행 요청", "#FFF4E6FF", "#3B2414FF", "#E6A15CFF");
            AssertTheme(package.Themes.Themes["theme-0002"], "Cool", "요청 실행", "#EAF4FFFF", "#142C46FF", "#8CBCE6FF");
            foreach (FeatureConfigurationSnapshot configuration in package.Configurations.Values)
            {
                Assert.That(configuration.ThemeId, Is.EqualTo("theme-0001"));
                Assert.That(configuration.Contents, Is.Empty);
                Assert.That(configuration.Revision.DefinitionSchema, Is.EqualTo(1));
                Assert.That(configuration.Revision.ContentRevision, Is.EqualTo(1));
                Assert.That(configuration.Support, Is.Empty);
                Assert.That(configuration.IsTestSupport, Is.False);
                Assert.That(configuration.Features["feature-0001"].Requested, Is.True);
                Assert.That(configuration.Features["feature-0027"].Requested, Is.True);
                foreach (FeatureSelection feature in configuration.Features.Values)
                {
                    if (feature.FeatureId != "feature-0005" && feature.FeatureId != "feature-0006")
                    {
                        Assert.That(feature.IsExplicit, Is.False);
                    }
                }
            }
        }

        [TestCase("game-0001", "configured", "theme-0001", "Warm", true)]
        [TestCase("game-0001", "warm", "theme-0001", "Warm", true)]
        [TestCase("game-0001", "cool", "theme-0002", "Cool", true)]
        [TestCase("game-0001", "off", null, null, true)]
        [TestCase("game-0002", "configured", "theme-0001", "Warm", false)]
        [TestCase("game-0002", "warm", "theme-0001", "Warm", false)]
        [TestCase("game-0002", "cool", "theme-0002", "Cool", false)]
        [TestCase("game-0002", "off", null, null, false)]
        public void ActualMatrix_SelectionAndFeatureTruth_HaveIndependentExpectations(string game, string selection, string themeId, string title, bool resource)
        {
            PreparedPresentationPackage package = LoadActual();
            FeatureValidationResult<DerivedPresentationSnapshot> result = package.Resolve(game, selection);
            Assert.That(result.IsValid, Is.True);
            DerivedPresentationSnapshot plan = result.Value;
            Assert.That(plan.Configuration, Is.SameAs(package.Configurations[game]));
            Assert.That(plan.Configuration.Features["feature-0005"].Requested, Is.EqualTo(resource));
            Assert.That(plan.Configuration.Features["feature-0006"].Requested, Is.True);
            Assert.That(plan.Configuration.Features["feature-0006"].IsImplementationSupported, Is.False);
            Assert.That(plan.Configuration.Revision.GameId, Is.EqualTo(game));
            if (themeId == null)
            {
                Assert.That(plan.State, Is.EqualTo(ThemePresentationState.NeutralOff));
                Assert.That(plan.Theme, Is.Null);
                Assert.That(plan.Notice.Code, Is.EqualTo("ThemeOff"));
            }
            else
            {
                Assert.That(plan.State, Is.EqualTo(ThemePresentationState.Themed));
                Assert.That(plan.Theme.ThemeId, Is.EqualTo(themeId));
                Assert.That(plan.Theme.Roles["title"].Value, Is.EqualTo(title));
            }

            FeatureAvailabilitySnapshot availability = new FeatureAvailabilityEvaluator().Evaluate(plan.Configuration, package.Graph, new FeatureEvaluationStamp.Scope(), 1).Value;
            Assert.That(availability.Features["feature-0005"].IsAvailable, Is.False);
            Assert.That(availability.Features["feature-0006"].IsAvailable, Is.False);
            if (!resource)
            {
                bool found = false;
                foreach (FeatureBlockReason reason in availability.Features["feature-0006"].BlockReasons)
                {
                    if (reason.CauseFeatureId == "feature-0005" && reason.Kind == FeatureBlockReasonKind.RequestedOff)
                    {
                        found = true;
                        Assert.That(reason.Paths[0], Is.EqualTo(new[] { "feature-0006", "feature-0005" }));
                    }
                }
                Assert.That(found, Is.True);
            }

            // Test-only callbacks consume the same actual configuration, never product registrations.
            PresentationPackageFileSource files = new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot());
            string text = new UTF8Encoding(false, true).GetString(files.Read("configurations/" + game + ".json").Value.CopyBytes());
            FeatureSupportInput support = new FeatureSupportInput(1, true, new[]
            {
                new FeatureSupportInput.Registration("feature-0005", "Test.Resource"),
                new FeatureSupportInput.Registration("feature-0006", "Test.Tap")
            });
            FeatureConfigurationWorkspace workspace = new FeatureConfigurationWorkspace(new ConfigurationJsonCodec(), true);
            PreparedFeatureConfiguration candidate = workspace.Open(text, new FeatureItemRequirement[0], package.Catalog, package.Graph, support, 1).Value;
            AppliedFeatureConfiguration applied = workspace.Apply(candidate, ConfigurationRestoreContext.NewGame()).Value;
            Assert.That(applied, Is.Not.Null);
            Assert.That(workspace.Transition(ConfigurationLifetime.Initializing).IsValid, Is.True);
            Assert.That(workspace.Transition(ConfigurationLifetime.Running).IsValid, Is.True);
            int callbacks = 0;
            int quantity = 7;
            FeatureValidationResult<FeatureExecutionReceipt> executed = workspace.ExecuteFeature(applied, "feature-0006", () => { callbacks++; quantity++; });
            Assert.That(executed.IsValid, Is.EqualTo(resource));
            Assert.That(callbacks, Is.EqualTo(resource ? 1 : 0));
            Assert.That(quantity, Is.EqualTo(resource ? 8 : 7));
            Assert.That(plan.Configuration.Support, Is.Empty);
            IdentifierPolicy identifiers = new IdentifierPolicy(new IdentifierCatalog(new Dictionary<string, string>(), new string[0], new string[0]));
            Assert.That(identifiers.SaveKey(game, "slot-0001"), Is.EqualTo("saves/" + game + "/slot-0001/progress.json"));
        }

        [Test]
        public void ActualThemes_PrepareOptionalAssetFreeLeases_WithoutCatalogOrScene()
        {
            PreparedPresentationPackage package = LoadActual();
            UnityThemeAssetResolver resolver = new UnityThemeAssetResolver(new ThemeAssetCatalog[0]);
            foreach (string game in new[] { "game-0001", "game-0002" })
            {
                foreach (string selection in new[] { "warm", "cool", "off" })
                {
                    FeatureValidationResult<PreparedPresentationResources> result = package.PreparePresentation(game, selection, resolver);
                    Assert.That(result.IsValid, Is.True);
                    PreparedPresentationResources resources = result.Value;
                    Assert.That(resources.IsValid, Is.True);
                    resources.Dispose();
                    resources.Dispose();
                    Assert.That(resources.IsValid, Is.False);
                }
            }
        }

        [Test]
        public void ActualInputs_ConfiguredAbsenceAndMissingThemeSource_AreDifferentFromOff()
        {
            PreparedPresentationPackage original = LoadActual();
            Assert.That(original.Resolve("game-0001").Value.Selection.IsSpecified, Is.False);
            Assert.That(original.Resolve("game-0001", "configured").Value.Selection.IsSpecified, Is.True);
            PresentationPackageTestData source = new PresentationPackageTestData(true);
            source.Entries.RemoveAll(entry => entry.Kind == PresentationDocumentKind.Theme
                || entry.Kind == PresentationDocumentKind.Selection && (entry.Key == "warm" || entry.Key == "cool"));
            PreparedPresentationPackage unassigned = new PresentationPackageLoader(new PresentationDataCodec()).Load(source).Value;
            Assert.That(unassigned, Is.Not.Null);
            DerivedPresentationSnapshot neutral = unassigned.Resolve("game-0001").Value;
            Assert.That(neutral.State, Is.EqualTo(ThemePresentationState.NeutralUnassigned));
            Assert.That(neutral.Notice.Code, Is.EqualTo("ThemeUnassigned"));
            Assert.That(unassigned.Resolve("game-0001", "off").Value.State, Is.EqualTo(ThemePresentationState.NeutralOff));
            Assert.That(neutral.Configuration.Features["feature-0006"].Requested, Is.True);
        }

        [TestCase("missing-role", "MissingThemeRole")]
        [TestCase("wrong-kind", "ThemeRoleKindMismatch")]
        [TestCase("unsupported-schema", "UnsupportedThemeSchema")]
        [TestCase("unregistered-theme", "UnknownTheme")]
        [TestCase("forbidden-behavior", "UnknownThemeField")]
        [TestCase("missing-asset", "MissingThemeAssetProvenance")]
        public void ActualErrorFixture_FailsCommonLoaderAndPreservesPreviousSupply(string fixture, string code)
        {
            PresentationPackageLoader loader = new PresentationPackageLoader(new PresentationDataCodec());
            PreparedPresentationPackage before = loader.Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot())).Value;
            PresentationPackageTestData source = new PresentationPackageTestData(true);
            int index = source.Entries.FindIndex(entry => entry.Kind == PresentationDocumentKind.Theme && entry.Key == "theme-0001");
            PresentationPackageEntry target = source.Entries[index];
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, "Tools/Validation/Fixtures/PresentationDemo", fixture + ".json"));
            string hash = new PresentationDataCodec().Hash(bytes);
            source.Entries[index] = new PresentationPackageEntry(target.Kind, target.Key, target.SourcePath, hash, target.PayloadPath, hash);
            source.Payloads[target.PayloadPath] = bytes;
            ThemeTestData.Error(loader.Load(source), code);
            Assert.That(loader.Current, Is.SameAs(before));
            Assert.That(before.Resolve("game-0001", "warm").Value.Theme.Roles["title"].Value, Is.EqualTo("Warm"));
        }

        [Test]
        public void ActualExplicitMissingTheme_IsErrorEvenWhenConfiguredSelectionWouldBeNeutral()
        {
            PresentationPackageTestData source = new PresentationPackageTestData(true);
            source.Entries.RemoveAll(entry => entry.Kind == PresentationDocumentKind.Theme && entry.Key == "theme-0002");
            ThemeTestData.Error(new PresentationPackageLoader(new PresentationDataCodec()).Load(source), "MissingExplicitTheme");
        }

        private static PreparedPresentationPackage LoadActual()
        {
            FeatureValidationResult<PreparedPresentationPackage> result = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot()));
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }

        private static void AssertTheme(ThemeDefinitionSnapshot theme, string title, string label, string background, string foreground, string accent)
        {
            Assert.That(theme.Schema, Is.EqualTo(1));
            Assert.That(theme.Revision, Is.EqualTo(1));
            Assert.That(theme.Roles.Count, Is.EqualTo(5));
            Assert.That(theme.Roles["title"].Value, Is.EqualTo(title));
            Assert.That(theme.Roles["action-label"].Value, Is.EqualTo(label));
            Assert.That(theme.Roles["background"].Value, Is.EqualTo(background));
            Assert.That(theme.Roles["foreground"].Value, Is.EqualTo(foreground));
            Assert.That(theme.Roles["accent"].Value, Is.EqualTo(accent));
            Assert.That(theme.AssetReferences, Is.Empty);
        }
    }
}
