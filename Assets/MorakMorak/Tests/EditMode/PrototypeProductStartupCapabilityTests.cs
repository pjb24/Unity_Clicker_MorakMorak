using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using Fixture = MorakMorak.Tests.EditMode.PrototypeProductLifecycleSaveTests.Fixture;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductStartupCapabilityTests
    {
        [TestCase(StorageGuarantees.AtomicCreate)]
        [TestCase(StorageGuarantees.CooperativeLease)]
        [TestCase(StorageGuarantees.FileFlush)]
        public void EmptySlotWithMissingGuaranteeCanBeInspectedAgainWithoutAnOldApproval(StorageGuarantees missing)
        {
            using (var test = new Fixture())
            {
                var available = test.Port.Capabilities;
                test.Port.Capabilities &= ~missing;
                ConfigurationTestData.Error(test.Inspect(), "StorageCapabilityUnavailable");
                AssertNoStartupOrWrite(test);

                test.Port.Capabilities = available;
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                Assert.That(test.Data.Controller.PendingStartup.Owner.SlotId, Is.EqualTo(test.Data.SlotId));
                Assert.That(test.Data.Target.Calls, Is.Zero);
                Assert.That(test.Workers, Is.Empty);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ANewGameOfferCannotCommitAfterItsCreationGuaranteeIsLost(bool duringFinalObservation)
        {
            using (var test = new Fixture())
            {
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var choice = test.Data.Controller.PendingStartup;
                if (duringFinalObservation)
                {
                    test.Port.ReadOverride = _ =>
                    {
                        test.Port.Capabilities &= ~StorageGuarantees.AtomicCreate;
                        return null;
                    };
                }
                else { test.Port.Capabilities &= ~StorageGuarantees.AtomicCreate; }

                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(choice), "StorageCapabilityUnavailable");
                AssertNoStartupOrWrite(test);
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(choice), "ProductStartupChoiceStale");
            }
        }

        [Test]
        public void OnlyTheOfferedSlotApprovalQueuesOneCreateEvenWithNoRotationGuarantee()
        {
            using (var test = new Fixture())
            {
                test.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup;
                var checkedOwners = new List<ProgressSaveKey>();
                test.Port.CapabilitiesOverride = owner =>
                {
                    checkedOwners.Add(owner);
                    return test.Port.Capabilities;
                };
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var choice = test.Data.Controller.PendingStartup;
                var otherOwner = Valid(ProgressSaveKey.Create(choice.Owner.GameId, "slot-0002"));
                var otherChoice = new PrototypeProductController.StartupChoice(otherOwner, choice.Kind, null);
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(otherChoice), "ProductStartupChoiceStale");
                Assert.That(test.Data.Controller.PendingStartup, Is.SameAs(choice));
                Assert.That(test.Workers, Is.Empty);
                Assert.That(test.Publishes, Is.Zero);

                var product = Valid(test.Data.Controller.ConfirmStartup(choice));
                Assert.That(product.StartupProgress.InitialSave, Is.Not.Null);
                Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(choice), "LiveConfigurationChangeNotSupported");
                Success(product.Binding.Tick());
                Success(product.Binding.Tick());
                Assert.That(test.Workers.Count, Is.EqualTo(1));
                test.CompleteOne();

                Assert.That(test.Publishes, Is.EqualTo(1));
                Assert.That(product.Binding.LastSaveOutcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.True);
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.False);
                Assert.That(checkedOwners, Is.Not.Empty);
                Assert.That(checkedOwners.TrueForAll(owner => owner.CheckOwner(choice.Owner) == null), Is.True);
            }
        }

        [TestCase(StorageGuarantees.AtomicCreate, PublicationStatus.NotApplied)]
        [TestCase(StorageGuarantees.AtomicReplaceWithBackup, PublicationStatus.WriteConfirmed)]
        public void ExistingSlotCanRestoreAndItsNextWriteRequiresRotation(StorageGuarantees publication, PublicationStatus expected)
        {
            var test = new PrototypeProductStartupTests.Fixture();
            test.PutSaves(2);
            var before = test.Port.Stored(StorageFileId.Current);
            var backup = test.Port.Stored(StorageFileId.PreviousNormal);
            test.Port.Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | publication;
            int staged = 0;
            int publishes = 0;
            test.Port.StageTemporary = (lease, bytes) =>
            {
                staged++;
                test.Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            };
            test.Port.PublishOverride = (lease, request) =>
            {
                publishes++;
                Assert.That(request.Mode, Is.EqualTo(StoragePublishMode.Rotate));
                var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                test.Port.Put(StorageFileId.PreviousNormal, test.Port.Stored(StorageFileId.Current).CopyBytes());
                test.Port.Put(StorageFileId.Current, test.Port.Stored(temporary).CopyBytes());
                test.Port.Remove(temporary);
                return StorageMutationResult.Applied(StorageGuarantees.AtomicReplaceWithBackup);
            };

            using (test.Data.Controller)
            {
                var product = Valid(test.Inspect());
                Assert.That(product.StartupProgress.InitialSave, Is.Null);
                Assert.That(product.StartupProgress.Basis.ReadVersion, Is.EqualTo(before.State.Version));
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                Assert.That(staged, Is.Zero);
                Assert.That(publishes, Is.Zero);

                var progress = product.Progress;
                var ticket = progress.Requests.RequestManual("existing slot test").Ticket;
                var work = Valid(progress.Requests.Seal(ticket, StoragePublishMode.Rotate, product.StartupProgress.Basis));
                var result = progress.Save.Execute(work);
                Assert.That(result.Status, Is.EqualTo(expected));
                if (expected == PublicationStatus.NotApplied)
                {
                    Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
                    Assert.That(staged, Is.Zero);
                    Assert.That(publishes, Is.Zero);
                    Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(before));
                    Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
                }
                else
                {
                    Assert.That(staged, Is.EqualTo(1));
                    Assert.That(publishes, Is.EqualTo(1));
                    CollectionAssert.AreEqual(before.CopyBytes(), test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
                }
            }
        }

        private static void AssertNoStartupOrWrite(Fixture test)
        {
            Assert.That(test.Data.Controller.PendingStartup, Is.Null);
            Assert.That(test.Data.Controller.Current, Is.Null);
            Assert.That(test.Data.Target.Calls, Is.Zero);
            Assert.That(test.Workers, Is.Empty);
            Assert.That(test.Publishes, Is.Zero);
            Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
            Assert.That(test.Port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.False);
        }
    }
}
