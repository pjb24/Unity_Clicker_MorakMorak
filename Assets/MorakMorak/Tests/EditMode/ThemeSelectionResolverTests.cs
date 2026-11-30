using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeSelectionResolverTests
    {
        private FeatureCatalog _catalog;
        private ThemeSelectionValidator _validator;
        private ThemeSelectionResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            _catalog = ThemeTestData.Catalog();
            _validator = new ThemeSelectionValidator(_catalog);
            _resolver = new ThemeSelectionResolver(_catalog);
        }

        [Test]
        public void Selection_AbsentAndExplicitConfigured_PreserveProvenance()
        {
            ThemeSelectionSnapshot absent = _validator.Validate(null).Value;
            ThemeSelectionSnapshot explicitValue = _validator.Validate(ThemeTestData.Selection()).Value;
            Assert.That(absent.Mode, Is.EqualTo(ThemeSelectionMode.Configured));
            Assert.That(absent.IsSpecified, Is.False);
            Assert.That(explicitValue.Mode, Is.EqualTo(ThemeSelectionMode.Configured));
            Assert.That(explicitValue.IsSpecified, Is.True);
            Assert.That(explicitValue.ThemeId, Is.Null);
        }

        [TestCase("Configured", ThemeSelectionMode.Configured)]
        [TestCase("Off", ThemeSelectionMode.Off)]
        [TestCase("Explicit", ThemeSelectionMode.Explicit)]
        public void Selection_ValidModes_ProduceImmutableValue(string mode, ThemeSelectionMode expected)
        {
            Dictionary<string, object> input = ThemeTestData.Selection(mode, mode == "Explicit" ? "theme-0002" : null);
            FeatureValidationResult<ThemeSelectionSnapshot> result = _validator.Validate(input);
            Assert.That(result.IsValid, Is.True);
            input["mode"] = "Off";
            input["themeId"] = "theme-9999";
            Assert.That(result.Value.Mode, Is.EqualTo(expected));
            Assert.That(result.Value.ThemeId, Is.EqualTo(mode == "Explicit" ? "theme-0002" : null));
        }

        [TestCase("selectionSchema")]
        [TestCase("mode")]
        public void Selection_RequiredFieldMissing_IsNotTreatedAsAbsence(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Selection();
            input.Remove(field);
            ThemeTestData.Error(_validator.Validate(input), "MissingField", "selection." + field);
        }

        [TestCase(2, "UnsupportedThemeSelectionSchema")]
        [TestCase(0, "InvalidVersion")]
        [TestCase(true, "InvalidVersion")]
        [TestCase("1", "InvalidVersion")]
        [TestCase(null, "InvalidVersion")]
        public void Selection_InvalidSchema_RejectsRatherThanCoercing(object schema, string code)
        {
            Dictionary<string, object> input = ThemeTestData.Selection();
            input["selectionSchema"] = schema;
            ThemeTestData.Error(_validator.Validate(input), code, "selection.selectionSchema");
        }

        [TestCase("off")]
        [TestCase(" Configured")]
        [TestCase("Fallback")]
        public void Selection_UnknownMode_IsNotNeutralSuccess(string mode)
        {
            ThemeTestData.Error(_validator.Validate(ThemeTestData.Selection(mode)), "UnknownThemeSelectionMode", "selection.mode");
        }

        [TestCase("Configured")]
        [TestCase("Off")]
        public void Selection_ExtraThemeIdOutsideExplicit_IsRejected(string mode)
        {
            ThemeTestData.Error(_validator.Validate(ThemeTestData.Selection(mode, "theme-0001")), "UnknownThemeField", "selection.themeId");
        }

        [TestCase(null, "MissingField")]
        [TestCase("", "InvalidIdentifier")]
        [TestCase("resource-0001", "InvalidIdentifier")]
        [TestCase("theme-9999", "UnknownTheme")]
        public void Selection_ExplicitInvalidId_FailsWithoutOffFallback(string id, string code)
        {
            ThemeTestData.Error(_validator.Validate(ThemeTestData.Selection("Explicit", id)), code, "selection.themeId");
        }

        [Test]
        public void Selection_ExplicitNullAndNonObject_AreInvalidShapes()
        {
            Dictionary<string, object> input = ThemeTestData.Selection("Explicit");
            input["themeId"] = null;
            ThemeTestData.Error(_validator.Validate(input), "InvalidIdentifier", "selection.themeId");
            ThemeTestData.Error(_validator.Validate("Off"), "InvalidShape", "selection");
            ThemeTestData.Error(_validator.Validate(new object[0]), "InvalidShape", "selection");
            input["mode"] = true;
            ThemeTestData.Error(_validator.Validate(input), "InvalidShape", "selection.mode");
        }

        [TestCase("featureFlags")]
        [TestCase("saveKey")]
        [TestCase("themeRevision")]
        public void Selection_UnknownField_CannotInjectConfigurationOrThemeValues(string field)
        {
            Dictionary<string, object> input = ThemeTestData.Selection("Off");
            input[field] = true;
            ThemeTestData.Error(_validator.Validate(input), "UnknownThemeField", "selection." + field);
            Assert.That(input[field], Is.True);
        }

        [TestCase(4060, "UnknownThemeField")]
        [TestCase(4061, "ThemeValueBudgetExceeded")]
        public void Selection_DetachedCharacterBoundary_IsBoundedBeforeSchemaInspection(int padding, string code)
        {
            // selectionSchema (15) + mode (4) + Configured (10) + padding (7) = 36.
            Dictionary<string, object> input = ThemeTestData.Selection();
            input["padding"] = new string('x', padding);
            ThemeTestData.Error(_validator.Validate(input), code, code == "UnknownThemeField" ? "selection.padding" : "selection");
        }

        [TestCase(3, "UnknownThemeField")]
        [TestCase(4, "ThemeValueBudgetExceeded")]
        public void Selection_DepthBoundary_RejectsDeepOrCyclicGraphs(int arrays, string code)
        {
            Dictionary<string, object> input = ThemeTestData.Selection();
            object nested = 1;
            for (int index = 0; index < arrays; index++)
            {
                nested = new object[] { nested };
            }

            input["padding"] = nested;
            ThemeTestData.Error(_validator.Validate(input), code);
            input["padding"] = input;
            ThemeTestData.Error(_validator.Validate(input), "ThemeValueBudgetExceeded");
        }

        [Test]
        public void Catalog_TwoDefinitionsAndInputMutation_KeepSortedIndependentValues()
        {
            Dictionary<string, object> first = ThemeTestData.Definition();
            Dictionary<string, object> second = ThemeTestData.Definition("theme-0002");
            ThemeTestData.RoleAt(second, 0)["value"] = "Second";
            object[] definitions = { second, first };
            ThemeCatalog catalog = Themes(definitions);
            ThemeTestData.RoleAt(first, 0)["value"] = "Edited";
            definitions[1] = null;
            Assert.That(catalog.Themes.Keys, Is.EqualTo(new[] { "theme-0001", "theme-0002" }));
            Assert.That(catalog.Themes["theme-0001"].Roles["title"].Value, Is.EqualTo("Title"));
            Assert.That(catalog.Themes["theme-0002"].Roles["title"].Value, Is.EqualTo("Second"));
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ThemeDefinitionSnapshot>)catalog.Themes).Clear());
        }

        [Test]
        public void Catalog_DuplicateThemeId_FailsWithoutPartiallyPublishing()
        {
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(_catalog, new object[] { ThemeTestData.Definition(), ThemeTestData.Definition() }),
                "DuplicateThemeDefinition", "themes[1].themeId");
        }

        [Test]
        public void Catalog_InvalidSecondDefinition_PreservesExistingValidCatalog()
        {
            ThemeCatalog previous = Themes(ThemeTestData.Definition());
            Dictionary<string, object> invalid = ThemeTestData.Definition("theme-0002");
            ThemeTestData.RoleAt(invalid, 2)["value"] = "bad";
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(_catalog, new object[] { ThemeTestData.Definition(), invalid }),
                "InvalidThemeColor", "themes[1].roles[2].value");
            Assert.That(previous.Themes.Count, Is.EqualTo(1));
            Assert.That(previous.Themes["theme-0001"].Roles["title"].Value, Is.EqualTo("Title"));
        }

        [Test]
        public void Catalog_MissingInputsAndExcessCount_AreFailuresRatherThanEmptySuccess()
        {
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(null, new object[0]), "MissingThemeCatalogInput");
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(_catalog, null), "MissingThemeCatalogInput");
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(_catalog, new object[4097]), "ThemeCatalogBudgetExceeded");
            object[] boundary = new object[4096];
            boundary[0] = ThemeTestData.Definition();
            boundary[1] = ThemeTestData.Definition();
            ThemeTestData.Error(ThemeCatalog.FromDefinitions(_catalog, boundary), "DuplicateThemeDefinition");
        }

        [Test]
        public void Resolve_ConfiguredSuppliedTheme_UsesExactConfigurationAndTheme()
        {
            FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(_catalog);
            FeatureValidationResult<DerivedPresentationSnapshot> result = _resolver.Resolve(configuration, null, Themes(ThemeTestData.Definition()));
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.State, Is.EqualTo(ThemePresentationState.Themed));
            Assert.That(result.Value.Configuration, Is.SameAs(configuration));
            Assert.That(result.Value.Theme.ThemeId, Is.EqualTo("theme-0001"));
            Assert.That(result.Value.Selection.IsSpecified, Is.False);
            Assert.That(result.Value.Notice, Is.Null);
        }

        [Test]
        public void Resolve_ConfiguredMissingSource_IsExplicitNeutralWithReason()
        {
            FeatureValidationResult<DerivedPresentationSnapshot> result = _resolver.Resolve(ThemeTestData.Configuration(_catalog), null, Themes());
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.State, Is.EqualTo(ThemePresentationState.NeutralUnassigned));
            Assert.That(result.Value.Theme, Is.Null);
            Assert.That(result.Value.RequestedThemeId, Is.EqualTo("theme-0001"));
            Assert.That(result.Value.Notice.Code, Is.EqualTo("ThemeUnassigned"));
            Assert.That(result.Value.Notice.TargetId, Is.EqualTo("theme-0001"));
        }

        [Test]
        public void Resolve_Off_DoesNotNeedThemeCatalogAndNeverDisablesRequestedFeatures()
        {
            FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(_catalog);
            FeatureValidationResult<DerivedPresentationSnapshot> result = _resolver.Resolve(configuration, ThemeTestData.Selection("Off"), null);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.State, Is.EqualTo(ThemePresentationState.NeutralOff));
            Assert.That(result.Value.Theme, Is.Null);
            Assert.That(result.Value.RequestedThemeId, Is.Null);
            Assert.That(result.Value.Notice.Code, Is.EqualTo("ThemeOff"));
            Assert.That(configuration.Features["feature-0005"].Requested, Is.True);
            Assert.That(configuration.Features["feature-0006"].Requested, Is.True);
            Assert.That(configuration.ThemeId, Is.EqualTo("theme-0001"));
        }

        [Test]
        public void Resolve_ExplicitMissingSource_IsErrorAndPreservesPreviousPlan()
        {
            FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(_catalog);
            ThemeCatalog themes = Themes(ThemeTestData.Definition());
            DerivedPresentationSnapshot previous = _resolver.Resolve(configuration, null, themes).Value;
            FeatureValidationResult<DerivedPresentationSnapshot> failed = _resolver.Resolve(configuration, ThemeTestData.Selection("Explicit", "theme-0002"), themes);
            ThemeTestData.Error(failed, "MissingExplicitTheme", "selection.themeId");
            Assert.That(failed.Error.TargetId, Is.EqualTo("theme-0002"));
            Assert.That(previous.Theme.ThemeId, Is.EqualTo("theme-0001"));
            Assert.That(previous.Configuration, Is.SameAs(configuration));
        }

        [Test]
        public void Resolve_UnregisteredExplicitId_IsNotAConfiguredNeutralFallback()
        {
            ThemeTestData.Error(_resolver.Resolve(ThemeTestData.Configuration(_catalog), ThemeTestData.Selection("Explicit", "theme-9999"), Themes()),
                "UnknownTheme", "selection.themeId");
        }

        [Test]
        public void Resolve_MissingOrForeignCatalog_CannotMasqueradeAsUnassigned()
        {
            FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(_catalog);
            ThemeTestData.Error(_resolver.Resolve(configuration, null, null), "ThemeCatalogMismatch");
            ThemeCatalog foreign = ThemeCatalog.FromDefinitions(ThemeTestData.Catalog(), new object[0]).Value;
            ThemeTestData.Error(_resolver.Resolve(configuration, null, foreign), "ThemeCatalogMismatch");
            ThemeTestData.Error(_resolver.Resolve(null, null, Themes()), "MissingFeatureConfiguration");
        }

        [Test]
        public void Resolve_MalformedConfigurationThemeId_CannotUseOffToBypassDefinitionValidation()
        {
            FeatureConfigurationSnapshot original = ThemeTestData.Configuration(_catalog);
            FeatureConfigurationSnapshot malformed = new FeatureConfigurationSnapshot(original.Revision, null, original.IsTestSupport,
                new Dictionary<string, FeatureSelection>(), original.Support, original.Items, original.Contents);
            ThemeTestData.Error(_resolver.Resolve(malformed, ThemeTestData.Selection("Off"), null), "InvalidIdentifier", "configuration.themeId");
        }

        [TestCase("Configured", true)]
        [TestCase("Explicit", true)]
        [TestCase("Off", true)]
        [TestCase("Configured", false)]
        [TestCase("Explicit", false)]
        [TestCase("Off", false)]
        public void Resolve_ThemeMatrix_PreservesIndependentFeatureTruthAndStorageOwner(string mode, bool resource)
        {
            FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(_catalog, resource);
            ThemeCatalog themes = Themes(ThemeTestData.Definition(), ThemeTestData.Definition("theme-0002"));
            DerivedPresentationSnapshot plan = _resolver.Resolve(configuration, ThemeTestData.Selection(mode, mode == "Explicit" ? "theme-0002" : null), themes).Value;
            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.Configuration, Is.SameAs(configuration));
            Assert.That(plan.Configuration.Features["feature-0005"].Requested, Is.EqualTo(resource));
            Assert.That(plan.Configuration.Features["feature-0006"].Requested, Is.True);
            Assert.That(plan.Configuration.Features["feature-0006"].IsImplementationSupported, Is.False);
            Assert.That(plan.Configuration.Support, Is.Empty);
            Assert.That(plan.Configuration.Revision.GameId, Is.EqualTo("game-0001"));
            Assert.That(plan.Configuration.Revision.ContentRevision, Is.EqualTo(1));
            Assert.That(plan.Configuration.ThemeId, Is.EqualTo("theme-0001"));
            IdentifierPolicy identifiers = new IdentifierPolicy(new IdentifierCatalog(new Dictionary<string, string>(), new string[0], new string[0]));
            Assert.That(identifiers.SaveKey(plan.Configuration.Revision.GameId, "slot-0001"), Is.EqualTo("saves/game-0001/slot-0001/progress.json"));
            FeatureDependencyGraph graph = FeatureDependencyGraph.FromDefinition(PolicyCases.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json"), _catalog).Value;
            FeatureAvailabilitySnapshot availability = new FeatureAvailabilityEvaluator().Evaluate(plan.Configuration, graph, new FeatureEvaluationStamp.Scope(), 1).Value;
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
        }

        private ThemeCatalog Themes(params object[] definitions)
        {
            FeatureValidationResult<ThemeCatalog> result = ThemeCatalog.FromDefinitions(_catalog, definitions);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            return result.Value;
        }
    }
}
