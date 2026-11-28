using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureItemAvailabilityTests
    {
        private FeatureCatalog _catalog;
        private FeatureDependencyGraph _graph;
        private FeatureItemRequirementBuilder _builder;
        [SetUp]
        public void SetUp()
        {
            _catalog = FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json")).Value;
            _graph = FeatureDependencyGraph.FromDefinition(PolicyCases.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json"), _catalog).Value;
            _builder = new FeatureItemRequirementBuilder(_catalog);
        }

        [Test]
        public void Statistics_TapOff_BlocksOnlyTapAreaAndPreservesMenu()
        {
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{Stats("tap"), Stats("automation"), Stats("overall")}, "feature-0006"));
            Assert.That(result.Features["feature-0028"].IsAvailable, Is.True);
            Assert.That(Area(result, "tap").IsAvailable, Is.False);
            Assert.That(Area(result, "automation").IsAvailable, Is.True);
            Assert.That(Area(result, "overall").IsAvailable, Is.True);
            Assert.That(Reasons(Area(result, "tap")), Is.EqualTo(new[]{"feature-0006|RequestedOff|feature-0006"}));
        }

        [Test]
        public void Statistics_ProductionOff_DoesNotBlockOverallOrTapArea()
        {
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{Stats("overall"), Stats("automation"), Stats("tap")}, "feature-0007"));
            Assert.That(result.Features["feature-0028"].IsAvailable, Is.True);
            Assert.That(Area(result, "automation").IsAvailable, Is.False);
            Assert.That(Area(result, "overall").IsAvailable, Is.True);
            Assert.That(Area(result, "tap").IsAvailable, Is.True);
        }

        [Test]
        public void PurchaseTargets_OnePurchaseFeatureOff_PreservesOtherTargetAndAutoPurchase()
        {
            FeatureItemRequirement automation = Item(_builder.PurchaseTarget("AutoPurchase", "automation-0001", "feature-0008"));
            FeatureItemRequirement tap = Item(_builder.PurchaseTarget("AutoPurchase", "upgrade-tap-0001", "feature-0009"));
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{automation, tap}, "feature-0008"));
            Assert.That(result.Features["feature-0002"].IsAvailable, Is.True);
            Assert.That(Content(result, "automation-0001").IsAvailable, Is.False);
            Assert.That(Content(result, "upgrade-tap-0001").IsAvailable, Is.True);
        }

        [Test]
        public void PurchaseLimit_Off_DoesNotDisableItsTargetPurchaseFunction()
        {
            FeatureItemRequirement limit = Item(_builder.PurchaseTarget("PurchaseLimit", "automation-0001", "feature-0008"));
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{limit}, "feature-0020"));
            Assert.That(result.Features["feature-0008"].IsAvailable, Is.True);
            Assert.That(Content(result, "automation-0001").IsAvailable, Is.False);
            Assert.That(Reasons(Content(result, "automation-0001")), Is.EqualTo(new[]{"feature-0020|RequestedOff|feature-0020"}));
        }

        [TestCase("feature-0017")]
        [TestCase("feature-0022")]
        public void Inventory_BoostEffectOrUsageOff_BlocksOnlyBoostItem(string off)
        {
            FeatureItemRequirement boost = Item(_builder.InventoryItem("item-production-boost-0001", "feature-0022"));
            FeatureItemRequirement instant = Item(_builder.InventoryItem("item-instant-resource-0001", "feature-0023"));
            FeatureConfigurationSnapshot configuration = ValidConfiguration(new[]{boost, instant}, off);
            FeatureAvailabilitySnapshot result = Evaluate(configuration);
            Assert.That(result.Features["feature-0021"].IsAvailable, Is.True);
            Assert.That(Content(result, "item-production-boost-0001").IsAvailable, Is.False);
            Assert.That(Content(result, "item-instant-resource-0001").IsAvailable, Is.True);
            Assert.That(configuration.Items.Count, Is.EqualTo(2));
            Assert.That(configuration.Contents.Count, Is.EqualTo(7));
            Assert.That(configuration.Features["feature-0023"].Requested, Is.True);
        }

        [Test]
        public void Conditional_AchievementsOff_DoesNotDisableIndependentMilestoneBonus()
        {
            FeatureItemRequirement achievement = Conditional("Achievements", "achievement-0001", new[]{"feature-0007"}, new[]{"feature-0007"});
            FeatureItemRequirement bonus = Conditional("MilestoneBonus", "milestone-0001", new[]{"feature-0007"}, new[]{"feature-0007"});
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{achievement, bonus}, "feature-0025"));
            Assert.That(Content(result, "achievement-0001").IsAvailable, Is.False);
            Assert.That(Content(result, "milestone-0001").IsAvailable, Is.True);
            Assert.That(result.Features["feature-0016"].IsAvailable, Is.True);
        }

        [Test]
        public void Builder_ConditionAndEffectOverlap_IsOneRequirementAndCopiesBothInputLists()
        {
            List<string> condition = new List<string>{"feature-0006"};
            List<string> effect = new List<string>{"feature-0006", "feature-0017"};
            FeatureItemRequirement item = Item(_builder.Conditional("Achievements", "achievement-0001", condition, effect));
            condition.Clear();
            effect.Clear();
            Assert.That(item.AdditionalFeatureIds, Is.EqualTo(new[]{"feature-0006", "feature-0017"}));
        }

        [TestCase("ProductionReward")]
        [TestCase("CooldownReward")]
        public void Builder_ConditionalReward_RequiresCommonConditionService(string owner)
        {
            FeatureItemRequirement item = Conditional(owner, "reward-0001", new string[0], new string[0]);
            Assert.That(item.AdditionalFeatureIds, Is.EqualTo(new[]{"feature-0027"}));
        }

        [Test]
        public void Configuration_InventoryRowWithNonItemContent_IsRejected()
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Configuration(new[]{new FeatureItemRequirement("feature-0021", "automation-0001", null, new[]{"feature-0022"})});
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo("ReferenceKindMismatch"));
        }

        [TestCase("Achievements", "achievement-0001")]
        [TestCase("MilestoneBonus", "milestone-0001")]
        [TestCase("ConditionalUnlock", "reward-0001")]
        [TestCase("CriticalTapBonus", "reward-0001")]
        public void Conditional_ConditionAndEffectRequirements_AreBothInspected(string owner, string content)
        {
            FeatureItemRequirement item = Conditional(owner, content, new[]{"feature-0006"}, new[]{"feature-0017"});
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{item}, "feature-0006", "feature-0017"));
            FeatureItemAvailabilityState state = Content(result, content);
            Assert.That(state.IsAvailable, Is.False);
            Assert.That(HasCause(state, "feature-0006"), Is.True);
            Assert.That(HasCause(state, "feature-0017"), Is.True);
            Assert.That(item.AdditionalFeatureIds, Is.EqualTo(new[]{"feature-0006", "feature-0017"}));
        }

        [Test]
        public void Items_CommonCause_KeepsOwnerAndAdditionalPathsWithoutChangingFeatureResults()
        {
            FeatureItemRequirement item = new FeatureItemRequirement("feature-0028", null, "tap", new[]{"feature-0006", "feature-0028"});
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{item}, "feature-0005"));
            Assert.That(Reasons(Area(result, "tap")), Is.EqualTo(new[]{"feature-0005|RequestedOff|feature-0006>feature-0005,feature-0028>feature-0005"}));
            Assert.That(result.Features["feature-0028"].BlockReasons[0].Paths.Count, Is.EqualTo(1));
            Assert.That(result.Stamp.Configuration.GraphRevision, Is.EqualTo(1));
        }

        [Test]
        public void Items_UnsupportedDependency_PreservesRequestedValueAndBothCauseKinds()
        {
            FeatureConfigurationSnapshot original = ValidConfiguration(new[]{Stats("tap")}, "feature-0006");
            Dictionary<string, FeatureSelection> selections = new Dictionary<string, FeatureSelection>(original.Features);
            selections["feature-0006"] = new FeatureSelection("feature-0006", false, true, false);
            List<FeatureSupportInput.Registration> support = new List<FeatureSupportInput.Registration>();
            foreach (FeatureSupportInput.Registration entry in original.Support)
            {
                if (entry.FeatureId != "feature-0006")
                {
                    support.Add(entry);
                }
            }

            FeatureConfigurationSnapshot source = Copy(original, selections, support, original.Items);
            FeatureAvailabilitySnapshot result = Evaluate(source);
            Assert.That(Reasons(Area(result, "tap")), Is.EqualTo(new[]{"feature-0006|RequestedOff|feature-0006", "feature-0006|NotImplemented|feature-0006"}));
            Assert.That(source.Features["feature-0028"].Requested, Is.True);
            Assert.That(result.Features["feature-0028"].IsAvailable, Is.True);
        }

        [Test]
        public void Items_ProvisionAvailable_DoesNotExecuteConditionsCostsLimitsOrConsumption()
        {
            FeatureAvailabilitySnapshot result = Evaluate(ValidConfiguration(new[]{Conditional("Achievements", "achievement-0001", new[]{"feature-0006"}, new[]{"feature-0007"})}));
            Assert.That(Content(result, "achievement-0001").IsAvailable, Is.True);
            Assert.That(Content(result, "achievement-0001").BlockReasons, Is.Empty);
            // No gameplay condition/currency/quantity is accepted or returned by this evaluator.
            Assert.That(result.Items.Count, Is.EqualTo(1));
        }

        [Test]
        public void Items_OrderAndImmutableOutput_AreIndependentOfInputOrderAndCulture()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                List<FeatureItemRequirement> items = new List<FeatureItemRequirement>{Stats("tap"), Stats("overall"), Stats("automation")};
                FeatureConfigurationSnapshot source = ValidConfiguration(items, "feature-0006");
                FeatureAvailabilitySnapshot result = Evaluate(source);
                items.Clear();
                Assert.That(result.Items[0].Requirement.AreaKey, Is.EqualTo("automation"));
                Assert.That(result.Items[1].Requirement.AreaKey, Is.EqualTo("overall"));
                Assert.That(result.Items[2].Requirement.AreaKey, Is.EqualTo("tap"));
                Assert.Throws<NotSupportedException>(() => ((IList<FeatureItemAvailabilityState>)result.Items).Clear());
                Assert.Throws<NotSupportedException>(() => ((IList<string>)Area(result, "tap").BlockReasons[0].Paths[0]).Clear());
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [TestCase("null", "InvalidShape")]
        [TestCase("missingContent", "UnknownContentReference")]
        [TestCase("missingOwner", "UnknownFeature")]
        [TestCase("missingRequirement", "UnknownFeature")]
        [TestCase("duplicate", "DuplicateItemRequirement")]
        [TestCase("duplicateRequirement", "DuplicateItemFeatureRequirement")]
        [TestCase("missingRequirements", "InvalidShape")]
        [TestCase("invalidKey", "InvalidItemKey")]
        public void Items_InvalidSnapshot_IsRejectedWithoutPartialFeatureOrItemResult(string mutation, string code)
        {
            FeatureConfigurationSnapshot original = ValidConfiguration(new[]{Stats("tap")});
            FeatureItemRequirement item = new FeatureItemRequirement(mutation == "missingOwner" ? "feature-9999" : "feature-0028", mutation == "missingContent" ? "item-9999" : mutation == "invalidKey" ? "item-0001" : null, mutation == "missingContent" ? null : "tap", mutation == "missingRequirements" ? null : mutation == "duplicateRequirement" ? new[]{"feature-0006", "feature-0006"} : new[]{mutation == "missingRequirement" ? "feature-9999" : "feature-0006"});
            FeatureItemRequirement[] items = mutation == "duplicate" ? new[]{item, item} : new[]{mutation == "null" ? null : item};
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Run(Copy(original, new Dictionary<string, FeatureSelection>(original.Features), original.Support, items));
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Does.StartWith("items["));
            Assert.That(original.Items.Count, Is.EqualTo(1));
        }

        [TestCase("tap", "feature-0006")]
        [TestCase("automation", "feature-0007")]
        public void Configuration_MissingConventionalStatisticsRequirement_IsRejected(string area, string expected)
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Configuration(new[]{new FeatureItemRequirement("feature-0028", null, area, new string[0])});
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo("MissingItemFeatureRequirement"));
            Assert.That(result.Error.CauseId, Is.EqualTo(expected));
        }

        [TestCase("feature-0002", "automation-0001")]
        [TestCase("feature-0020", "automation-0001")]
        [TestCase("feature-0021", "item-production-boost-0001")]
        public void Configuration_MissingPurchaseOrItemEffectRequirement_IsRejected(string owner, string content)
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Configuration(new[]{new FeatureItemRequirement(owner, content, null, new string[0])});
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo("MissingItemFeatureRequirement"));
        }

        [TestCase("statistics", "InvalidItemKey")]
        [TestCase("purchaseOwner", "InvalidItemOwner")]
        [TestCase("purchaseFeature", "InvalidPurchaseFeature")]
        [TestCase("itemKind", "ReferenceKindMismatch")]
        [TestCase("itemEffect", "InvalidItemEffectFeature")]
        [TestCase("conditionNull", "InvalidShape")]
        [TestCase("effectNull", "InvalidShape")]
        [TestCase("unknown", "UnknownFeature")]
        [TestCase("duplicate", "DuplicateItemFeatureRequirement")]
        public void Builder_InvalidRolesOrExplicitRequirementSources_AreRejected(string mutation, string code)
        {
            FeatureValidationResult<FeatureItemRequirement> result;
            switch (mutation)
            {
                case "statistics":
                    result = _builder.Statistics("other");
                    break;
                case "purchaseOwner":
                    result = _builder.PurchaseTarget("Resource", "automation-0001", "feature-0008");
                    break;
                case "purchaseFeature":
                    result = _builder.PurchaseTarget("AutoPurchase", "automation-0001", "feature-0005");
                    break;
                case "itemKind":
                    result = _builder.InventoryItem("automation-0001", "feature-0022");
                    break;
                case "itemEffect":
                    result = _builder.InventoryItem("item-production-boost-0001", "feature-0005");
                    break;
                default:
                    result = _builder.Conditional("Achievements", "achievement-0001", mutation == "conditionNull" ? null : mutation == "duplicate" ? new[]{"feature-0006", "feature-0006"} : new[]{"feature-0006"}, mutation == "effectNull" ? null : new[]{mutation == "unknown" ? "feature-9999" : "feature-0007"});
                    break;
            }

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
        }

        [TestCase(3987, true)]
        [TestCase(3988, false)]
        public void Items_PathBudgetIncludesFeatureCosts_AcceptsExactlyLimitAndRejectsNextItem(int count, bool valid)
        {
            List<string> nodes = new List<string>();
            List<FeatureDependency> edges = new List<FeatureDependency>();
            Dictionary<string, FeatureSelection> selections = new Dictionary<string, FeatureSelection>();
            List<FeatureSupportInput.Registration> support = new List<FeatureSupportInput.Registration>();
            for (int index = 1; index <= 25; index++)
            {
                string id = "feature-" + index.ToString("D4", CultureInfo.InvariantCulture);
                nodes.Add(id);
                selections.Add(id, new FeatureSelection(id, index != 1, true, true));
                support.Add(new FeatureSupportInput.Registration(id, "Test.Handler"));
                if (index > 1)
                {
                    edges.Add(new FeatureDependency(id, nodes[index - 2], FeatureRequirementKind.Parent));
                }
            }

            FeatureDependencyGraph graph = FeatureDependencyGraph.Validate(nodes, edges, 1).Value;
            List<FeatureConfigurationSnapshot.Content> contents = new List<FeatureConfigurationSnapshot.Content>();
            List<FeatureItemRequirement> items = new List<FeatureItemRequirement>();
            for (int index = 1; index <= count; index++)
            {
                string id = "item-" + index.ToString("D4", CultureInfo.InvariantCulture);
                contents.Add(new FeatureConfigurationSnapshot.Content(id, new FeatureConfigurationSnapshot.Reference[0]));
                items.Add(new FeatureItemRequirement(nodes[24], id, null, new string[0]));
            }

            FeatureConfigurationSnapshot source = new FeatureConfigurationSnapshot(new FeatureRevisionStamp("game-0001", 1, 1, 1, 1, 1), "theme-0001", true, selections, support, items, contents);
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = new FeatureAvailabilityEvaluator().Evaluate(source, graph, new FeatureEvaluationStamp.Scope(), 1);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (valid)
            {
                Assert.That(result.Value.PathTokens, Is.EqualTo(100000));
                Assert.That(result.Value.Items.Count, Is.EqualTo(3987));
            }
            else
            {
                Assert.That(result.Value, Is.Null);
                Assert.That(result.Error.Code, Is.EqualTo("FeatureEvaluationBudgetExceeded"));
                Assert.That(result.Error.Field, Is.EqualTo("items[3987].paths"));
            }

            Assert.That(source.Items.Count, Is.EqualTo(count));
        }

        private FeatureItemRequirement Stats(string area)
        {
            return Item(_builder.Statistics(area));
        }

        private FeatureItemRequirement Conditional(string owner, string content, string[] condition, string[] effect)
        {
            return Item(_builder.Conditional(owner, content, condition, effect));
        }

        private static FeatureItemRequirement Item(FeatureValidationResult<FeatureItemRequirement> result)
        {
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private FeatureValidationResult<FeatureConfigurationSnapshot> Configuration(IEnumerable<FeatureItemRequirement> items, params string[] off)
        {
            HashSet<string> disabled = new HashSet<string>(off, StringComparer.Ordinal);
            List<object> flags = new List<object>();
            List<FeatureSupportInput.Registration> support = new List<FeatureSupportInput.Registration>();
            foreach (string id in _catalog.Definitions.Keys)
            {
                flags.Add(new Dictionary<string, object>{{"id", id}, {"requested", !disabled.Contains(id)}});
                support.Add(new FeatureSupportInput.Registration(id, "Test.Handler"));
            }

            List<object> contents = new List<object>();
            foreach (string id in new[]{"automation-0001", "upgrade-tap-0001", "achievement-0001", "milestone-0001", "reward-0001", "item-production-boost-0001", "item-instant-resource-0001"})
            {
                contents.Add(new Dictionary<string, object>{{"id", id}, {"references", new object[0]}});
            }

            Dictionary<string, object> definition = new Dictionary<string, object>{{"definitionSchema", 1}, {"gameId", "game-0001"}, {"contentRevision", 1}, {"themeId", "theme-0001"}, {"featureFlags", flags.ToArray()}, {"contents", contents.ToArray()}};
            return new FeatureConfigurationValidator(_catalog).Validate(definition, new FeatureSupportInput(1, true, support), items, 1, 1);
        }

        private FeatureConfigurationSnapshot ValidConfiguration(IEnumerable<FeatureItemRequirement> items, params string[] off)
        {
            FeatureValidationResult<FeatureConfigurationSnapshot> result = Configuration(items, off);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private FeatureValidationResult<FeatureAvailabilitySnapshot> Run(FeatureConfigurationSnapshot source)
        {
            return new FeatureAvailabilityEvaluator().Evaluate(source, _graph, new FeatureEvaluationStamp.Scope(), 1);
        }

        private FeatureAvailabilitySnapshot Evaluate(FeatureConfigurationSnapshot source)
        {
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Run(source);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static FeatureConfigurationSnapshot Copy(FeatureConfigurationSnapshot source, IDictionary<string, FeatureSelection> features, IEnumerable<FeatureSupportInput.Registration> support, IEnumerable<FeatureItemRequirement> items)
        {
            return new FeatureConfigurationSnapshot(source.Revision, source.ThemeId, source.IsTestSupport, features, support, items, source.Contents);
        }

        private static FeatureItemAvailabilityState Area(FeatureAvailabilitySnapshot result, string area)
        {
            foreach (FeatureItemAvailabilityState item in result.Items)
            {
                if (item.Requirement.AreaKey == area)
                {
                    return item;
                }
            }

            Assert.Fail("Expected area missing: " + area);
            return null;
        }

        private static FeatureItemAvailabilityState Content(FeatureAvailabilitySnapshot result, string content)
        {
            foreach (FeatureItemAvailabilityState item in result.Items)
            {
                if (item.Requirement.ContentId == content)
                {
                    return item;
                }
            }

            Assert.Fail("Expected content missing: " + content);
            return null;
        }

        private static bool HasCause(FeatureItemAvailabilityState item, string id)
        {
            foreach (FeatureBlockReason reason in item.BlockReasons)
            {
                if (reason.CauseFeatureId == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> Reasons(FeatureItemAvailabilityState item)
        {
            List<string> result = new List<string>();
            foreach (FeatureBlockReason reason in item.BlockReasons)
            {
                List<string> paths = new List<string>();
                foreach (IReadOnlyList<string> path in reason.Paths)
                {
                    paths.Add(string.Join(">", path));
                }

                result.Add(reason.CauseFeatureId + "|" + reason.Kind + "|" + string.Join(",", paths));
            }

            return result;
        }
    }
}
