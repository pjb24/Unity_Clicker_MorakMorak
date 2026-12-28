using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationCapabilityTests
    {
        private const StorageGuarantees Create = StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync;
        private const StorageGuarantees AllModes = Create | StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.AtomicRepairPreservingBackup;
        private const StorageGuarantees OccupiedRepair = StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.DirectorySync;

        [TestCase("rename-only", AllModes)]
        [TestCase("link-without-symbol", AllModes)]
        [TestCase("link-with-unsupported-flag", AllModes)]
        [TestCase("replace-unavailable", Create)]
        [TestCase("replace-io", Create)]
        [TestCase("no-safe-backup-creation", OccupiedRepair)]
        [TestCase("no-replace-io", OccupiedRepair)]
        [TestCase("slot-sync", StorageGuarantees.None)]
        [TestCase("different-mount", StorageGuarantees.None)]
        public void GetCapabilities_DefaultAdapterRequiresAllRotationOperationsOnThePath(string scenario, StorageGuarantees expected)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            switch (scenario)
            {
                case "rename-only": native.ProbeLinkError = AndroidSaveErrno.NotSupported; break;
                case "link-without-symbol": native.HasRenameNoReplace = false; break;
                case "link-with-unsupported-flag": native.ProbeNoReplaceError = AndroidSaveErrno.Invalid; break;
                case "replace-unavailable": native.ProbeRenameError = AndroidSaveErrno.NotSupported; break;
                case "replace-io":
                    native.HasRenameNoReplace = false;
                    native.ProbeRenameError = AndroidSaveErrno.Io;
                    break;
                case "no-safe-backup-creation":
                    native.HasRenameNoReplace = false;
                    native.ProbeLinkError = AndroidSaveErrno.NotSupported;
                    break;
                case "no-replace-io": native.ProbeNoReplaceError = AndroidSaveErrno.Io; break;
                case "slot-sync": native.FailSlotSyncNumber = 1; break;
                case "different-mount": native.SlotMount = 2; break;
            }
            var template = AndroidProgressSavePublicationTests.Context();
            var publication = new AndroidProgressSavePublication(native);

            var actual = publication.GetCapabilities(template.RootDirectory, template.OwnerDirectory);

            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { template.TemporaryName }));
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

        [TestCase(true, "replace")]
        [TestCase(false, "backup-create")]
        [TestCase(true, "sync")]
        [TestCase(false, "mount")]
        public void Publish_LossOfPreviouslyAdvertisedSupport_StopsBeforePreparingTheCopy(bool hasBackup, string lost)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            var template = AndroidProgressSavePublicationTests.Context();
            native.PutFile(template.CurrentName);
            if (hasBackup) { native.PutFile(template.PreviousNormalName); }
            ulong current = native.SlotFileIdentity(template.CurrentName);
            ulong staged = native.SlotFileIdentity(template.TemporaryName);
            ulong backup = hasBackup ? native.SlotFileIdentity(template.PreviousNormalName) : 0;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Rotate, state,
                hasBackup ? state : StorageFileState.Absent, state);
            int leaseChecks = 0;
            int copyPreparations = 0;
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null,
                confirmationEntries: 12, checkBeforeMutation: () =>
                {
                    leaseChecks++;
                    return null;
                }, rotationCopyName: "work.rotation-copy", prepareRotationCopy: () =>
                {
                    copyPreparations++;
                    return FeatureValidationResult<StorageFileState>.Success(state);
                });
            var publication = new AndroidProgressSavePublication(native);
            Assert.That(publication.GetCapabilities(context.RootDirectory, context.OwnerDirectory), Is.EqualTo(AllModes));
            switch (lost)
            {
                case "replace": native.ProbeRenameError = AndroidSaveErrno.NotSupported; break;
                case "backup-create":
                    native.HasRenameNoReplace = false;
                    native.ProbeLinkError = AndroidSaveErrno.NotSupported;
                    break;
                case "sync": native.FailSlotSyncNumber = native.SlotSyncs + 1; break;
                case "mount": native.SlotMount = 2; break;
            }

            var result = publication.Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
            Assert.That(leaseChecks, Is.Zero);
            Assert.That(copyPreparations, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFileIdentity(context.CurrentName), Is.EqualTo(current));
            Assert.That(native.SlotFileIdentity(context.TemporaryName), Is.EqualTo(staged));
            Assert.That(native.HasFile(context.PreviousNormalName), Is.EqualTo(hasBackup));
            if (hasBackup) { Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup)); }
            Assert.That(native.HasFile(context.RotationCopyName), Is.False);
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }
    }
}
