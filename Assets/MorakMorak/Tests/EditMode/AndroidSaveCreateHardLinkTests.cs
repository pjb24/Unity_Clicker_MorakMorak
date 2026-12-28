using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveCreateHardLinkTests
    {
        [TestCase(false, 0)]
        [TestCase(true, AndroidSaveErrno.Invalid)]
        [TestCase(true, AndroidSaveErrno.NotSupported)]
        public void Publish_PathSupportsOnlyHardLink_SyncsCurrentBeforeUnlinkingTemporary(bool hasSymbol, int renameError)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = hasSymbol,
                ProbeNoReplaceError = renameError
            };
            var context = AndroidProgressSavePublicationTests.Context();
            var publication = new AndroidProgressSavePublication(native);
            bool sameFileBeforeUnlink = false;
            native.OnSlotSync = sync =>
            {
                if (sync == 3)
                {
                    sameFileBeforeUnlink = native.SameSlotFile(context.CurrentName, context.TemporaryName);
                }
            };

            var result = publication.Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync));
            Assert.That(native.SlotChanges, Is.EqualTo(new[] { "link", "unlink" }));
            Assert.That(native.SlotSyncsAtFirstChange, Is.EqualTo(2));
            Assert.That(native.SlotSyncsAtUnlink, Is.EqualTo(3));
            Assert.That(native.SlotSyncs, Is.EqualTo(4));
            Assert.That(sameFileBeforeUnlink, Is.True);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName }));
            AssertClosed(native);
        }

        [TestCase(false, 0, 0, true)]
        [TestCase(false, 0, AndroidSaveErrno.NotSupported, false)]
        [TestCase(true, AndroidSaveErrno.Io, 0, false)]
        public void GetCapabilities_HardLinkRequiresConfirmedRenameUnavailabilityAndPathSupport(bool hasSymbol, int renameError,
            int linkError, bool expected)
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = hasSymbol,
                ProbeNoReplaceError = renameError,
                ProbeLinkError = linkError
            };
            var context = AndroidProgressSavePublicationTests.Context();
            var publication = new AndroidProgressSavePublication(native);

            var capabilities = publication.GetCapabilities(context.RootDirectory, context.OwnerDirectory);

            var repair = StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.DirectorySync;
            Assert.That(capabilities, Is.EqualTo(expected
                ? repair | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup : repair));
            if (!expected)
            {
                var result = publication.Publish(context);
                AssertFailure(result, StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable");
                Assert.That(result.Diagnostic.Details, Is.EqualTo("Create/" + (renameError != 0 ? renameError : linkError)));
            }

            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.TemporaryName }));
            AssertClosed(native);
        }

        [TestCase("conflict", StorageMutationStatus.NotApplied, "StoragePublicationConflict", 1, true)]
        [TestCase("lost-response", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", 1, true)]
        [TestCase("changed-link", StorageMutationStatus.OutcomeUnknown, "StorageLinkIdentityUnverified", 1, true)]
        [TestCase("changed-temporary-after-sync", StorageMutationStatus.OutcomeUnknown, "StorageLinkIdentityUnverified", 1, true)]
        [TestCase("link-sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", 1, true)]
        [TestCase("unlink", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", 2, true)]
        [TestCase("final-sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", 2, false)]
        public void Publish_InterruptedHardLink_StopsAtFailureAndPreservesRemainingFiles(string fault, StorageMutationStatus status,
            string code, int changeCalls, bool hasTemporary)
        {
            var context = AndroidProgressSavePublicationTests.Context();
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = false,
                ConflictAtFirstChange = fault == "conflict",
                LoseSlotChangeResult = fault == "lost-response",
                FailSlotSyncNumber = fault == "link-sync" ? 3 : fault == "final-sync" ? 4 : 0,
                SlotUnlinkError = fault == "unlink" ? AndroidSaveErrno.Io : 0
            };
            if (fault == "changed-link")
            {
                native.AfterSlotLink = () => native.PutFile(context.CurrentName);
            }
            if (fault == "changed-temporary-after-sync")
            {
                native.OnSlotSync = sync =>
                {
                    if (sync == 3)
                    {
                        native.PutFile(context.TemporaryName);
                    }
                };
            }

            var result = new AndroidProgressSavePublication(native).Publish(context);

            AssertFailure(result, status, code);
            Assert.That(native.SlotChanges, Is.EqualTo(changeCalls == 1 ? new[] { "link" } : new[] { "link", "unlink" }));
            Assert.That(native.HasFile(context.CurrentName), Is.True);
            Assert.That(native.HasFile(context.TemporaryName), Is.EqualTo(hasTemporary));
            Assert.That(native.HasFile(context.PreviousNormalName), Is.False);
            if (fault == "conflict" || fault == "changed-link" || fault == "changed-temporary-after-sync")
            {
                Assert.That(native.SameSlotFile(context.CurrentName, context.TemporaryName), Is.False);
            }
            AssertClosed(native);
        }

        [Test]
        public void Publish_IdentityChecksWouldConsumeReadbackBudget_StopsBeforeLink()
        {
            var context = AndroidProgressSavePublicationTests.Context();
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = false };
            int remaining = context.ConfirmationEntries + 3 + 4;
            for (int index = 0; index < StorageIoBudget.MaximumDirectoryEntries - remaining; index++)
            {
                Assert.That(context.Operation.Budget.ExamineDirectoryEntry(), Is.Null);
            }

            var result = new AndroidProgressSavePublication(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.NotApplied, "SaveIoBudgetExceeded");
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.TemporaryName }));
            AssertClosed(native);
        }

        private static void AssertFailure(StorageMutationResult result, StorageMutationStatus status, string code)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
        }

        private static void AssertClosed(AndroidProgressSavePublicationTests.FileOperationsDouble native)
        {
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }
    }
}
