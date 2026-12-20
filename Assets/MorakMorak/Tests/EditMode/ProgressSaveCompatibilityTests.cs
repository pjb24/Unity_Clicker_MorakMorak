using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveCompatibilityTests
    {
        private const string LocalSaveId = "feature-0030";
        private const string OfflineId = "feature-0003";
        private const string ProductionId = "feature-0007";
        private const string PurchaseId = "feature-0008";
        private const string Provenance = "#/payload/provenance/";

        [Test]
        public void Evaluate_MatchingSources_ContinuesAndKeepsKnownOffData()
        {
            var source = Source(configurationChange: TurnPurchaseOff);
            var read = Candidate(source);
            var result = Evaluate(read, source, source);

            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.Candidate, Is.SameAs(read.Value));
            Assert.That(result.PolicySourceVersionChanged, Is.False);
            Assert.That(result.Availability.Features[PurchaseId].Requested, Is.False);
            Assert.That(result.Availability.Features[OfflineId].Requested, Is.False);
            Assert.That(result.Availability.Features[ProductionId].IsAvailable, Is.True);
            Assert.That(result.Candidate.Payload.State.Automations[0].Owned, Is.EqualTo(read.Value.Payload.State.Automations[0].Owned));
            Assert.That(result.PendingHeadBlock, Is.Null);
        }

        [Test]
        public void Evaluate_OriginalSourceUnavailable_DoesNotInferItFromMatchingTarget()
        {
            var target = Source();
            var result = Evaluate(Candidate(target), null, target);
            AssertHeld(result, ProgressSaveCompatibility.Decision.ReviewRequired, "CompatibilityReviewRequired", "#/payload/provenance");
            Assert.That(result.Diagnostic.Details, Is.EqualTo("OriginalSourceUnavailable"));
        }

        [Test]
        public void Evaluate_OriginalBytesDoNotMatchRecordedHash_RejectsEvenWithEquivalentPolicy()
        {
            var stored = Source();
            var wrongOriginal = Source(policyChange: text => text + "\n");
            var result = Evaluate(Candidate(stored), wrongOriginal, wrongOriginal);
            AssertHeld(result, ProgressSaveCompatibility.Decision.Rejected, "InconsistentSaveProvenance", Provenance + "policySourceVersion");
        }

        [Test]
        public void Evaluate_OriginalGraphDoesNotMatchRecordedIdentity_RejectsWithoutRepairingProvenance()
        {
            var source = Source();
            var mismatched = Source(graphChange: graph => Graph(graph, graph.Revision, changeKind: true));
            var read = Candidate(source);
            var result = Evaluate(read, mismatched, source);
            AssertHeld(result, ProgressSaveCompatibility.Decision.Rejected, "InconsistentSaveProvenance", Provenance + "graphIdentity");
            Assert.That(read.Value.Payload.Provenance, Is.SameAs(source.Provenance));
        }

        [Test]
        public void Evaluate_ThemeAndVerifiedPolicyBytesChanged_RecordsByteDifferenceAndContinues()
        {
            var source = Source(policyKey: "archive-policy");
            var target = Source(policyChange: text => text + "\n", configurationChange: text => text.Replace("theme-0001", "theme-0002"));
            var result = Evaluate(Candidate(source), source, target);

            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.PolicySourceVersionChanged, Is.True);
            Assert.That(result.Candidate.Payload.Provenance.PolicySourceKey, Is.EqualTo("archive-policy"));
            Assert.That(result.Candidate.Payload.Provenance.PolicySourceVersion, Is.EqualTo(source.Provenance.PolicySourceVersion));
        }

        [Test]
        public void Evaluate_PolicyKeyAloneChanged_ContinuesWithoutRewritingKey()
        {
            var source = Source(policyKey: "original");
            var target = Source(policyKey: "different-key");
            var result = Evaluate(Candidate(source), source, target);
            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.PolicySourceVersionChanged, Is.False);
            Assert.That(result.Candidate.Payload.Provenance.PolicySourceKey, Is.EqualTo("original"));
        }

        [TestCase(1, 2, null)]
        [TestCase(2, 1, "StaleConfigurationRevision")]
        public void Evaluate_ContentRevisionChanged_RequiresReviewAndKeepsStaleReason(int original, int current, string details)
        {
            var source = Source(configurationRevision: original);
            var target = Source(configurationRevision: current);
            var result = Evaluate(Candidate(source), source, target);
            AssertHeld(result, ProgressSaveCompatibility.Decision.ReviewRequired, "CompatibilityReviewRequired", "#/contentRevision");
            Assert.That(result.Diagnostic.Details, Is.EqualTo(details));
        }

        [Test]
        public void Evaluate_SameContentRevisionWithChangedRequest_RejectsConflict()
        {
            var source = Source();
            var target = Source(configurationChange: TurnPurchaseOff);
            AssertHeld(Evaluate(Candidate(source), source, target), ProgressSaveCompatibility.Decision.Rejected,
                "ConfigurationRevisionConflict", Provenance + "configurationIdentity");
        }

        [TestCase(false, ProgressSaveCompatibility.Decision.Rejected, "ConfigurationRevisionConflict", "graphIdentity")]
        [TestCase(true, ProgressSaveCompatibility.Decision.ReviewRequired, "CompatibilityReviewRequired", "graphRevision")]
        public void Evaluate_GraphChanged_DistinguishesConflictFromRevisionChange(bool raised,
            ProgressSaveCompatibility.Decision status, string code, string field)
        {
            var source = Source();
            var target = Source(graphChange: graph => Graph(graph, graph.Revision + (raised ? 1 : 0), changeKind: true));
            AssertHeld(Evaluate(Candidate(source), source, target), status, code, Provenance + field);
        }

        [TestCase(2, ProgressSaveCompatibility.Decision.Rejected, "ConfigurationRevisionConflict", "supportIdentity")]
        [TestCase(3, ProgressSaveCompatibility.Decision.ReviewRequired, "CompatibilityReviewRequired", "supportRevision")]
        public void Evaluate_SupportChanged_DistinguishesConflictFromRevisionChange(int revision,
            ProgressSaveCompatibility.Decision status, string code, string field)
        {
            var source = Source();
            var target = Source(support: Support(revision, saveHandler: "Changed.Save"));
            AssertHeld(Evaluate(Candidate(source), source, target), status, code, Provenance + field);
        }

        [Test]
        public void Evaluate_RegistryRevisionChanged_RequiresReviewEvenWhenGameStaysActive()
        {
            var source = Source();
            var target = Source(registryChange: text => text.Replace("\"revision\": 1", "\"revision\": 2"));
            AssertHeld(Evaluate(Candidate(source), source, target), ProgressSaveCompatibility.Decision.ReviewRequired,
                "CompatibilityReviewRequired", Provenance + "registryRevision");
        }

        [Test]
        public void Evaluate_SamePrototypePolicyRevisionWithChangedMeaning_RejectsPolicyConflict()
        {
            var source = Source();
            var target = Source(policyChange: text => text.Replace("\"basePrice\":\"10\"", "\"basePrice\":\"11\""));
            Assert.That(target.Provenance.PolicyIdentity, Is.Not.EqualTo(source.Provenance.PolicyIdentity));
            AssertHeld(Evaluate(Candidate(source), source, target), ProgressSaveCompatibility.Decision.Rejected,
                "PrototypePolicyRevisionConflict", Provenance + "policyIdentity");
        }

        [TestCase(false, null)]
        [TestCase(true, "StalePrototypePolicyRevision")]
        public void Evaluate_PrototypePolicyRevisionOnlyChanged_PreservesReviewReason(bool reverse, string details)
        {
            var first = Source();
            var second = Source(policyChange: text => text.Replace("\"policyRevision\": 1", "\"policyRevision\": 2"));
            var original = reverse ? second : first;
            var target = reverse ? first : second;
            var result = Evaluate(Candidate(original), original, target);
            AssertHeld(result, ProgressSaveCompatibility.Decision.ReviewRequired, "CompatibilityReviewRequired", Provenance + "prototypePolicyRevision");
            Assert.That(result.Diagnostic.Details, Is.EqualTo(details));
        }

        [Test]
        public void Evaluate_NewPolicyMeaningWithRaisedContentAndPolicyRevisions_RequiresReview()
        {
            var source = Source();
            var target = Source(configurationRevision: 2, policyChange: text => text
                .Replace("\"policyRevision\": 1", "\"policyRevision\": 2")
                .Replace("\"basePrice\":\"10\"", "\"basePrice\":\"11\""));
            Assert.That(target.Provenance.PolicyIdentity, Is.Not.EqualTo(source.Provenance.PolicyIdentity));
            AssertHeld(Evaluate(Candidate(source), source, target), ProgressSaveCompatibility.Decision.ReviewRequired,
                "CompatibilityReviewRequired", "#/contentRevision");
        }

        [TestCase(false, false, "FeatureUnavailable")]
        [TestCase(true, false, "MissingFeatureHandler")]
        public void Evaluate_LocalSaveOffOrServiceMissing_BlocksWithoutAnApplicableCandidate(bool requested, bool service, string code)
        {
            var source = Source(save: requested);
            var read = Candidate(source);
            var result = Evaluate(read, source, source, service: service);

            AssertHeld(result, ProgressSaveCompatibility.Decision.FeatureBlocked, code, "restore.localSave");
            Assert.That(result.Availability.Features[LocalSaveId].Requested, Is.EqualTo(requested));
            Assert.That(read.Value.Payload.Time.Pending.Count, Is.EqualTo(1));
        }

        [Test]
        public void Evaluate_LocalSaveRequestedWithNoProductRegistration_KeepsRequestButBlocksRestore()
        {
            var source = Source(support: PrototypeSupplyTestData.RevisionTwoSupport());
            var result = Evaluate(Candidate(source), source, source);

            AssertHeld(result, ProgressSaveCompatibility.Decision.FeatureBlocked, "FeatureUnavailable", "restore.localSave");
            Assert.That(result.Availability.Features[LocalSaveId].Requested, Is.True);
            Assert.That(result.Availability.Features[LocalSaveId].IsAvailable, Is.False);
        }

        [Test]
        public void Evaluate_ProductionOff_KeepsPendingHeadWithoutAllowingSettlement()
        {
            var source = Source(configurationChange: text => text.Replace("\"id\":\"feature-0007\",\"requested\":true", "\"id\":\"feature-0007\",\"requested\":false"));
            var read = Candidate(source);
            var result = Evaluate(read, source, source);

            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.PendingHeadBlock.Code, Is.EqualTo("FeatureUnavailable"));
            Assert.That(result.PendingHeadBlock.TargetId, Is.EqualTo(ProductionId));
            Assert.That(result.Candidate.Payload.Time.Pending, Is.SameAs(read.Value.Payload.Time.Pending));
        }

        [Test]
        public void Evaluate_EmptyRunningTargetsStayEmpty_WhenProductionIsOff()
        {
            var source = Source(configurationChange: text => text.Replace("\"id\":\"feature-0007\",\"requested\":true", "\"id\":\"feature-0007\",\"requested\":false"));
            var result = Evaluate(Candidate(source, pendingIds: Array.Empty<string>()), source, source);
            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.PendingHeadBlock, Is.Null);
            Assert.That(result.Candidate.Payload.Time.Pending[0].ProductionIds, Is.Empty);
        }

        [Test]
        public void Evaluate_OfflineOff_KeepsAcceptedPrefixButBlocksOfflineProcessing()
        {
            var source = Source();
            var read = Candidate(source, offline: true);
            var result = Evaluate(read, source, source);
            Assert.That(result.Status, Is.EqualTo(ProgressSaveCompatibility.Decision.ContinueValidation));
            Assert.That(result.PendingHeadBlock.Code, Is.EqualTo("FeatureUnavailable"));
            Assert.That(result.PendingHeadBlock.TargetId, Is.EqualTo(OfflineId));
            Assert.That(result.Candidate.Payload.Time.Pending[0].OfflineSpan, Is.SameAs(read.Value.Payload.Time.Pending[0].OfflineSpan));
        }

        [Test]
        public void Evaluate_UnknownTargetInOtherwiseKnownQueue_RequiresReviewAndKeepsQueue()
        {
            var source = Source();
            var read = Candidate(source, pendingIds: new[] { "automation-0001", "automation-9999" });
            var result = Evaluate(read, source, source);
            AssertHeld(result, ProgressSaveCompatibility.Decision.ReviewRequired, "UnknownContentReference", "#/payload/time/pending/0/productionIds/1");
            Assert.That(read.Value.Payload.Time.Pending[0].ProductionIds[1], Is.EqualTo("automation-9999"));
        }

        [TestCase(false, "UnknownField")]
        [TestCase(true, "UnsupportedSaveSchema")]
        public void Evaluate_UnsupportedDocument_PreservesRawBytesAndReturnsReview(bool unsupportedSchema, string code)
        {
            string text = FixtureText();
            text = unsupportedSchema ? text.Replace("\"saveSchema\": 1", "\"saveSchema\": 2")
                : text.Replace("\"payload\": {", "\"payload\": {\"unregistered\": 1,");
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            byte[] before = (byte[])bytes.Clone();
            var read = new ProgressSaveDocumentReader().ReadEnvelope(bytes, Owner(), Owner());
            var result = Evaluate(read, null, null);

            AssertHeld(result, ProgressSaveCompatibility.Decision.ReviewRequired, code, unsupportedSchema ? "#/saveSchema" : "#/payload/unregistered");
            CollectionAssert.AreEqual(before, bytes);
        }

        [Test]
        public void Evaluate_OtherSlot_RejectsBeforeCheckingSources()
        {
            var source = Source();
            var read = Candidate(source);
            var differentSlot = ProgressSaveKey.Create("game-0003", "slot-0002").Value;
            AssertHeld(new ProgressSaveCompatibility().Evaluate(read, differentSlot, null, null, false),
                ProgressSaveCompatibility.Decision.Rejected, "SaveOwnerMismatch", "#/slotId");
        }

        [Test]
        public void Prepare_InactiveGameOrTestSupport_CannotCreateProductSource()
        {
            ConfigurationTestData.Error(Prepare(registryChange: text => text.Replace("\"status\":\"active\"", "\"status\":\"reserved\"")),
                "UnregisteredProductGame");
            ConfigurationTestData.Error(Prepare(support: new FeatureSupportInput(2, true, Support().Registrations)), "TestFeatureSupportNotAllowed");
        }

        private static ProgressSaveCompatibility.Result Evaluate(FeatureValidationResult<ProgressSaveEnvelope> read,
            ProgressSaveSource original, ProgressSaveSource target, bool service = true)
        {
            return new ProgressSaveCompatibility().Evaluate(read, Owner(), original, target, service);
        }

        private static ProgressSaveSource Source(int configurationRevision = 1, bool save = true, Func<string, string> policyChange = null,
            Func<string, string> configurationChange = null, Func<FeatureDependencyGraph, FeatureDependencyGraph> graphChange = null,
            Func<string, string> registryChange = null, FeatureSupportInput support = null, string policyKey = "policy.json")
        {
            return GameplayModelTestData.Valid(Prepare(configurationRevision, save, policyChange, configurationChange, graphChange, registryChange, support, policyKey));
        }

        private static FeatureValidationResult<ProgressSaveSource> Prepare(int configurationRevision = 1, bool save = true,
            Func<string, string> policyChange = null, Func<string, string> configurationChange = null,
            Func<FeatureDependencyGraph, FeatureDependencyGraph> graphChange = null, Func<string, string> registryChange = null,
            FeatureSupportInput support = null, string policyKey = "policy.json")
        {
            var data = new ConfigurationTestData();
            var configurationCodec = new ConfigurationJsonCodec();
            string configuration = PrototypeSupplyTestData.ConfigurationText(configurationRevision).Replace("\"featureFlags\": [",
                "\"featureFlags\": [{\"id\":\"feature-0030\",\"requested\":" + (save ? "true" : "false") + "},");
            string registryText = PrototypeSupplyTestData.RegistryText();
            string policy = PrototypePolicyTestData.FixtureText();
            var registry = GameplayModelTestData.Valid(ProductGameRegistry.Validate(
                configurationCodec.Parse(registryChange == null ? registryText : registryChange(registryText)).Value, data.Catalog));
            return ProgressSaveSource.Prepare(configurationCodec.Parse(configurationChange == null ? configuration : configurationChange(configuration)).Value,
                Encoding.UTF8.GetBytes(policyChange == null ? policy : policyChange(policy)), policyKey, new PrototypePolicyJsonCodec(),
                data.Catalog, graphChange == null ? data.Graph : graphChange(data.Graph), registry, support ?? Support());
        }

        private static FeatureSupportInput Support(int revision = 2, string saveHandler = "Test.SavePort")
        {
            var rows = new List<FeatureSupportInput.Registration>(PrototypeSupplyTestData.RevisionTwoSupport().Registrations)
            {
                new FeatureSupportInput.Registration(LocalSaveId, saveHandler)
            };
            return new FeatureSupportInput(revision, false, rows);
        }

        private static FeatureDependencyGraph Graph(FeatureDependencyGraph graph, int revision, bool changeKind)
        {
            var edges = graph.Dependencies.Select(edge => changeKind && edge.FeatureId == "feature-0002" && edge.RequiredFeatureId == "feature-0005"
                ? new FeatureDependency(edge.FeatureId, edge.RequiredFeatureId, FeatureRequirementKind.Additional) : edge);
            return GameplayModelTestData.Valid(FeatureDependencyGraph.Validate(graph.FeatureIds, edges, revision));
        }

        private static string TurnPurchaseOff(string configuration)
        {
            return configuration.Replace("\"id\":\"feature-0008\",\"requested\":true", "\"id\":\"feature-0008\",\"requested\":false");
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> Candidate(ProgressSaveSource source, string[] pendingIds = null, bool offline = false)
        {
            string fixture = FixtureText().Replace("\"contentRevision\": 1", "\"contentRevision\": " + source.Definition.Configuration.Revision.ContentRevision);
            var read = GameplayModelTestData.Valid(new ProgressSaveDocumentReader().ReadEnvelope(Encoding.UTF8.GetBytes(fixture), Owner(), Owner()));
            var payload = read.Payload;
            var previous = payload.Time.Pending[0];
            var route = offline ? ProgressSaveTime.PendingRoute.OfflineAccepted : previous.Route;
            var span = offline ? new ProgressSaveTime.OfflineSpan(1, ExactValue.Zero, previous.Duration) : previous.OfflineSpan;
            var head = new ProgressSaveTime.PendingSegment(previous.Receipt, route, previous.Duration,
                pendingIds ?? previous.ProductionIds.ToArray(), new ProgressSaveTime.PendingContext(source.Provenance.DefinitionIdentity, 0), span);
            var time = new ProgressSaveTime(payload.Time.ActivePlay, payload.Time.Simulation, payload.Time.LastCompletedReceipt,
                payload.Time.HeadConsumed, new[] { head });
            return FeatureValidationResult<ProgressSaveEnvelope>.Success(new ProgressSaveEnvelope(read.Header, new ProgressSavePayload(
                source.Provenance, payload.State, payload.Facts, time, payload.Observation, payload.Lifecycle, payload.Capture, payload.Ledger)));
        }

        private static ProgressSaveKey Owner()
        {
            return ProgressSaveKey.Create("game-0003", "slot-0001").Value;
        }

        private static string FixtureText()
        {
            return File.ReadAllText(Path.Combine(PrototypeSupplyTestData.Project, "Tools", "Validation", "Fixtures", "FullProgressSaveV1.json"));
        }

        private static void AssertHeld(ProgressSaveCompatibility.Result result, ProgressSaveCompatibility.Decision status, string code, string path)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Diagnostic.Field, Is.EqualTo(path));
        }
    }
}
