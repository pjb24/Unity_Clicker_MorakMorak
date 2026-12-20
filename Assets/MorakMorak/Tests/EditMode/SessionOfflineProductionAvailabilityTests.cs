using System;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using static MorakMorak.Tests.EditMode.SessionSaveRequestsTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionOfflineProductionAvailabilityTests
    {
        private const string Offline = "feature-0003";
        private const string Resource = "feature-0005";
        private const string Production = "feature-0007";
        private const string Purchase = "feature-0008";
        private const string LocalSave = "feature-0030";
        private const StorageGuarantees RequiredStorage =
            StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicReplaceWithBackup;

        [TestCase(true, true, true)]
        [TestCase(false, true, true)]
        [TestCase(null, true, true)]
        [TestCase(true, false, true)]
        [TestCase(false, false, true)]
        [TestCase(true, true, false)]
        public void RequestSourceAndSupportArePreserved(bool? requested, bool supported, bool purchase)
        {
            var test = new Fixture(requested, purchase: purchase, unsupported: supported ? null : Offline);
            var before = test.Session.Current;
            var value = Valid(test.Evaluate());
            var state = value.Features.Offline;
            bool enabled = requested == true && supported;
            Assert.That(value.IsAvailable, Is.EqualTo(enabled));
            Assert.That(state.Requested, Is.EqualTo(requested == true));
            Assert.That(state.IsExplicit, Is.EqualTo(requested.HasValue));
            Assert.That(state.IsImplementationSupported, Is.EqualTo(supported));
            Assert.That(state.BlockReasons.Any(reason => reason.CauseFeatureId == Offline && reason.Kind == FeatureBlockReasonKind.RequestedOff),
                Is.EqualTo(requested != true));
            Assert.That(state.BlockReasons.Any(reason => reason.CauseFeatureId == Offline && reason.Kind == FeatureBlockReasonKind.NotImplemented),
                Is.EqualTo(!supported));
            Assert.That(value.Features.Evaluation, Is.SameAs(before.Gameplay.State.Stamp.Evaluation));
            Assert.That(value.PermittedProductionIds.Count, Is.EqualTo(enabled ? 3 : 0));
            Assert.That(test.Port.CapabilityChecks, Is.EqualTo(enabled ? 1 : 0));
            Assert.That(test.Session.Current, Is.SameAs(before));
            test.AssertNoFileWork();
        }

        [TestCase(Production, false)]
        [TestCase(LocalSave, false)]
        [TestCase(Resource, false)]
        [TestCase(Production, true)]
        [TestCase(LocalSave, true)]
        public void DependencyBlocksRetainTheirPathsAndAvoidStorageProbes(string dependency, bool unsupported)
        {
            var test = new Fixture(automatic: unsupported || dependency != Production, localSave: unsupported || dependency != LocalSave,
                resource: unsupported || dependency != Resource, unsupported: unsupported ? dependency : null);
            var value = Valid(test.Evaluate());
            Assert.That(value.Features.Offline.Requested, Is.True);
            Assert.That(value.IsAvailable, Is.False);
            var reason = value.Features.Offline.BlockReasons.Single(block => block.CauseFeatureId == dependency);
            Assert.That(reason.Kind, Is.EqualTo(unsupported ? FeatureBlockReasonKind.NotImplemented : FeatureBlockReasonKind.RequestedOff));
            var path = dependency == Resource ? new[] { Offline, Production, Resource } : new[] { Offline, dependency };
            Assert.That(reason.Paths.Any(item => item.SequenceEqual(path)), Is.True);
            Assert.That(value.PermittedProductionIds, Is.Empty);
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
            test.AssertNoFileWork();
        }

        [TestCase("service", "MissingFeatureHandler", 0)]
        [TestCase("lease", "StorageCapabilityUnavailable", 1)]
        [TestCase("flush", "StorageCapabilityUnavailable", 1)]
        [TestCase("replace", "StorageCapabilityUnavailable", 1)]
        [TestCase("probe", "StorageCapabilityUnavailable", 1)]
        [TestCase("evidence", "OutcomeUnknown", 0)]
        public void StorageReadinessUsesTheBoundServiceAndTheNormalRotationGuarantees(string fault, string code, int probes)
        {
            var test = new Fixture(service: fault != "service");
            switch (fault)
            {
                case "lease": test.Port.Capabilities &= ~StorageGuarantees.CooperativeLease; break;
                case "flush": test.Port.Capabilities &= ~StorageGuarantees.FileFlush; break;
                case "replace": test.Port.Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate; break;
                case "probe": test.Port.CapabilitiesOverride = _ => throw new InvalidOperationException(); break;
                case "evidence":
                    Assert.That(test.Admission.UpdateConditions(test.Binding, true, EvidenceState.PublicationOutcomeUnknown), Is.Null);
                    break;
            }

            var value = Valid(test.Evaluate());
            Assert.That(value.Features.AreAvailable, Is.True);
            Assert.That(value.StorageDiagnostic.Code, Is.EqualTo(code));
            Assert.That(value.IsAvailable, Is.False);
            Assert.That(value.PermittedProductionIds, Is.Empty);
            Assert.That(test.Port.CapabilityChecks, Is.EqualTo(probes));
            test.AssertNoFileWork();
        }

        [Test]
        public void OnlyTheBlockedProductionItemLosesItsProvision()
        {
            var data = new ConfigurationTestData();
            var workspace = ConfigurationTestData.Workspace();
            var items = new[]
            {
                new FeatureItemRequirement(Production, "automation-0001", null, Array.Empty<string>()),
                new FeatureItemRequirement(Production, "automation-0002", null, new[] { Purchase }),
                new FeatureItemRequirement(Purchase, "automation-0001", null, Array.Empty<string>())
            };
            var prepared = data.Open(workspace, Configuration(false), items: items);
            var applied = data.Apply(workspace, prepared);
            ConfigurationTestData.Running(workspace);

            var value = Valid(workspace.CheckOfflineProduction(applied));
            Assert.That(value.Evaluation, Is.SameAs(applied.Availability.Stamp));
            Assert.That(value.Evaluation, Is.Not.SameAs(prepared.Preview.Stamp));
            Assert.That(value.AreAvailable, Is.True);
            Assert.That(value.ProductionItems.Select(item => item.Requirement.ContentId),
                Is.EqualTo(new[] { "automation-0001", "automation-0002" }));
            Assert.That(value.ProductionItems[0].IsAvailable, Is.True);
            Assert.That(value.ProductionItems[1].IsAvailable, Is.False);
            Assert.That(value.ProductionItems[1].BlockReasons.Single().CauseFeatureId, Is.EqualTo(Purchase));
        }

        [Test]
        public void DetachedEvaluationAndOlderGameplayStampAreRejectedBeforeThePortIsQueried()
        {
            var test = new Fixture();
            var before = test.Session.Current.Gameplay.State.Stamp;
            var preview = new GameplayStamp(before.Owner, test.Source.Availability.Stamp, before.DefinitionIdentity, before.Revision);
            Assert.That(test.Save.EvaluateOfflineProduction(test.Binding, preview).Error.Code, Is.EqualTo("StaleFeatureEvaluation"));
            Assert.That(test.Session.Tap(before, 0).IsSuccessful, Is.True);
            Assert.That(test.Save.EvaluateOfflineProduction(test.Binding, before).Error.Code, Is.EqualTo("StaleSessionRevision"));
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
            Assert.That(test.Port.Acquisitions, Is.Zero);
        }

        [Test]
        public void CapabilityQueryUsesTheBoundOwnerAndRejectsReentryAndRetiredBindings()
        {
            var test = new Fixture();
            var before = test.Session.Current;
            ProgressSaveKey queried = null;
            FeatureDiagnostic nested = null;
            test.Port.CapabilitiesOverride = owner =>
            {
                queried = owner;
                nested = test.Evaluate().Error;
                test.Admission.Detach(test.Binding);
                return RequiredStorage;
            };

            Assert.That(test.Evaluate().Error.Code, Is.EqualTo("StorageAdmissionStale"));
            Assert.That(queried, Is.SameAs(test.Binding.Owner));
            Assert.That(nested.Code, Is.EqualTo("SessionRequestInProgress"));
            Assert.That(test.Port.CapabilityChecks, Is.EqualTo(1));
            Assert.That(test.Session.Current, Is.SameAs(before));
            test.AssertNoFileWork();
        }

        [Test]
        public void SuspendedSessionDoesNotAuthorizeCurrentExecution()
        {
            var test = new Fixture();
            Assert.That(test.Session.Suspend().IsSuccessful, Is.True);
            Assert.That(test.Evaluate().Error.Code, Is.EqualTo("ConfigurationNotRunning"));
            Assert.That(test.Port.CapabilityChecks, Is.Zero);
            Assert.That(test.Port.Acquisitions, Is.Zero);
        }

        private static string Flag(string id, bool requested) =>
            "{\"id\":\"" + id + "\",\"requested\":" + (requested ? "true" : "false") + "}";

        private static string Configuration(bool purchase = true, bool? offline = true, bool automatic = true, bool localSave = true, bool resource = true)
        {
            string additional = Flag(LocalSave, localSave) + "," + (offline.HasValue ? Flag(Offline, offline.Value) + "," : "");
            return PrototypeSupplyTestData.ConfigurationText().Replace("\"featureFlags\": [", "\"featureFlags\": [" + additional)
                .Replace(Flag(Purchase, true), Flag(Purchase, purchase))
                .Replace(Flag(Production, true), Flag(Production, automatic))
                .Replace(Flag(Resource, true), Flag(Resource, resource));
        }

        private sealed class Fixture
        {
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly FixedClock Clock = new FixedClock();
            internal readonly ProgressSaveSource Source;
            internal readonly GameSession Session;
            internal readonly ProgressSaveAdmission.Binding Binding;
            internal readonly SessionProgressSave Save;
            internal readonly PortDouble Port;

            internal Fixture(bool? offline = true, bool automatic = true, bool localSave = true, bool resource = true,
                bool purchase = true, string unsupported = null, bool service = true)
            {
                var data = new PrototypeSupplyTestData();
                var codec = new ConfigurationJsonCodec();
                var config = Valid(codec.Parse(Configuration(purchase, offline, automatic, localSave, resource)));
                var support = PrototypeSupplyTestData.RevisionTwoSupport().Registrations
                    .Concat(new[] { new FeatureSupportInput.Registration(Offline, "Test.Offline"),
                        new FeatureSupportInput.Registration(LocalSave, "Test.Save") }).Where(entry => entry.FeatureId != unsupported);
                Source = Valid(ProgressSaveSource.Prepare(config, Encoding.UTF8.GetBytes(PrototypePolicyTestData.FixtureText()),
                    "policy.json", data.Codec, data.Configuration.Catalog, data.Configuration.Graph, data.Registry, new FeatureSupportInput(2, false, support)));
                Session = Valid(GameSession.Create(Source.Definition, data.Configuration.Catalog, data.Configuration.Graph, codec, Clock));
                var owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
                Binding = Valid(Admission.Bind(owner, Session, Source, service, out _));
                Port = new PortDouble(new StorageOperation(owner, Guid.NewGuid())) { Capabilities = RequiredStorage };
                Save = new SessionProgressSave(Admission, Port, new ProgressSaveDocumentWriter());
            }

            internal FeatureValidationResult<OfflineProductionAvailability> Evaluate() =>
                Save.EvaluateOfflineProduction(Binding, Session.Current.Gameplay.State.Stamp);

            internal void AssertNoFileWork()
            {
                Assert.That(Port.Acquisitions, Is.Zero);
                Assert.That(Port.Reads, Is.Zero);
                Assert.That(Port.Releases, Is.Zero);
                Assert.That(Clock.Reads, Is.Zero);
            }
        }
    }
}
