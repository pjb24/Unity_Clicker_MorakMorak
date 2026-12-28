using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveCreateRenameTests
    {
        [TestCase(true, 0, true)]
        [TestCase(false, 0, false)]
        [TestCase(true, AndroidSaveErrno.Invalid, false)]
        [TestCase(true, AndroidSaveErrno.NotSupported, false)]
        public void GetCapabilities_WithoutHardLinksRequiresSupportedRename(bool hasSymbol, int probeError, bool expected)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = hasSymbol,
                ProbeNoReplaceError = probeError,
                ProbeLinkError = AndroidSaveErrno.NotSupported
            };
            var context = AndroidProgressSavePublicationTests.Context();
            var publication = new AndroidProgressSavePublication(native);

            var capabilities = publication.GetCapabilities(context.RootDirectory, context.OwnerDirectory);

            var repair = StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.DirectorySync;
            Assert.That(capabilities, Is.EqualTo(expected
                ? repair | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup : repair));
            Assert.That(native.SlotChanges, Is.Empty);
            if (!expected)
            {
                var result = publication.Publish(context);
                Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
                Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
                Assert.That(result.Diagnostic.Details, Is.EqualTo("Create/" + AndroidSaveErrno.NotSupported));
                Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
                Assert.That(native.SlotChanges, Is.Empty);
                Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.TemporaryName }));
            }

            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

        [TestCase("success", StorageMutationStatus.Applied, null, true, false, 3)]
        [TestCase("collision", StorageMutationStatus.NotApplied, "StoragePublicationConflict", true, true, 2)]
        [TestCase("late-unsupported", StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable", false, true, 2)]
        [TestCase("response-lost", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", true, false, 2)]
        [TestCase("post-sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", true, false, 3)]
        public void Publish_ProductionCreateUsesOneNoReplaceCall(string scenario, StorageMutationStatus status, string code,
            bool hasCurrent, bool hasTemporary, int expectedSyncs)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                ConflictAtFirstChange = scenario == "collision",
                SlotRenameError = scenario == "late-unsupported" ? AndroidSaveErrno.NotSupported : 0,
                LoseSlotChangeResult = scenario == "response-lost",
                FailSlotSyncNumber = scenario == "post-sync" ? 3 : 0
            };
            var publication = new AndroidProgressSavePublication(native);
            var context = AndroidProgressSavePublicationTests.Context();

            var result = publication.Publish(context);

            Assert.That(result.Status, Is.EqualTo(status));
            if (code == null)
            {
                Assert.That(result.Diagnostic, Is.Null);
            }
            else
            {
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            }

            Assert.That(result.ObservedGuarantees, Is.EqualTo(status == StorageMutationStatus.Applied
                ? StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync : StorageGuarantees.None));
            Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename-no-replace" }));
            Assert.That(native.SlotSyncsAtFirstChange, Is.EqualTo(2));
            Assert.That(native.SlotSyncs, Is.EqualTo(expectedSyncs));
            Assert.That(native.HasFile(context.CurrentName), Is.EqualTo(hasCurrent));
            Assert.That(native.HasFile(context.TemporaryName), Is.EqualTo(hasTemporary));
            Assert.That(native.HasFile(context.PreviousNormalName), Is.False);
            Assert.That(native.SlotFiles, Has.Count.EqualTo((hasCurrent ? 1 : 0) + (hasTemporary ? 1 : 0)));
            if (hasCurrent && hasTemporary)
            {
                Assert.That(native.SameSlotFile(context.CurrentName, context.TemporaryName), Is.False);
            }
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

        [Test]
        public void Publish_CreateCapabilityDoesNotAdmitAnOccupiedRepairWithoutReplacementSupport()
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { ProbeRenameError = AndroidSaveErrno.NotSupported };
            var template = AndroidProgressSavePublicationTests.Context();
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Repair, state, state, state, state);
            const string Quarantine = "progress.repair.quarantine";
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, Quarantine, template.ConfirmationEntries);
            native.PutFile(context.CurrentName);
            native.PutFile(context.PreviousNormalName);
            native.PutFile(Quarantine);
            var publication = new AndroidProgressSavePublication(native);

            Assert.That(publication.GetCapabilities(context.RootDirectory, context.OwnerDirectory),
                Is.EqualTo(StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync));
            var result = publication.Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
            Assert.That(result.Diagnostic.Details, Is.EqualTo("RepairOccupied/" + AndroidSaveErrno.NotSupported));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.PreviousNormalName, context.TemporaryName, Quarantine }));
        }

    }
}
