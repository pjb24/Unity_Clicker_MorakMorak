using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationBackupTests
    {
        [TestCase("success", StorageMutationStatus.Applied, null, true, false)]
        [TestCase("backup-version", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", false, true)]
        [TestCase("backup-disappeared", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", false, true)]
        [TestCase("rename-unsupported", StorageMutationStatus.OutcomeUnknown, "StorageCapabilityUnavailable", true, true)]
        [TestCase("rename-response-lost", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", true, false)]
        [TestCase("sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", true, false)]
        [TestCase("backup-identity", StorageMutationStatus.OutcomeUnknown, "StoragePublishedBackupMismatch", true, false)]
        [TestCase("copy-remains", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", true, true)]
        [TestCase("readback-version", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", true, false)]
        public void Publish_ExistingBackupUsesCopyAndStopsOnAnyUncertainResult(string fault, StorageMutationStatus status, string code,
            bool backupCall, bool hasCopy)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var operation = template.Operation;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate, state, state, state);
            const string Copy = "work.rotation-copy";
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { FailSlotSyncNumber = fault == "sync" ? 5 : 0 };
            native.PutFile(template.CurrentName);
            native.PutFile(template.PreviousNormalName);
            native.OnSlotSync = sync =>
            {
                if (sync == 4)
                {
                    if (fault == "backup-disappeared") { native.RemoveFile(template.PreviousNormalName); }
                    if (fault == "rename-unsupported") { native.SlotRenameError = AndroidSaveErrno.NotSupported; }
                    if (fault == "rename-response-lost") { native.LoseSlotChangeResult = true; }
                }
                if (sync == 5)
                {
                    if (fault == "backup-identity") { native.PutFile(template.PreviousNormalName); }
                    if (fault == "copy-remains") { native.PutFile(Copy); }
                }
            };
            var mode = new AndroidSaveRotationCurrentTests.RotationDouble();
            int finalChecks = 0;
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null, confirmationEntries: 7,
                checkBeforeMutation: () => null, rotationCopyName: Copy, prepareRotationCopy: () =>
                {
                    native.PutFile(Copy);
                    return FeatureValidationResult<StorageFileState>.Success(state);
                }, checkRotationCurrent: _ => null, checkRotationBackup: replaced =>
                {
                    if (replaced) { finalChecks++; }
                    return (replaced && fault == "readback-version") || (!replaced && fault == "backup-version")
                        ? new FeatureDiagnostic("StorageVersionChanged", "storage.previousNormal") : null;
                });

            var result = new AndroidProgressSavePublication(native, mode).Publish(context);

            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic == null ? null : result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(fault == "success"
                ? StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.DirectorySync : StorageGuarantees.None));
            Assert.That(native.SlotChanges, Is.EqualTo(backupCall ? new[] { "rename", "rename" } : new[] { "rename" }));
            Assert.That(native.HasFile(context.PreviousNormalName), Is.EqualTo(fault != "backup-disappeared"));
            Assert.That(native.HasFile(Copy), Is.EqualTo(hasCopy));
            Assert.That(native.HasFile(context.TemporaryName), Is.False);
            Assert.That(native.HasFile(context.CurrentName), Is.True);
            Assert.That(finalChecks, Is.EqualTo(fault == "success" || fault == "readback-version" ? 1 : 0));
            if (fault == "success")
            {
                Assert.That(native.SlotSyncs, Is.EqualTo(5));
            }
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.OpenHandles, Is.Zero);
        }
    }
}
