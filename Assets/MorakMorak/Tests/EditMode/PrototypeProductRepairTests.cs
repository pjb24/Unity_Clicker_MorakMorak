using System;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using Fixture = MorakMorak.Tests.EditMode.PrototypeProductStartupTests.Fixture;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductRepairTests
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ConfirmRepair_UsesANewWriteTicketAfterRestoreAndKeepsTheSessionWriteBlock(bool damaged, bool releaseFails)
        {
            var test = new Fixture();
            using (var controller = test.Data.Controller)
            {
                var bytes = test.PutSaves(1, StorageFileId.PreviousNormal);
                var original = new byte[] { (byte)'{' };
                if (damaged) { test.Port.Put(StorageFileId.Current, original); }
                var backup = test.Port.Stored(StorageFileId.PreviousNormal);
                int calls = 0;
                var product = RestoreBackup(test);
                var restoration = product.StartupProgress;
                var choice = controller.PendingRepair;
                Assert.That(choice.ReadVersion, Is.EqualTo(backup.State.Version));
                Assert.That(choice.Owner, Is.SameAs(product.ProgressOwner));
                Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.EqualTo(damaged));
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
                Assert.That(test.Port.CleanupCalls, Is.Zero);
                var snapshot = product.Binding.Current;
                ConfigureRepair(test, (lease, request) =>
                {
                    calls++;
                    Assert.That(lease.Operation.OperationId, Is.Not.EqualTo(restoration.Basis.Observation.Operation.OperationId));
                    Assert.That(request.Mode, Is.EqualTo(StoragePublishMode.Repair));
                    Assert.That(request.PreviousNormal.Version, Is.EqualTo(choice.ReadVersion));
                    Assert.That(lease.Operation.Owner, Is.SameAs(choice.Owner));
                    var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                    test.Port.Put(StorageFileId.Current, test.Port.Stored(temporary).CopyBytes());
                    test.Port.Remove(temporary);
                    if (releaseFails) { test.Port.Fault = "release"; }
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                });

                var result = Valid(controller.ConfirmRepair(choice));

                Assert.That(result.Status, Is.EqualTo(Status.WriteConfirmed));
                Assert.That(result.ReleaseDiagnostic == null ? null : result.ReleaseDiagnostic.Code,
                    Is.EqualTo(releaseFails ? "StorageLeaseReleaseFailed" : null));
                Assert.That(controller.PendingRepair, Is.Null);
                Assert.That(controller.ConfirmRepair(choice).Error.Code, Is.EqualTo("ProductRepairChoiceStale"));
                Assert.That(product.Progress.Save.RepairRestoredBackup(product.Progress.Binding, restoration).Error.Code, Is.EqualTo("StorageRepairApprovalStale"));
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(product.Binding.Current, Is.SameAs(snapshot));
                Assert.That(product.StartupProgress, Is.SameAs(restoration));
                Assert.That(product.Binding.LastSaveDiagnostic.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
                var quarantine = test.Port.Stored(StorageFileId.Quarantine(result.Ticket));
                Assert.That(quarantine.State.Exists, Is.EqualTo(damaged));
                if (damaged) { CollectionAssert.AreEqual(original, quarantine.CopyBytes()); }
            }
        }

        [TestCase("cancel", "ProductRepairChoiceStale")]
        [TestCase("backup-changed", "StorageObservationChanged")]
        [TestCase("current-appeared", "StorageObservationChanged")]
        [TestCase("unsupported", "StorageCapabilityUnavailable")]
        [TestCase("create-only", "StorageCapabilityUnavailable")]
        public void ConfirmRepair_RejectsCanceledOrStaleSelectionWithoutStaging(string fault, string code)
        {
            var test = new Fixture();
            using (var controller = test.Data.Controller)
            {
                test.PutSaves(1, StorageFileId.PreviousNormal);
                var product = RestoreBackup(test);
                var choice = controller.PendingRepair;
                var snapshot = product.Binding.Current;
                int calls = 0;
                ConfigureRepair(test, (_, _) => { calls++; throw new InvalidOperationException("Unexpected publication"); });
                switch (fault)
                {
                    case "cancel": Assert.That(controller.CancelRepair(choice), Is.True); break;
                    case "backup-changed": test.Port.Put(StorageFileId.PreviousNormal, new byte[] { 42 }); break;
                    case "current-appeared": test.Port.Put(StorageFileId.Current, new byte[] { 42 }); break;
                    case "unsupported": test.Port.Capabilities &= ~StorageGuarantees.AtomicCreate; break;
                    case "create-only":
                        Assert.That(test.Port.GetCapabilities(choice.Owner) & StorageGuarantees.AtomicCreate, Is.EqualTo(StorageGuarantees.AtomicCreate));
                        test.Port.RepairCapabilitiesOverride = (_, _) => StorageGuarantees.None;
                        break;
                }
                var current = test.Port.Stored(StorageFileId.Current);
                var backup = test.Port.Stored(StorageFileId.PreviousNormal);

                var refused = controller.ConfirmRepair(choice);

                Assert.That(refused.Error.Code, Is.EqualTo(code));
                Assert.That(controller.PendingRepair, Is.Null);
                Assert.That(controller.ConfirmRepair(choice).Error.Code, Is.EqualTo("ProductRepairChoiceStale"));
                Assert.That(calls, Is.Zero);
                Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(current));
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
                Assert.That(product.Binding.Current, Is.SameAs(snapshot));
                Assert.That(product.Binding.LastSaveDiagnostic.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
            }
        }

        [Test]
        public void ConfirmRepair_UncertainPublicationDoesNotAdoptAndBlocksFurtherWrites()
        {
            var test = new Fixture();
            using (var controller = test.Data.Controller)
            {
                var bytes = test.PutSaves(1, StorageFileId.PreviousNormal);
                var original = new byte[] { (byte)'{' };
                test.Port.Put(StorageFileId.Current, original);
                var product = RestoreBackup(test);
                var snapshot = product.Binding.Current;
                ConfigureRepair(test, (_, _) => StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("InjectedRepairUnknown", "storage.publish")));

                var result = Valid(controller.ConfirmRepair(controller.PendingRepair));

                Assert.That(result.Status, Is.EqualTo(Status.OutcomeUnknown));
                Assert.That(product.Progress.Requests.RequestManual("manual write").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
                Assert.That(product.Binding.Current, Is.SameAs(snapshot));
                CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Current).CopyBytes());
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Temporary(result.Ticket)).CopyBytes());
                CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Quarantine(result.Ticket)).CopyBytes());
                Assert.That(test.Port.CleanupCalls, Is.Zero);
            }
        }

        private static PrototypeProductComposition RestoreBackup(Fixture test)
        {
            var controller = test.Data.Controller;
            Assert.That(test.Inspect().Error.Code, Is.EqualTo("ProductStartupChoiceRequired"));
            Assert.That(controller.PendingRepair, Is.Null);
            test.Port.PublishOverride = (_, _) => throw new InvalidOperationException("Restore must not publish");
            var product = Valid(controller.ConfirmStartup(controller.PendingStartup));
            Assert.That(product.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.BackupReady));
            Assert.That(controller.PendingRepair, Is.Not.Null);
            return product;
        }

        private static void ConfigureRepair(Fixture test, Func<StorageLease, StoragePublishRequest, StorageMutationResult> publish)
        {
            test.Port.Capabilities |= StorageGuarantees.AtomicRepairPreservingBackup;
            test.Port.StageQuarantine = (lease, bytes) =>
            {
                test.Port.Put(StorageFileId.Quarantine(lease.Operation.OperationId), bytes);
                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            };
            test.Port.StageTemporary = (lease, bytes) =>
            {
                test.Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            };
            test.Port.PublishOverride = publish;
        }
    }
}
