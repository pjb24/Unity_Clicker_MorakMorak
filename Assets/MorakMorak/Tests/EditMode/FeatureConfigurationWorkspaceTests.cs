using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureConfigurationWorkspaceTests
    {
        [Test]
        public void Workspace_EditPrepareAndApply_AreSeparateAndUseDistinctPreviewAndExecutionScopes()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            workspace.Edit(ConfigurationTestData.Definition(), new FeatureItemRequirement[0]);
            Assert.That(workspace.Prepared, Is.Null);
            Assert.That(workspace.Applied, Is.Null);
            PreparedFeatureConfiguration candidate = workspace.Prepare(data.Catalog, data.Graph, data.Support(), 1).Value;
            Assert.That(workspace.Applied, Is.Null);
            AppliedFeatureConfiguration applied = data.Apply(workspace, candidate);
            Assert.That(applied.Availability.Stamp.Owner, Is.Not.SameAs(candidate.Preview.Stamp.Owner));
            Assert.That(applied.Availability.Stamp.Configuration, Is.SameAs(candidate.Configuration.Revision));
            Assert.That(workspace.Applied, Is.SameAs(applied));
        }

        [Test]
        public void Workspace_InvalidPrepareAndFailedOpen_PreserveDraftAppliedAndPriorCandidate()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition());
            AppliedFeatureConfiguration applied = data.Apply(workspace, candidate);
            ConfigurationDraft draft = workspace.Draft;
            ConfigurationTestData.Error(workspace.Open("{", new FeatureItemRequirement[0], data.Catalog, data.Graph, data.Support(), 1), "InvalidJson");
            Assert.That(workspace.Draft, Is.SameAs(draft));
            Assert.That(workspace.Prepared, Is.SameAs(candidate));
            Assert.That(workspace.Applied, Is.SameAs(applied));
            workspace.Edit("{", new FeatureItemRequirement[0]);
            ConfigurationTestData.Error(workspace.Prepare(data.Catalog, data.Graph, data.Support(), 1), "InvalidJson");
            Assert.That(workspace.Draft.Text, Is.EqualTo("{"));
            Assert.That(workspace.Applied, Is.SameAs(applied));
            ConfigurationTestData.Error(workspace.Apply(candidate, ConfigurationRestoreContext.NewGame()), "StaleConfigurationCandidate");
        }

        [TestCase(ConfigurationLifetime.Running)]
        [TestCase(ConfigurationLifetime.Suspended)]
        [TestCase(ConfigurationLifetime.Closing)]
        [TestCase(ConfigurationLifetime.Closed)]
        public void Apply_ActiveSuspendedOrClosingSession_IsRejectedWithoutChangingApplied(ConfigurationLifetime lifetime)
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration original = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            ConfigurationTestData.Running(workspace);
            if (lifetime == ConfigurationLifetime.Suspended)
            {
                workspace.Transition(lifetime);
            }

            if (lifetime == ConfigurationLifetime.Closing || lifetime == ConfigurationLifetime.Closed)
            {
                workspace.Transition(ConfigurationLifetime.Closing);
            }

            if (lifetime == ConfigurationLifetime.Closed)
            {
                workspace.Transition(ConfigurationLifetime.Closed);
            }

            PreparedFeatureConfiguration next = data.Open(workspace, ConfigurationTestData.Definition(2, false));
            ConfigurationTestData.Error(workspace.Apply(next, ConfigurationRestoreContext.NewGame()), "LiveConfigurationChangeNotSupported");
            Assert.That(workspace.Applied, Is.SameAs(original));
            Assert.That(workspace.Draft.Text, Is.EqualTo(next.Draft.Text));
            Assert.That(original.Candidate.Configuration.Features["feature-0007"].Requested, Is.True);
        }

        [Test]
        public void Apply_Initializing_IsAllowedButLifetimeCannotBeResetFromRunning()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            workspace.Transition(ConfigurationLifetime.Initializing);
            data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            Assert.That(workspace.Transition(ConfigurationLifetime.Running).IsValid, Is.True);
            ConfigurationTestData.Error(workspace.Transition(ConfigurationLifetime.Initializing), "InvalidConfigurationLifetime");
            ConfigurationTestData.Error(workspace.Transition(ConfigurationLifetime.Editing), "InvalidConfigurationLifetime");
        }

        [TestCase(1, "ConfigurationRevisionConflict")]
        [TestCase(0, "StaleConfigurationRevision")]
        public void Apply_ChangedDefinitionRequiresIncreasingContentRevision(int change, string code)
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration previous = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(2)));
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition(change == 1 ? 2 : 1, false));
            ConfigurationTestData.Error(workspace.Apply(candidate, ConfigurationRestoreContext.NewGame()), code);
            Assert.That(workspace.Applied, Is.SameAs(previous));
        }

        [Test]
        public void Apply_UnknownOrChangedProgressCompatibility_IsHeldWithoutDeletion()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration previous = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            PreparedFeatureConfiguration changed = data.Open(workspace, ConfigurationTestData.Definition(2, false));
            ConfigurationTestData.Error(workspace.Apply(changed, ConfigurationRestoreContext.Unknown()), "CompatibilityReviewRequired");
            ConfigurationTestData.Error(workspace.Apply(changed, ConfigurationRestoreContext.Existing(previous)), "CompatibilityReviewRequired");
            Assert.That(workspace.Applied, Is.SameAs(previous));
            Assert.That(previous.Candidate.Configuration.Features["feature-0005"].Requested, Is.True);
        }

        [Test]
        public void Apply_SameBundleWithExistingProgress_IsAccepted()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration previous = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            PreparedFeatureConfiguration same = data.Open(workspace, ConfigurationTestData.Definition());
            Assert.That(workspace.Apply(same, ConfigurationRestoreContext.Existing(previous)).IsValid, Is.True);
            Assert.That(workspace.Applied.Availability.Stamp.EvaluationRevision, Is.EqualTo(2));
        }

        [TestCase("support")]
        [TestCase("graph")]
        [TestCase("policy")]
        public void Apply_EnvironmentRevisionChangeRequiresProgressReview(string field)
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration previous = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            FeatureDependencyGraph graph = field == "graph" ? FeatureDependencyGraph.Validate(data.Graph.FeatureIds, data.Graph.Dependencies, 2).Value : data.Graph;
            PreparedFeatureConfiguration next = data.Open(workspace, ConfigurationTestData.Definition(), data.Support(field == "support" ? 2 : 1), null, graph, field == "policy" ? 2 : 1);
            ConfigurationTestData.Error(workspace.Apply(next, ConfigurationRestoreContext.Existing(previous)), "CompatibilityReviewRequired");
            Assert.That(workspace.Applied, Is.SameAs(previous));
        }

        [TestCase("support")]
        [TestCase("graph")]
        public void Apply_SameEnvironmentRevisionWithDifferentContents_IsConflict(string field)
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration previous = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            FeatureSupportInput support = data.Support();
            FeatureDependencyGraph graph = data.Graph;
            if (field == "support")
            {
                support = new FeatureSupportInput(1, true, new FeatureSupportInput.Registration[0]);
            }
            else
            {
                graph = FeatureDependencyGraph.Validate(data.Graph.FeatureIds, new FeatureDependency[0], 1).Value;
            }

            PreparedFeatureConfiguration next = data.Open(workspace, ConfigurationTestData.Definition(), support, null, graph);
            ConfigurationTestData.Error(workspace.Apply(next, ConfigurationRestoreContext.NewGame()), "ConfigurationRevisionConflict");
            Assert.That(workspace.Applied, Is.SameAs(previous));
        }

        [Test]
        public void Apply_TestSupportIsRejectedByDefaultAndDifferentGameIsNotMerged()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace production = ConfigurationTestData.Workspace(false);
            ConfigurationTestData.Error(production.Apply(data.Open(production, ConfigurationTestData.Definition()), ConfigurationRestoreContext.NewGame()), "TestFeatureSupportNotAllowed");
            Assert.That(production.Applied, Is.Null);
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            PreparedFeatureConfiguration other = data.Open(workspace, ConfigurationTestData.Definition(2, true, true, true, "", "game-0002"));
            ConfigurationTestData.Error(workspace.Apply(other, ConfigurationRestoreContext.NewGame()), "ConfigurationOwnerMismatch");
        }

        [TestCase("self")]
        [TestCase("parent")]
        [TestCase("unsupported")]
        public void Execution_BlockedFeature_DoesNotCallHandlerSubtractQuantityOrAppendRecord(string kind)
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition(1, kind != "parent", kind != "self"), data.Support(1, kind != "unsupported"));
            AppliedFeatureConfiguration applied = data.Apply(workspace, candidate);
            ConfigurationTestData.Running(workspace);
            int calls = 0, quantity = 7;
            List<string> records = new List<string>{"original"};
            ConfigurationTestData.Error(workspace.ExecuteFeature(applied, "feature-0007", () =>
            {
                calls++;
                quantity--;
                records.Add("changed");
            }

            ), "FeatureUnavailable");
            Assert.That(calls, Is.Zero);
            Assert.That(quantity, Is.EqualTo(7));
            Assert.That(records, Is.EqualTo(new[]{"original"}));
            Assert.That(applied.Candidate.Configuration.Features["feature-0003"].Requested, Is.True);
        }

        [Test]
        public void Execution_SupportedTestHandler_IsCalledExactlyOnceWithAppliedStamp()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration applied = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            ConfigurationTestData.Running(workspace);
            int calls = 0, quantity = 7;
            List<string> records = new List<string>();
            FeatureValidationResult<FeatureExecutionReceipt> result = workspace.ExecuteFeature(applied, "feature-0007", () =>
            {
                calls++;
                quantity--;
                records.Add("done");
            }

            );
            Assert.That(result.IsValid, Is.True);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(quantity, Is.EqualTo(6));
            Assert.That(records.Count, Is.EqualTo(1));
            Assert.That(result.Value.Stamp, Is.SameAs(applied.Availability.Stamp));
        }

        [Test]
        public void Execution_StaleOrForeignAppliedToken_IsRejectedEvenWithMatchingRevisionNumbers()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration first = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            AppliedFeatureConfiguration second = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            FeatureConfigurationWorkspace other = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration foreign = data.Apply(other, data.Open(other, ConfigurationTestData.Definition()));
            ConfigurationTestData.Running(workspace);
            int calls = 0;
            ConfigurationTestData.Error(workspace.ExecuteFeature(first, "feature-0007", () => calls++), "StaleFeatureEvaluation");
            ConfigurationTestData.Error(workspace.ExecuteFeature(foreign, "feature-0007", () => calls++), "StaleFeatureEvaluation");
            Assert.That(calls, Is.Zero);
            Assert.That(workspace.Applied, Is.SameAs(second));
        }

        [Test]
        public void Execution_ItemBlockAndMissingItem_DoNotFallBackToAvailableMenuFeature()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            FeatureItemRequirement item = new FeatureItemRequirementBuilder(data.Catalog).Statistics("tap").Value;
            string extra = ",{\"id\":\"feature-0028\",\"requested\":true},{\"id\":\"feature-0006\",\"requested\":false}";
            AppliedFeatureConfiguration applied = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(1, true, true, true, extra), null, new[]{item}));
            ConfigurationTestData.Running(workspace);
            int calls = 0;
            Assert.That(applied.Availability.Features["feature-0028"].IsAvailable, Is.True);
            ConfigurationTestData.Error(workspace.ExecuteItem(applied, "feature-0028", null, "tap", () => calls++), "FeatureItemUnavailable");
            ConfigurationTestData.Error(workspace.ExecuteItem(applied, "feature-0028", null, "overall", () => calls++), "UnknownItemRequirement");
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Execution_ReentrantMutationAndExecution_AreRejectedAndGuardIsReleasedAfterHandlerError()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration applied = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition()));
            ConfigurationTestData.Running(workspace);
            workspace.ExecuteFeature(applied, "feature-0007", () =>
            {
                ConfigurationTestData.Error(workspace.Edit("changed", new FeatureItemRequirement[0]), "ConfigurationRequestInProgress");
                ConfigurationTestData.Error(workspace.ExecuteFeature(applied, "feature-0007", () => Assert.Fail("Nested handler")), "ConfigurationRequestInProgress");
            }

            );
            Assert.Throws<InvalidOperationException>(() => workspace.ExecuteFeature(applied, "feature-0007", () =>
            {
                throw new InvalidOperationException("handler");
            }

            ));
            Assert.That(workspace.ExecuteFeature(applied, "feature-0007", () =>
            {
            }

            ).IsValid, Is.True);
        }

        [Test]
        public void Candidate_EditAfterPrepareOrForeignOwner_CannotApplyAndSourceCollectionsAreCopied()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            List<FeatureItemRequirement> items = new List<FeatureItemRequirement>{new FeatureItemRequirementBuilder(data.Catalog).Statistics("tap").Value};
            PreparedFeatureConfiguration first = data.Open(workspace, ConfigurationTestData.Definition(), null, items);
            items.Clear();
            Assert.That(first.Draft.Items.Count, Is.EqualTo(1));
            FeatureConfigurationWorkspace other = ConfigurationTestData.Workspace();
            ConfigurationTestData.Error(other.Apply(first, ConfigurationRestoreContext.NewGame()), "StaleConfigurationCandidate");
            workspace.Edit(ConfigurationTestData.Definition(2), new FeatureItemRequirement[0]);
            ConfigurationTestData.Error(workspace.Apply(first, ConfigurationRestoreContext.NewGame()), "StaleConfigurationCandidate");
            Assert.That(workspace.Applied, Is.Null);
        }

        [Test]
        public void Apply_ParentOffOnRoundTrip_PreservesChildRequestAndOldSnapshots()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            AppliedFeatureConfiguration off = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(1, false)));
            AppliedFeatureConfiguration on = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(2)));
            AppliedFeatureConfiguration offAgain = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(3, false)));
            Assert.That(off.Availability.Features["feature-0007"].IsAvailable, Is.False);
            Assert.That(on.Availability.Features["feature-0007"].IsAvailable, Is.True);
            Assert.That(offAgain.Availability.Features["feature-0007"].IsAvailable, Is.False);
            Assert.That(off.Candidate.Configuration.Features["feature-0007"].Requested, Is.True);
            Assert.That(offAgain.Candidate.Configuration.Features["feature-0007"].Requested, Is.True);
            Assert.That(off.Candidate.Configuration.Features["feature-0005"].Requested, Is.False);
        }

        [Test]
        public void Execution_ItemEffectBlocked_PreservesTestInventoryAndRecords()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            FeatureItemRequirement item = new FeatureItemRequirementBuilder(data.Catalog).InventoryItem("item-production-boost-0001", "feature-0022").Value;
            string extra = ",{\"id\":\"feature-0021\",\"requested\":true},{\"id\":\"feature-0022\",\"requested\":true},{\"id\":\"feature-0017\",\"requested\":false}";
            string text = ConfigurationTestData.Definition(1, true, true, true, extra).Replace("\"contents\":[]", "\"contents\":[{\"id\":\"item-production-boost-0001\",\"references\":[]}]");
            AppliedFeatureConfiguration applied = data.Apply(workspace, data.Open(workspace, text, null, new[]{item}));
            ConfigurationTestData.Running(workspace);
            int quantity = 13, records = 2, effects = 0;
            ConfigurationTestData.Error(workspace.ExecuteItem(applied, "feature-0021", "item-production-boost-0001", null, () =>
            {
                quantity--;
                records++;
                effects++;
            }

            ), "FeatureItemUnavailable");
            Assert.That(quantity, Is.EqualTo(13));
            Assert.That(records, Is.EqualTo(2));
            Assert.That(effects, Is.Zero);
        }

        [Test]
        public void Execution_AvailableItem_UsesSameAppliedEvaluationAndCallsOnce()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            FeatureItemRequirement item = new FeatureItemRequirementBuilder(data.Catalog).Statistics("overall").Value;
            string extra = ",{\"id\":\"feature-0028\",\"requested\":true}";
            AppliedFeatureConfiguration applied = data.Apply(workspace, data.Open(workspace, ConfigurationTestData.Definition(1, true, true, true, extra), null, new[]{item}));
            ConfigurationTestData.Running(workspace);
            int calls = 0;
            FeatureValidationResult<FeatureExecutionReceipt> result = workspace.ExecuteItem(applied, "feature-0028", null, "overall", () => calls++);
            Assert.That(result.IsValid, Is.True);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(result.Value.Stamp, Is.SameAs(applied.Availability.Stamp));
        }

        [TestCase(0, 1)]
        [TestCase(2147483646, 2147483647)]
        public void Revision_Next_UsesPositiveBoundedIntegers(int current, int expected)
        {
            Assert.That(ConfigurationRevisionRules.Next(current).Value.Value, Is.EqualTo(expected));
        }

        [TestCase(-1)]
        [TestCase(int.MaxValue)]
        public void Revision_ExhaustionOrInvalidInput_DoesNotWrap(int current)
        {
            ConfigurationTestData.Error(ConfigurationRevisionRules.Next(current), "ConfigurationRevisionExhausted");
        }
    }
}
