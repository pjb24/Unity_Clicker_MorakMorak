using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationNewBackupTests
    {
        [TestCase("rename")]
        [TestCase("link")]
        public void Publish_BackupIsAbsent_UsesVerifiedNoReplacePath(string method)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = method != "link" };
            var mode = new AndroidSaveRotationCurrentTests.RotationDouble();
            var context = Prepare(native);
            bool linkedBeforeRemoval = false;
            native.OnSlotSync = sync =>
            {
                if (method == "link" && sync == 5)
                {
                    linkedBeforeRemoval = native.SameSlotFile(context.RotationCopyName, context.PreviousNormalName);
                }
            };

            var result = new AndroidProgressSavePublication(native, mode).Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.DirectorySync));
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.PreviousNormalName }));
            if (method == "link")
            {
                Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename", "link", "unlink" }));
                Assert.That(linkedBeforeRemoval, Is.True);
                Assert.That(native.SlotSyncsAtUnlink, Is.EqualTo(5));
                Assert.That(native.SlotSyncs, Is.EqualTo(6));
            }
            else
            {
                Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename", "rename-no-replace" }));
                Assert.That(native.SlotSyncs, Is.EqualTo(5));
            }
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.OpenHandles, Is.Zero);
        }

        [TestCase(false, 0, AndroidSaveErrno.NotSupported)]
        [TestCase(true, AndroidSaveErrno.Io, 0)]
        public void Publish_NoConfirmedBackupMethod_StopsBeforeReplacingCurrent(bool hasSymbol, int renameError, int linkError)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = hasSymbol,
                ProbeNoReplaceError = renameError,
                ProbeLinkError = linkError
            };
            var context = Prepare(native);
            var publication = new AndroidProgressSavePublication(native, new AndroidSaveRotationCurrentTests.RotationDouble());

            Assert.That(publication.GetCapabilities(context.RootDirectory, context.OwnerDirectory), Is.EqualTo(StorageGuarantees.None));
            var result = publication.Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageCapabilityUnavailable"));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.TemporaryName }));
        }

        [TestCase("rename-conflict", false, "StoragePublicationConflict", false)]
        [TestCase("link-conflict", true, "StoragePublicationConflict", false)]
        [TestCase("rename-late-unsupported", false, "StorageCapabilityUnavailable", false)]
        [TestCase("link-identity", true, "StorageLinkIdentityUnverified", false)]
        [TestCase("link-sync", true, "StorageDirectorySyncFailed", false)]
        [TestCase("unlink", true, "StoragePublicationUnknown", true)]
        [TestCase("last-sync", true, "StorageDirectorySyncFailed", true)]
        public void Publish_UncertainBackupCreation_PreservesRemainingNamesWithoutRetry(string fault, bool link, string code, bool unlinked)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = !link,
                FailSlotSyncNumber = fault == "link-sync" ? 5 : fault == "last-sync" ? 6 : 0,
                SlotUnlinkError = fault == "unlink" ? AndroidSaveErrno.Io : 0
            };
            var context = Prepare(native);
            native.BeforeSlotChange = call =>
            {
                if (call == "rename")
                {
                    return;
                }
                if (fault == "rename-conflict" || fault == "link-conflict")
                {
                    native.PutFile(context.PreviousNormalName);
                }
                if (fault == "rename-late-unsupported")
                {
                    native.SlotRenameError = AndroidSaveErrno.NotSupported;
                }
            };
            if (fault == "link-identity")
            {
                native.AfterSlotLink = () => native.PutFile(context.RotationCopyName);
            }

            var result = new AndroidProgressSavePublication(native, new AndroidSaveRotationCurrentTests.RotationDouble()).Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.OutcomeUnknown));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
            Assert.That(native.HasFile(context.CurrentName), Is.True);
            Assert.That(native.HasFile(context.PreviousNormalName), Is.EqualTo(fault != "rename-late-unsupported"));
            Assert.That(native.HasFile(context.RotationCopyName), Is.EqualTo(fault != "last-sync"));
            if (!link)
            {
                Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename", "rename-no-replace" }));
            }
            else
            {
                Assert.That(native.SlotChanges, Is.EqualTo(unlinked ? new[] { "rename", "link", "unlink" } : new[] { "rename", "link" }));
            }
            if (fault == "rename-conflict" || fault == "link-conflict" || fault == "link-identity")
            {
                Assert.That(native.SameSlotFile(context.PreviousNormalName, context.RotationCopyName), Is.False);
            }
            Assert.That(native.OpenHandles, Is.Zero);
        }

        private static ProgressSaveFilePublicationContext Prepare(AndroidProgressSavePublicationTests.FileOperationsDouble native)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var operation = template.Operation;
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(operation, StoragePublishMode.Rotate, state, StorageFileState.Absent, state);
            const string Copy = "work.rotation-copy";
            native.PutFile(template.CurrentName);
            return new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null, confirmationEntries: 7,
                checkBeforeMutation: () => null, rotationCopyName: Copy, prepareRotationCopy: () =>
                {
                    native.PutFile(Copy);
                    return FeatureValidationResult<StorageFileState>.Success(state);
                }, checkRotationCurrent: _ => null, checkRotationBackup: _ => null);
        }
    }
}
