using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using NativeFiles = MorakMorak.Tests.EditMode.AndroidProgressSavePublicationTests.FileOperationsDouble;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRepairCapabilityTests
    {
        private const StorageGuarantees Missing = StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync;
        private const StorageGuarantees Occupied = StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.DirectorySync;

        [TestCase("no-replace", false, Missing)]
        [TestCase("hard-link", false, Missing)]
        [TestCase("ambiguous-no-replace", false, StorageGuarantees.None)]
        [TestCase("replacement-only", false, StorageGuarantees.None)]
        [TestCase("replacement-only", true, Occupied)]
        [TestCase("create-only", true, StorageGuarantees.None)]
        [TestCase("sync", false, StorageGuarantees.None)]
        [TestCase("sync", true, StorageGuarantees.None)]
        [TestCase("mount", true, StorageGuarantees.None)]
        public void GetRepairCapabilities_ChecksTheRequestedRepairRatherThanTheAggregateFlags(string scenario, bool occupied,
            StorageGuarantees expected)
        {
            var native = new NativeFiles();
            switch (scenario)
            {
                case "no-replace": native.ProbeLinkError = AndroidSaveErrno.NotSupported; break;
                case "hard-link": native.HasRenameNoReplace = false; break;
                case "ambiguous-no-replace": native.ProbeNoReplaceError = AndroidSaveErrno.Io; break;
                case "replacement-only":
                    native.HasRenameNoReplace = false;
                    native.ProbeLinkError = AndroidSaveErrno.NotSupported;
                    break;
                case "create-only": native.ProbeRenameError = AndroidSaveErrno.NotSupported; break;
                case "sync": native.FailSlotSyncNumber = 1; break;
                case "mount": native.SlotMount = 2; break;
            }
            var template = AndroidProgressSavePublicationTests.Context();
            var adapter = new AndroidProgressSavePublication(native);

            var capabilities = adapter.GetRepairCapabilities(template.RootDirectory, template.OwnerDirectory, occupied);

            Assert.That(capabilities, Is.EqualTo(expected));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { template.TemporaryName }));
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_ReprobesRepairSupportAndRejectsLossBeforeRecheckingOrMutatingFiles(bool occupied)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var native = new NativeFiles();
            native.PutFile(template.PreviousNormalName);
            const string Quarantine = "progress.repair.quarantine";
            if (occupied)
            {
                native.PutFile(template.CurrentName);
                native.PutFile(Quarantine);
            }
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Repair, occupied ? state : StorageFileState.Absent,
                state, state, occupied ? state : null);
            int checks = 0;
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, occupied ? Quarantine : null,
                confirmationEntries: 16, checkBeforeMutation: () => { checks++; return null; });
            var adapter = new AndroidProgressSavePublication(native);
            Assert.That(adapter.GetRepairCapabilities(context.RootDirectory, context.OwnerDirectory, occupied), Is.EqualTo(occupied ? Occupied : Missing));
            if (occupied) { native.ProbeRenameError = AndroidSaveErrno.NotSupported; }
            else
            {
                native.HasRenameNoReplace = false;
                native.ProbeLinkError = AndroidSaveErrno.NotSupported;
            }

            var result = adapter.Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
            Assert.That(checks, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(occupied
                ? new[] { context.CurrentName, context.PreviousNormalName, context.TemporaryName, Quarantine }
                : new[] { context.PreviousNormalName, context.TemporaryName }));
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }
    }
}
