using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductProgressTests
    {
        private const string Offline = "feature-0003";
        private const string Production = "feature-0007";
        private const string LocalSave = "feature-0030";
        private const StorageGuarantees Rotation = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
            | StorageGuarantees.AtomicReplaceWithBackup;

        [Test]
        public void ProductServicesShareTheValidatedOwnerSessionAndPolicySource()
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null);
            var data = new ProductCompositionTestData { ProgressStorage = port };
            using (var product = Valid(data.Initialize()))
            {
                var progress = product.Progress;
                Assert.That(progress.Binding.Owner, Is.SameAs(product.ProgressOwner));
                Assert.That(progress.Binding.Source.Definition, Is.SameAs(product.Definition));
                Assert.That(progress.Binding.Session.Current.Gameplay.State.Stamp, Is.SameAs(product.Binding.Current.Gameplay.State.Stamp));
                Assert.That(progress.Binding.Source.Provenance.PolicySourceVersion, Is.EqualTo(data.Policy.Document.Version));
                Assert.That(data.Policy.Reads, Is.EqualTo(1));
                Assert.That(product.ProgressStorage, Is.SameAs(port));
                Assert.That(progress.Save, Is.Not.Null);
                Assert.That(progress.Restore, Is.Not.Null);
                Assert.That(progress.Requests, Is.Not.Null);

                // Authored product support still governs admission even when a test port is supplied.
                Assert.That(product.Definition.Configuration.IsTestSupport, Is.False);
                var restore = Valid(progress.Restore.Begin(progress.Binding, product.ProgressOwner, "restore"));
                Assert.That(restore.Operation.Owner, Is.SameAs(product.ProgressOwner));
                Assert.That(progress.Restore.Cancel(restore), Is.Null);
                var save = progress.Requests.RequestManual("manual");
                Assert.That(save.Ticket.Binding, Is.SameAs(progress.Binding));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
            }
            Assert.That(port.Acquisitions, Is.Zero);
            Assert.That(port.Reads, Is.Zero);
        }

        [Test]
        public void SharedStorageRejectsDuplicateLiveSlotAndAllowsAnotherSlot()
        {
            var admission = new ProgressSaveAdmission();
            var port = new ProgressSaveStorageObservationTests.PortDouble(null);
            var first = new ProductCompositionTestData(admission) { ProgressStorage = port };
            var second = new ProductCompositionTestData(admission) { ProgressStorage = port };
            using (var original = Valid(first.Initialize()))
            {
                ConfigurationTestData.Error(second.Initialize(), "StorageAdmissionAlreadyBound");
                Assert.That(second.Target.Calls, Is.Zero);
                Assert.That(first.Controller.Current, Is.SameAs(original));
                second.SlotId = "slot-0002";
                using (var other = Valid(second.Initialize()))
                {
                    Assert.That(other.Progress.Binding.Owner.SlotId, Is.EqualTo("slot-0002"));
                    Assert.That(original.Progress.Binding.Owner.SlotId, Is.EqualTo("slot-0001"));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedHostAttachmentReleasesTheCandidateSlot(bool throws)
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null);
            var data = new ProductCompositionTestData { ProgressStorage = port };
            data.Target.Throw = throws;
            data.Target.Failure = throws ? null : "HostNotReady";
            ConfigurationTestData.Error(data.Initialize(), throws ? "ProductHostAttachFailed" : "HostNotReady");
            Assert.That(data.Target.Candidate.IsActive, Is.False);
            Assert.That(data.Controller.Current, Is.Null);
            data.Target.Throw = false;
            data.Target.Failure = null;
            using (var replacement = Valid(data.Initialize()))
            {
                Assert.That(replacement.Progress.Binding.Owner.SlotId, Is.EqualTo("slot-0001"));
                Assert.That(replacement.Binding.IsActive, Is.True);
            }
        }

        [Test]
        public void ClosedProductRequestsStayWithTheOriginalSessionAfterSameSlotReplacement()
        {
            var data = new ProductCompositionTestData { ProgressStorage = new ProgressSaveStorageObservationTests.PortDouble(null) };
            var original = Valid(data.Initialize());
            original.Dispose();
            using (var replacement = Valid(data.Initialize()))
            {
                Assert.That(replacement.ProgressOwner.CheckOwner(original.ProgressOwner), Is.Null);
                Assert.That(replacement.Progress.Binding.Session, Is.Not.SameAs(original.Progress.Binding.Session));
                Assert.That(replacement.Progress.Requests, Is.Not.SameAs(original.Progress.Requests));
                Assert.That(original.Progress.Requests.RequestManual("late").Diagnostic.Code, Is.EqualTo("SessionClosed"));
                ConfigurationTestData.Error(replacement.Progress.Restore.Begin(original.Progress.Binding, replacement.ProgressOwner, "old"),
                    "SessionClosed");
                Assert.That(replacement.Binding.Current.Gameplay.State.Stamp.Revision, Is.Zero);
            }
        }

        [TestCase(LocalSave)]
        [TestCase(Production)]
        public void ProductDependencyBlockIsCurrentAndLeavesTapAvailable(string dependency)
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null) { Capabilities = Rotation };
            var data = new ProductCompositionTestData { ProgressStorage = port };
            data.FlagOff(dependency);
            using (var product = Valid(data.Initialize()))
            {
                var before = product.Binding.Current;
                var result = Valid(product.EvaluateOfflineProduction(before.Gameplay.State.Stamp));
                Assert.That(result.Features.Offline.Requested, Is.True);
                Assert.That(result.Features.Offline.IsImplementationSupported, Is.True);
                var blocker = result.Features.Offline.BlockReasons.Single(reason => reason.CauseFeatureId == dependency);
                Assert.That(blocker.Paths.Any(path => path.SequenceEqual(new[] { Offline, dependency })), Is.True);
                Assert.That(result.IsAvailable, Is.False);
                Assert.That(result.PermittedProductionIds, Is.Empty);
                Assert.That(port.CapabilityChecks, Is.Zero);
                Assert.That(port.Acquisitions, Is.Zero);
                Assert.That(product.Binding.Current, Is.SameAs(before));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
            }
        }

        [Test]
        public void ProductUsesTheCurrentSessionEvaluationAndOwnerCapabilitiesOnEveryQuery()
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null) { Capabilities = Rotation };
            using (var product = Valid(new ProductCompositionTestData { ProgressStorage = port }.Initialize()))
            {
                ProgressSaveKey queried = null;
                port.CapabilitiesOverride = owner => { queried = owner; return port.Capabilities; };
                var before = product.Binding.Current;
                var available = Valid(product.EvaluateOfflineProduction(before.Gameplay.State.Stamp));
                Assert.That(queried, Is.SameAs(product.ProgressOwner));
                Assert.That(available.Features.Evaluation, Is.SameAs(before.Gameplay.State.Stamp.Evaluation));
                Assert.That(available.IsAvailable, Is.True);
                Assert.That(available.PermittedProductionIds.Count, Is.EqualTo(3));

                port.Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate;
                var blocked = Valid(product.EvaluateOfflineProduction(before.Gameplay.State.Stamp));
                Assert.That(blocked.Features.AreAvailable, Is.True);
                Assert.That(blocked.StorageDiagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
                Assert.That(blocked.IsAvailable, Is.False);
                Assert.That(blocked.PermittedProductionIds, Is.Empty);
                Assert.That(port.CapabilityChecks, Is.EqualTo(2));
                Assert.That(port.Acquisitions, Is.Zero);
                Assert.That(product.Binding.Current, Is.SameAs(before));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
                ConfigurationTestData.Error(product.EvaluateOfflineProduction(before.Gameplay.State.Stamp), "StaleSessionRevision");
            }
        }

        [Test]
        public void MissingProductPortLeavesGameplayAvailableAndBlocksOfflineExecution()
        {
            using (var product = Valid(new ProductCompositionTestData().Initialize()))
            {
                ConfigurationTestData.Error(product.EvaluateOfflineProduction(product.Binding.Current.Gameplay.State.Stamp), "MissingFeatureHandler");
                Assert.That(product.Progress, Is.Null);
                GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
            }
        }

        [Test]
        public void ProductSaveCannotWriteAfterLosingTheRequiredCreationGuarantee()
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null)
            {
                Capabilities = Rotation | StorageGuarantees.AtomicCreate
            };
            using (var product = Valid(new ProductCompositionTestData { ProgressStorage = port }.Initialize()))
            {
                var progress = product.Progress;
                var restore = Valid(progress.Restore.Begin(progress.Binding, product.ProgressOwner, "read initial slot"));
                port.UseOperation(restore.Operation);
                Valid(progress.Restore.Read(restore));
                var startup = Valid(progress.Restore.StartNewGame(restore, product.ProgressOwner));
                var save = progress.Requests.TakePending().Ticket;
                port.UseOperation(save.Operation);
                var work = Valid(progress.Requests.Seal(save, StoragePublishMode.Create, startup.Basis));
                port.Capabilities &= ~StorageGuarantees.AtomicCreate;
                var before = product.Binding.Current;
                int leases = port.Acquisitions;

                var outcome = progress.Save.Execute(work);

                Assert.That(outcome.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.NotApplied));
                Assert.That(outcome.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
                Assert.That(port.Acquisitions, Is.EqualTo(leases));
                Assert.That(port.Stored(StorageFileId.Current).State.Exists, Is.False);
                Assert.That(port.Stored(StorageFileId.Temporary(save.Operation.OperationId)).State.Exists, Is.False);
                Assert.That(product.Binding.Current, Is.SameAs(before));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
            }
        }

    }
}
