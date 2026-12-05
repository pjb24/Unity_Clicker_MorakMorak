using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureConfigurationTests
    {
        private FeatureCatalog _catalog;
        private FeatureConfigurationValidator _validator;

        [SetUp]
        public void SetUp()
        {
            FeatureValidationResult<FeatureCatalog> result = FeatureCatalog.FromIdentifierProfile(Profile());
            Assert.That(result.IsValid, Is.True);
            _catalog = result.Value;
            _validator = new FeatureConfigurationValidator(_catalog);
        }

        [Test]
        public void Catalog_RealProfile_UsesThirtyExistingMappingsAndTwoFoundations()
        {
            Assert.That(_catalog.Definitions.Count, Is.EqualTo(30));
            Assert.That(_catalog.Definitions["feature-0005"].DocumentName, Is.EqualTo("Resource"));
            Assert.That(_catalog.Definitions["feature-0001"].IsRequiredFoundation, Is.True);
            Assert.That(_catalog.Definitions["feature-0027"].IsRequiredFoundation, Is.True);
            int foundations = 0;
            foreach (FeatureDefinition definition in _catalog.Definitions.Values)
            {
                if (definition.IsRequiredFoundation)
                {
                    foundations++;
                }
            }

            Assert.That(foundations, Is.EqualTo(2));
        }

        [Test]
        public void Configuration_MinimalSparseDefinition_PreservesDefaultAndUnsupportedStatus()
        {
            FeatureConfigurationSnapshot result = Valid(Definition());
            Assert.That(result.Features.Count, Is.EqualTo(30));
            Assert.That(result.Features["feature-0001"].Requested, Is.True);
            Assert.That(result.Features["feature-0027"].Requested, Is.True);
            Assert.That(result.Features["feature-0005"].Requested, Is.False);
            Assert.That(result.Features["feature-0005"].IsExplicit, Is.False);
            Assert.That(result.Features["feature-0005"].IsImplementationSupported, Is.False);
            Assert.That(result.Features["feature-0001"].IsBlockedByOwnRequirements, Is.True);
            Assert.That(result.Support, Is.Empty);
            Assert.That(result.IsTestSupport, Is.False);
            Assert.That(result.Revision.DefinitionSchema, Is.EqualTo(1));
        }

        [Test]
        public void Configuration_AllThirtyFlagsOn_PreservesRequestsWithoutInventingImplementations()
        {
            Dictionary<string, object> definition = Definition();
            List<object> flags = new List<object>();
            foreach (string id in _catalog.Definitions.Keys)
            {
                flags.Add(Flag(id, true));
            }

            definition["featureFlags"] = flags.ToArray();
            FeatureConfigurationSnapshot result = Valid(definition);
            foreach (FeatureSelection feature in result.Features.Values)
            {
                Assert.That(feature.Requested && feature.IsExplicit, Is.True);
                Assert.That(feature.IsImplementationSupported, Is.False);
                Assert.That(feature.IsBlockedByOwnRequirements, Is.True);
            }
        }

        [Test]
        public void Configuration_ExplicitOffAndAbsentFlag_HaveDifferentProvenance()
        {
            FeatureConfigurationSnapshot absent = Valid(Definition());
            FeatureConfigurationSnapshot explicitOff = Valid(Definition(Flag("feature-0005", false)));
            Assert.That(absent.Features["feature-0005"].Requested, Is.False);
            Assert.That(explicitOff.Features["feature-0005"].Requested, Is.False);
            Assert.That(absent.Features["feature-0005"].IsExplicit, Is.False);
            Assert.That(explicitOff.Features["feature-0005"].IsExplicit, Is.True);
        }

        [Test]
        public void Catalog_NewRegisteredFeature_DoesNotChangeExistingExplicitChoice()
        {
            Dictionary<string, object> profile = Profile();
            List<object> rows = new List<object>((object[])profile["featureRegistry"]);
            rows.Add(new Dictionary<string, object> { { "id", "feature-0031" }, { "documentName", "FutureFeature" } });
            profile["featureRegistry"] = rows.ToArray();
            FeatureCatalog catalog = FeatureCatalog.FromIdentifierProfile(profile).Value;
            FeatureValidationResult<FeatureConfigurationSnapshot> result = new FeatureConfigurationValidator(catalog).Validate(
                Definition(Flag("feature-0005", true)), ImplementedFeatureRegistry.CreatePreviewSupport(), new FeatureItemRequirement[0], 1, 2);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Features["feature-0005"].Requested, Is.True);
            Assert.That(result.Value.Features["feature-0005"].IsExplicit, Is.True);
            Assert.That(result.Value.Features["feature-0031"].Requested, Is.False);
            Assert.That(result.Value.Features["feature-0031"].IsExplicit, Is.False);
            Assert.That(result.Value.Revision.PolicyRevision, Is.EqualTo(2));
        }

        [Test]
        public void Support_ExplicitTestRegistration_IsSeparateFromProductSupport()
        {
            FeatureSupportInput support = new FeatureSupportInput(7, true, new[] { new FeatureSupportInput.Registration("feature-0005", "Test.ResourceHandler") });
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Validate(Definition(Flag("feature-0005", true)), support);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.IsTestSupport, Is.True);
            Assert.That(result.Value.Features["feature-0005"].IsImplementationSupported, Is.True);
            Assert.That(result.Value.Features["feature-0005"].IsBlockedByOwnRequirements, Is.False);
            Assert.That(result.Value.Features["feature-0007"].IsImplementationSupported, Is.False);
            Assert.That(result.Value.Revision.SupportRevision, Is.EqualTo(7));
            Assert.That(ImplementedFeatureRegistry.CreatePreviewSupport().Registrations, Is.Empty);
        }

        [TestCase("definitionSchema")]
        [TestCase("gameId")]
        [TestCase("contentRevision")]
        [TestCase("themeId")]
        [TestCase("featureFlags")]
        [TestCase("contents")]
        public void Configuration_RequiredFieldMissing_FailsWithoutPartialCandidate(string field)
        {
            Dictionary<string, object> definition = Definition();
            definition.Remove(field);
            Failure(definition, "MissingField", "definition." + field);
        }

        [TestCase("definitionSchema", 2, "UnsupportedDefinitionSchema")]
        [TestCase("definitionSchema", 0, "InvalidVersion")]
        [TestCase("definitionSchema", true, "InvalidVersion")]
        [TestCase("contentRevision", null, "InvalidVersion")]
        [TestCase("contentRevision", -1, "InvalidVersion")]
        [TestCase("contentRevision", "1", "InvalidVersion")]
        [TestCase("contentRevision", true, "InvalidVersion")]
        [TestCase("contentRevision", 1.0, "InvalidVersion")]
        [TestCase("contentRevision", 2147483648L, "InvalidVersion")]
        [TestCase("gameId", null, "InvalidIdentifier")]
        [TestCase("gameId", " game-0001", "InvalidIdentifier")]
        [TestCase("gameId", "Game-0001", "InvalidIdentifier")]
        [TestCase("gameId", 1, "InvalidIdentifier")]
        [TestCase("themeId", "theme-9999", "UnknownTheme")]
        [TestCase("featureFlags", null, "InvalidShape")]
        [TestCase("featureFlags", "[]", "InvalidShape")]
        [TestCase("contents", null, "InvalidShape")]
        public void Configuration_InvalidRootValue_ReturnsPreciseField(string field, object value, string code)
        {
            Dictionary<string, object> definition = Definition();
            definition[field] = value;
            Failure(definition, code, "definition." + field);
        }

        [TestCase(1)]
        [TestCase(int.MaxValue)]
        public void Configuration_RevisionBoundary_IsAccepted(int revision)
        {
            Dictionary<string, object> definition = Definition();
            definition["contentRevision"] = (long)revision;
            FeatureValidationResult<FeatureConfigurationSnapshot> result = _validator.Validate(definition,
                new FeatureSupportInput((long)revision, false, new FeatureSupportInput.Registration[0]),
                new FeatureItemRequirement[0], (long)revision, (long)revision);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Revision.ContentRevision, Is.EqualTo(revision));
            Assert.That(result.Value.Revision.GraphRevision, Is.EqualTo(revision));
            Assert.That(result.Value.Revision.PolicyRevision, Is.EqualTo(revision));
        }

        [TestCase("", "InvalidIdentifier")]
        [TestCase(null, "InvalidIdentifier")]
        [TestCase("feature-0000", "InvalidIdentifier")]
        [TestCase("feature-001", "InvalidIdentifier")]
        [TestCase("Feature-0005", "InvalidIdentifier")]
        [TestCase("feature-0005 ", "InvalidIdentifier")]
        [TestCase("feature-9999", "UnknownFeature")]
        public void Selection_InvalidEvenWhenOff_IsRejected(string id, string code)
        {
            Failure(Definition(Flag(id, false)), code, "definition.featureFlags[0].id");
        }

        [TestCase("feature-0001")]
        [TestCase("feature-0027")]
        public void Selection_FoundationOff_IsRejected(string id)
        {
            Failure(Definition(Flag(id, false)), "RequiredFoundationDisabled", "definition.featureFlags[0].requested");
        }

        [TestCase(null)]
        [TestCase("true")]
        [TestCase(1)]
        public void Selection_NonBooleanRequest_IsRejected(object requested)
        {
            Dictionary<string, object> flag = Flag("feature-0005", true);
            flag["requested"] = requested;
            Failure(Definition(flag), "InvalidShape", "definition.featureFlags[0].requested");
        }

        [Test]
        public void Selection_MissingRequest_DoesNotBecomeDefaultOff()
        {
            Dictionary<string, object> flag = Flag("feature-0005", true);
            flag.Remove("requested");
            Failure(Definition(flag), "MissingField", "definition.featureFlags[0].requested");
        }

        [Test]
        public void Selection_DuplicateOffAndOn_DoesNotOverwriteEarlierChoice()
        {
            Failure(Definition(Flag("feature-0005", false), Flag("feature-0005", true)), "DuplicateFeature", "definition.featureFlags[1].id");
        }

        [Test]
        public void Selection_UnknownFeatureError_IncludesValidatedRevisionAndTarget()
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Validate(Definition(Flag("feature-9999", false)), ImplementedFeatureRegistry.CreatePreviewSupport());
            Assert.That(result.Error.TargetId, Is.EqualTo("feature-9999"));
            Assert.That(result.Error.Revision.GameId, Is.EqualTo("game-0001"));
            Assert.That(result.Error.Revision.ContentRevision, Is.EqualTo(1));
            Assert.That(result.Error.Revision.GraphRevision, Is.EqualTo(1));
        }

        [TestCase("root")]
        [TestCase("flag")]
        [TestCase("content")]
        public void Configuration_NullObject_ReturnsShapeError(string location)
        {
            Dictionary<string, object> definition = location == "root" ? null : Definition();
            string field = "definition";
            if (location == "flag")
            {
                definition["featureFlags"] = new object[] { null };
                field = "definition.featureFlags[0]";
            }
            else if (location == "content")
            {
                definition["contents"] = new object[] { null };
                field = "definition.contents[0]";
            }

            AssertError(Validate(definition, ImplementedFeatureRegistry.CreatePreviewSupport()), "InvalidShape", field);
        }

        [TestCase("graph", 0)]
        [TestCase("graph", "1")]
        [TestCase("policy", true)]
        [TestCase("policy", 2147483648L)]
        public void Configuration_InvalidExternalRevision_IsRejected(string kind, object value)
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = _validator.Validate(Definition(), ImplementedFeatureRegistry.CreatePreviewSupport(),
                new FeatureItemRequirement[0], kind == "graph" ? value : 1, kind == "policy" ? value : 1);
            AssertError(result, "InvalidVersion", kind == "graph" ? "graphRevision" : "policyRevision");
        }

        [Test]
        public void Contents_DuplicateReference_IsRejectedWithoutRemovingEitherInput()
        {
            Dictionary<string, object> definition = Definition();
            AddContents(definition);
            Dictionary<string, object> content = (Dictionary<string, object>)((object[])definition["contents"])[1];
            object reference = ((object[])content["references"])[0];
            content["references"] = new[] { reference, reference };
            Failure(definition, "DuplicateContentReference", "definition.contents[1].references[1].id");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Items_MissingCollectionOrNullEntry_IsRejected(bool nullEntry)
        {
            AssertError(_validator.Validate(Definition(), ImplementedFeatureRegistry.CreatePreviewSupport(), nullEntry ? new FeatureItemRequirement[] { null } : null, 1, 1),
                nullEntry ? "InvalidShape" : "MissingItemRequirements", nullEntry ? "items[0]" : "items");
        }

        [Test]
        public void Selection_OverInputBudget_IsRejectedBeforeBuildingPartialCandidate()
        {
            object[] flags = new object[257];
            for (int index = 0; index < flags.Length; index++)
            {
                flags[index] = Flag("feature-0005", false);
            }

            Failure(Definition(flags), "FeatureEvaluationBudgetExceeded", "definition.featureFlags");
        }

        [TestCase("root")]
        [TestCase("flag")]
        [TestCase("content")]
        [TestCase("reference")]
        public void Configuration_UnknownFieldAtAnyLevel_IsRejected(string level)
        {
            Dictionary<string, object> definition = Definition(Flag("feature-0005", false));
            AddContents(definition);
            Dictionary<string, object> target = definition;
            string field = "definition.extra";
            if (level == "flag")
            {
                target = (Dictionary<string, object>)((object[])definition["featureFlags"])[0];
                field = "definition.featureFlags[0].extra";
            }
            else if (level == "content" || level == "reference")
            {
                target = (Dictionary<string, object>)((object[])definition["contents"])[1];
                field = "definition.contents[1].extra";
                if (level == "reference")
                {
                    target = (Dictionary<string, object>)((object[])target["references"])[0];
                    field = "definition.contents[1].references[0].extra";
                }
            }

            target.Add("extra", true);
            Failure(definition, "UnknownConfigurationField", field);
        }

        [Test]
        public void Configuration_CaseInsensitiveInputMap_DoesNotAcceptWrongFieldCase()
        {
            Dictionary<string, object> definition = new Dictionary<string, object>(Definition(), StringComparer.OrdinalIgnoreCase);
            definition.Remove("gameId");
            definition.Add("GameId", "game-0001");
            Failure(definition, "MissingField", "definition.gameId");
        }

        [TestCase("unknown", "UnknownContentReference", "id")]
        [TestCase("kind", "ReferenceKindMismatch", "expectedKind")]
        [TestCase("invalidKind", "InvalidReferenceKind", "expectedKind")]
        public void Contents_BrokenReferenceWhileFeatureOff_IsRejected(string mutation, string code, string field)
        {
            Dictionary<string, object> definition = Definition(Flag("feature-0007", false));
            AddContents(definition);
            Dictionary<string, object> content = (Dictionary<string, object>)((object[])definition["contents"])[1];
            Dictionary<string, object> reference = (Dictionary<string, object>)((object[])content["references"])[0];
            if (mutation == "unknown")
            {
                reference["id"] = "resource-9999";
            }
            else
            {
                reference["expectedKind"] = mutation == "kind" ? "automation" : "missing";
            }

            Failure(definition, code, "definition.contents[1].references[0]." + field);
            FeatureDiagnostic diagnostic = Validate(definition, ImplementedFeatureRegistry.CreatePreviewSupport()).Error;
            Assert.That(diagnostic.TargetId, Is.EqualTo("automation-0001"));
            Assert.That(diagnostic.CauseId, Is.EqualTo(mutation == "unknown" ? "resource-9999" : "resource-0001"));
        }

        [Test]
        public void Contents_DuplicateId_IsRejected()
        {
            Dictionary<string, object> definition = Definition();
            AddContents(definition);
            object[] contents = (object[])definition["contents"];
            contents[1] = contents[0];
            Failure(definition, "DuplicateContent", "definition.contents[1].id");
        }

        [TestCase("missing")]
        [TestCase("registrations")]
        [TestCase("unknown")]
        [TestCase("duplicate")]
        [TestCase("key")]
        [TestCase("nullEntry")]
        [TestCase("revision")]
        public void Support_InvalidExplicitInput_IsRejected(string mutation)
        {
            FeatureSupportInput support;
            string code;
            string field;
            if (mutation == "missing" || mutation == "registrations")
            {
                support = mutation == "missing" ? null : new FeatureSupportInput(1, false, null);
                code = "MissingFeatureSupport";
                field = "support";
            }
            else if (mutation == "revision")
            {
                support = new FeatureSupportInput("1", false, new FeatureSupportInput.Registration[0]);
                code = "InvalidVersion";
                field = "support.revision";
            }
            else
            {
                FeatureSupportInput.Registration entry = new FeatureSupportInput.Registration(mutation == "unknown" ? "feature-9999" : "feature-0005", mutation == "key" ? " " : "Test.ResourceHandler");
                support = new FeatureSupportInput(1, true, mutation == "duplicate" ? new[] { entry, entry } : new[] { mutation == "nullEntry" ? null : entry });
                code = mutation == "unknown" ? "UnknownFeature" : mutation == "key" ? "MissingImplementationKey" : mutation == "nullEntry" ? "InvalidShape" : "DuplicateFeatureSupport";
                field = mutation == "nullEntry" ? "support.registrations[0]" : mutation == "duplicate" ? "support.registrations[1].featureId" : mutation == "key" ? "support.registrations[0].implementationKey" : "support.registrations[0].featureId";
            }

            AssertError(Validate(Definition(), support), code, field);
        }

        [TestCase("content")]
        [TestCase("area")]
        public void Items_ValidContentOrStatisticsArea_IsCopiedSeparately(string keyKind)
        {
            Dictionary<string, object> definition = Definition();
            AddContents(definition);
            FeatureItemRequirement item = keyKind == "content"
                ? new FeatureItemRequirement("feature-0002", "automation-0001", null, new[] { "feature-0008" })
                : new FeatureItemRequirement("feature-0028", null, "tap", new[] { "feature-0006" });
            FeatureValidationResult<FeatureConfigurationSnapshot> result = _validator.Validate(definition, ImplementedFeatureRegistry.CreatePreviewSupport(), new[] { item }, 1, 1);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Items.Count, Is.EqualTo(1));
            Assert.That(result.Value.Items[0].AdditionalFeatureIds[0], Is.EqualTo(keyKind == "content" ? "feature-0008" : "feature-0006"));
            Assert.That(result.Value.Features["feature-0002"].Requested, Is.False);
        }

        [TestCase("owner", "UnknownFeature", "items[0].ownerFeatureId")]
        [TestCase("requirement", "UnknownFeature", "items[0].additionalFeatureIds[0]")]
        [TestCase("content", "UnknownContentReference", "items[0].contentId")]
        [TestCase("key", "InvalidItemKey", "items[0]")]
        [TestCase("area", "InvalidItemKey", "items[0].areaKey")]
        [TestCase("duplicateItem", "DuplicateItemRequirement", "items[1]")]
        [TestCase("duplicateRequirement", "DuplicateItemFeatureRequirement", "items[0].additionalFeatureIds[1]")]
        [TestCase("nullRequirements", "InvalidShape", "items[0]")]
        public void Items_InvalidReferencesOrKeys_AreRejected(string mutation, string code, string field)
        {
            FeatureItemRequirement item = new FeatureItemRequirement(mutation == "owner" ? "feature-9999" : "feature-0028",
                mutation == "content" || mutation == "key" ? "automation-9999" : null,
                mutation == "content" ? null : mutation == "area" ? "other" : "tap",
                mutation == "nullRequirements" ? null : mutation == "duplicateRequirement" ? new[] { "feature-0006", "feature-0006" } : new[] { mutation == "requirement" ? "feature-9999" : "feature-0006" });
            FeatureValidationResult<FeatureConfigurationSnapshot> result = _validator.Validate(Definition(), ImplementedFeatureRegistry.CreatePreviewSupport(), mutation == "duplicateItem" ? new[] { item, item } : new[] { item }, 1, 1);
            AssertError(result, code, field);
        }

        [Test]
        public void Snapshot_SourceMutationAndAttemptedWrite_CannotChangeCapturedValues()
        {
            Dictionary<string, object> profile = Profile();
            FeatureCatalog catalog = FeatureCatalog.FromIdentifierProfile(profile).Value;
            Dictionary<string, object> definition = Definition(Flag("feature-0005", true));
            AddContents(definition);
            List<string> requirements = new List<string> { "feature-0006" };
            List<FeatureItemRequirement> items = new List<FeatureItemRequirement> { new FeatureItemRequirement("feature-0028", null, "tap", requirements) };
            List<FeatureSupportInput.Registration> registrations = new List<FeatureSupportInput.Registration> { new FeatureSupportInput.Registration("feature-0005", "Test.ResourceHandler") };
            FeatureSupportInput support = new FeatureSupportInput(1, true, registrations);
            FeatureConfigurationSnapshot snapshot = new FeatureConfigurationValidator(catalog).Validate(definition, support, items, 1, 1).Value;
            profile.Clear();
            ((Dictionary<string, object>)((object[])definition["featureFlags"])[0])["requested"] = false;
            ((Dictionary<string, object>)((object[])definition["contents"])[0])["id"] = "resource-9999";
            definition.Clear();
            requirements.Clear();
            items.Clear();
            registrations.Clear();
            Assert.That(catalog.Definitions.Count, Is.EqualTo(30));
            Assert.That(snapshot.Features["feature-0005"].Requested, Is.True);
            Assert.That(snapshot.Contents[0].Id, Is.EqualTo("resource-0001"));
            Assert.That(snapshot.Contents[1].References[0].Id, Is.EqualTo("resource-0001"));
            Assert.That(snapshot.Items[0].AdditionalFeatureIds[0], Is.EqualTo("feature-0006"));
            Assert.That(snapshot.Support[0].ImplementationKey, Is.EqualTo("Test.ResourceHandler"));
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, FeatureSelection>)snapshot.Features).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<string>)snapshot.Items[0].AdditionalFeatureIds).Clear());
        }

        [TestCase("duplicateId", "DuplicateFeatureRegistryEntry")]
        [TestCase("duplicateDocument", "DuplicateFeatureDocument")]
        [TestCase("invalidId", "InvalidIdentifier")]
        [TestCase("missingFoundation", "MissingRequiredFoundation")]
        [TestCase("badDocument", "InvalidFeatureDocumentName")]
        [TestCase("schema", "UnsupportedIdentifierPolicySchema")]
        public void Catalog_InvalidProfile_FailsWithoutPartialRegistry(string mutation, string code)
        {
            Dictionary<string, object> profile = Profile();
            object[] rows = (object[])profile["featureRegistry"];
            Dictionary<string, object> row = (Dictionary<string, object>)rows[1];
            if (mutation == "schema")
            {
                profile["identifierPolicySchema"] = 4;
            }
            else if (mutation == "missingFoundation")
            {
                ((Dictionary<string, object>)rows[0])["documentName"] = "OtherFeature";
            }
            else
            {
                row[mutation == "duplicateId" || mutation == "invalidId" ? "id" : "documentName"] = mutation == "duplicateId" ? "feature-0001" : mutation == "invalidId" ? "feature-001" : mutation == "duplicateDocument" ? "FeatureConfiguration" : "../Other";
            }

            string before = FixtureJson.Snapshot(profile);
            FeatureValidationResult<FeatureCatalog> result = FeatureCatalog.FromIdentifierProfile(profile);
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(FixtureJson.Snapshot(profile), Is.EqualTo(before));
        }

        [Test]
        public void Diagnostic_SourcePathMutation_DoesNotChangeCapturedCausePath()
        {
            List<string> path = new List<string> { "feature-0003", "feature-0007", "feature-0005" };
            FeatureDiagnostic diagnostic = new FeatureDiagnostic("RequestedOff", "features", "feature-0003", "feature-0005", path);
            path.Clear();
            Assert.That(diagnostic.TargetId, Is.EqualTo("feature-0003"));
            Assert.That(diagnostic.CauseId, Is.EqualTo("feature-0005"));
            Assert.That(diagnostic.DependencyPath, Is.EqualTo(new[] { "feature-0003", "feature-0007", "feature-0005" }));
        }

        [Test]
        public void EvaluationIdentity_SameRevisionInDifferentScopes_PreservesDistinctOwners()
        {
            FeatureRevisionStamp revision = Valid(Definition()).Revision;
            FeatureEvaluationStamp first = new FeatureEvaluationStamp(revision, new FeatureEvaluationStamp.Scope(), 1);
            FeatureEvaluationStamp second = new FeatureEvaluationStamp(revision, new FeatureEvaluationStamp.Scope(), 1);
            Assert.That(first.Owner, Is.Not.SameAs(second.Owner));
            Assert.That(first.Configuration.GameId, Is.EqualTo("game-0001"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FeatureEvaluationStamp(revision, first.Owner, 0));
        }

        private FeatureConfigurationSnapshot Valid(Dictionary<string, object> definition)
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Validate(definition, ImplementedFeatureRegistry.CreatePreviewSupport());
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private FeatureValidationResult<FeatureConfigurationSnapshot> Validate(Dictionary<string, object> definition, FeatureSupportInput support)
        {
            return _validator.Validate(definition, support, new FeatureItemRequirement[0], 1, 1);
        }

        private void Failure(Dictionary<string, object> definition, string code, string field)
        {
            string before = FixtureJson.Snapshot(definition);
            AssertError(Validate(definition, ImplementedFeatureRegistry.CreatePreviewSupport()), code, field);
            Assert.That(FixtureJson.Snapshot(definition), Is.EqualTo(before));
        }

        private static void AssertError(FeatureValidationResult<FeatureConfigurationSnapshot> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        private static Dictionary<string, object> Profile()
        {
            return PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json");
        }

        private static Dictionary<string, object> Definition(params object[] flags)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { "definitionSchema", 1 }, { "gameId", "game-0001" }, { "contentRevision", 1 },
                { "themeId", "theme-0001" }, { "featureFlags", flags }, { "contents", new object[0] }
            };
        }

        private static Dictionary<string, object> Flag(string id, bool requested)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal) { { "id", id }, { "requested", requested } };
        }

        private static void AddContents(Dictionary<string, object> definition)
        {
            definition["contents"] = new object[]
            {
                new Dictionary<string, object> { { "id", "resource-0001" }, { "references", new object[0] } },
                new Dictionary<string, object> { { "id", "automation-0001" }, { "references", new object[]
                {
                    new Dictionary<string, object> { { "id", "resource-0001" }, { "expectedKind", "resource" } }
                } } }
            };
        }
    }
}
