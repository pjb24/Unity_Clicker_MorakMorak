using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationCurrentTests
    {
        [TestCase("success", StorageMutationStatus.Applied, null, 2)]
        [TestCase("pre-version", StorageMutationStatus.NotApplied, "StorageVersionChanged", 0)]
        [TestCase("backup-disappeared", StorageMutationStatus.NotApplied, "StorageVersionChanged", 0)]
        [TestCase("rename-unknown", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", 1)]
        [TestCase("sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", 1)]
        [TestCase("current-identity", StorageMutationStatus.OutcomeUnknown, "StoragePublishedCurrentMismatch", 1)]
        [TestCase("temporary-remains", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", 1)]
        [TestCase("post-version", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", 1)]
        public void Publish_BackupDispatchRequiresVerifiedAndSyncedCurrent(string fault, StorageMutationStatus status, string code, int changes)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var operation = template.Operation;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate, state, state, state);
            const string Copy = "work.rotation-copy";
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                FailSlotSyncNumber = fault == "sync" ? 4 : 0,
                LoseSlotChangeResult = fault == "rename-unknown"
            };
            native.PutFile(template.CurrentName);
            native.PutFile(template.PreviousNormalName);
            native.OnSlotSync = sync =>
            {
                if (sync == 3 && fault == "backup-disappeared")
                {
                    native.RemoveFile(template.PreviousNormalName);
                }
                if (sync == 4 && fault == "current-identity")
                {
                    native.PutFile(template.CurrentName);
                }
                if (sync == 4 && fault == "temporary-remains")
                {
                    native.PutFile(template.TemporaryName);
                }
            };

            var checks = new List<bool>();
            var backupChecks = new List<bool>();
            var mode = new RotationDouble();
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null, confirmationEntries: 7,
                checkBeforeMutation: () => null, rotationCopyName: Copy, prepareRotationCopy: () =>
                {
                    native.PutFile(Copy);
                    return FeatureValidationResult<StorageFileState>.Success(state);
                }, checkRotationCurrent: replaced =>
                {
                    checks.Add(replaced);
                    return (!replaced && fault == "pre-version") || (replaced && fault == "post-version")
                        ? new FeatureDiagnostic("StorageVersionChanged", "storage.current") : null;
                }, checkRotationBackup: replaced =>
                {
                    backupChecks.Add(replaced);
                    return null;
                });

            var result = new AndroidProgressSavePublication(native, mode).Publish(context);

            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic == null ? null : result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(native.SlotChanges.Count, Is.EqualTo(changes));
            Assert.That(native.HasFile(context.PreviousNormalName), Is.EqualTo(fault != "backup-disappeared"));
            Assert.That(native.HasFile(Copy), Is.EqualTo(fault != "success"));
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(backupChecks, Is.EqualTo(fault == "success" ? new[] { false, true } : new bool[0]));
            Assert.That(checks, Is.EqualTo(fault == "success" || fault == "post-version" ? new[] { false, true } : new[] { false }));
            Assert.That(native.OpenHandles, Is.Zero);
        }

        internal sealed class RotationDouble : IAndroidSavePublicationModes
        {
            internal int Calls { get; private set; }
            public AndroidSavePublicationModes ImplementedModes => AndroidSavePublicationModes.Rotate;

            public StorageMutationResult Publish(AndroidSavePublicationExecution execution)
            {
                Calls++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("TestUnexpectedMode", "storage.publish"));
            }
        }
    }
}
