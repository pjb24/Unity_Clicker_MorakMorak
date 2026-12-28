using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using NativeFiles = MorakMorak.Tests.EditMode.AndroidProgressSavePublicationTests.FileOperationsDouble;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRepairMissingTests
    {
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void Publish_MissingCurrentPublishesTheStagedFileAndRetainsTheBackup(bool hasSymbol, bool useLink)
        {
            var native = new NativeFiles
            {
                HasRenameNoReplace = hasSymbol,
                ProbeNoReplaceError = hasSymbol && useLink ? AndroidSaveErrno.Invalid : 0
            };
            var context = Context(native);
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);
            bool linkedBeforeUnlink = false;
            native.OnSlotSync = sync =>
            {
                if (useLink && sync == 3) { linkedBeforeUnlink = native.SameSlotFile(context.TemporaryName, context.CurrentName); }
            };

            var result = RepairAdapter(native).Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync));
            Assert.That(native.SlotChanges, Is.EqualTo(useLink ? new[] { "link", "unlink" } : new[] { "rename-no-replace" }));
            Assert.That(native.SlotSyncsAtFirstChange, Is.EqualTo(2));
            Assert.That(native.SlotSyncsAtUnlink, Is.EqualTo(useLink ? 3 : 0));
            Assert.That(native.SlotSyncs, Is.EqualTo(useLink ? 4 : 3));
            Assert.That(linkedBeforeUnlink, Is.EqualTo(useLink));
            Assert.That(native.SlotFileIdentity(context.CurrentName), Is.EqualTo(staged));
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup));
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.PreviousNormalName }));
            AssertClosed(native);
        }

        [TestCase(false, "conflict", "StoragePublicationConflict")]
        [TestCase(true, "conflict", "StoragePublicationConflict")]
        [TestCase(false, "operation-disappeared", "StorageCapabilityUnavailable")]
        public void Publish_KnownRejectionPreservesExistingNamesAndDoesNotTryAnotherMethod(bool useLink, string fault, string code)
        {
            var native = new NativeFiles
            {
                HasRenameNoReplace = !useLink,
                ConflictAtFirstChange = fault == "conflict",
                SlotRenameError = fault == "operation-disappeared" ? AndroidSaveErrno.NotSupported : 0
            };
            var context = Context(native);
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.NotApplied, code);
            Assert.That(native.SlotChanges, Is.EqualTo(new[] { useLink ? "link" : "rename-no-replace" }));
            Assert.That(native.HasFile(context.CurrentName), Is.EqualTo(fault == "conflict"));
            if (fault == "conflict") { Assert.That(native.SlotFileIdentity(context.CurrentName), Is.Not.EqualTo(staged)); }
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup));
            Assert.That(native.SlotFileIdentity(context.TemporaryName), Is.EqualTo(staged));
            Assert.That(native.SlotFiles, Has.Count.EqualTo(fault == "conflict" ? 3 : 2));
            AssertClosed(native);
        }

        [TestCase(false, "response", "StoragePublicationUnknown", 1, false)]
        [TestCase(true, "response", "StoragePublicationUnknown", 1, true)]
        [TestCase(false, "final-sync", "StorageDirectorySyncFailed", 1, false)]
        [TestCase(true, "link-sync", "StorageDirectorySyncFailed", 1, true)]
        [TestCase(true, "unlink", "StoragePublicationUnknown", 2, true)]
        [TestCase(true, "final-sync", "StorageDirectorySyncFailed", 2, false)]
        [TestCase(true, "temporary-replaced", "StorageLinkIdentityUnverified", 1, true)]
        [TestCase(true, "backup-replaced", "StoragePublishedBackupMismatch", 1, true)]
        [TestCase(false, "backup-replaced", "StoragePublishedBackupMismatch", 1, false)]
        [TestCase(false, "current-replaced", "StoragePublishedCurrentMismatch", 1, false)]
        [TestCase(false, "temporary-returned", "StorageVersionChanged", 1, true)]
        public void Publish_UncertainResultStopsAndPreservesTheObservedFiles(bool useLink, string fault, string code, int changes, bool hasTemporary)
        {
            var native = new NativeFiles
            {
                HasRenameNoReplace = !useLink,
                LoseSlotChangeResult = fault == "response",
                SlotUnlinkError = fault == "unlink" ? AndroidSaveErrno.Io : 0,
                FailSlotSyncNumber = fault == "link-sync" ? 3 : fault == "final-sync" ? (useLink ? 4 : 3) : 0
            };
            var context = Context(native);
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);
            native.OnSlotSync = sync =>
            {
                if (sync != 3) { return; }
                switch (fault)
                {
                    case "current-replaced": native.PutFile(context.CurrentName); break;
                    case "backup-replaced": native.PutFile(context.PreviousNormalName); break;
                    case "temporary-replaced":
                    case "temporary-returned": native.PutFile(context.TemporaryName); break;
                }
            };

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.OutcomeUnknown, code);
            var expectedCalls = useLink ? (changes == 2 ? new[] { "link", "unlink" } : new[] { "link" }) : new[] { "rename-no-replace" };
            Assert.That(native.SlotChanges, Is.EqualTo(expectedCalls));
            Assert.That(native.HasFile(context.TemporaryName), Is.EqualTo(hasTemporary));
            Assert.That(native.SlotFileIdentity(context.CurrentName) == staged, Is.EqualTo(fault != "current-replaced"));
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName) == backup, Is.EqualTo(fault != "backup-replaced"));
            if (hasTemporary)
            {
                Assert.That(native.SlotFileIdentity(context.TemporaryName) == staged,
                    Is.EqualTo(fault != "temporary-replaced" && fault != "temporary-returned"));
            }
            Assert.That(native.SlotFiles, Has.Count.EqualTo(hasTemporary ? 3 : 2));
            AssertClosed(native);
        }

        [TestCase("ambiguous-probe", "StorageCapabilityUnavailable", false)]
        [TestCase("neither-method", "StorageCapabilityUnavailable", false)]
        [TestCase("budget", "SaveIoBudgetExceeded", false)]
        [TestCase("budget", "SaveIoBudgetExceeded", true)]
        public void Publish_StopsBeforeMutationWithoutConfirmedOperationsOrReadbackBudget(string fault, string code, bool useLink)
        {
            var native = new NativeFiles
            {
                HasRenameNoReplace = !useLink && fault != "neither-method",
                ProbeNoReplaceError = fault == "ambiguous-probe" ? AndroidSaveErrno.Io : 0,
                ProbeLinkError = fault == "neither-method" ? AndroidSaveErrno.NotSupported : 0
            };
            var context = Context(native);
            if (fault == "budget")
            {
                int remaining = context.ConfirmationEntries + 3 + (useLink ? 9 : 4);
                for (int index = 0; index < StorageIoBudget.MaximumDirectoryEntries - remaining; index++)
                {
                    Assert.That(context.Operation.Budget.ExamineDirectoryEntry(), Is.Null);
                }
            }

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.NotApplied, code);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.TemporaryName, context.PreviousNormalName }));
            AssertClosed(native);
        }

        private static ProgressSaveFilePublicationContext Context(NativeFiles native)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            native.PutFile(template.PreviousNormalName);
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Repair, StorageFileState.Absent, state, state);
            return new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null,
                confirmationEntries: 7, checkBeforeMutation: () => null);
        }

        private static AndroidProgressSavePublication RepairAdapter(NativeFiles native) => new AndroidProgressSavePublication(native);

        private static void AssertFailure(StorageMutationResult result, StorageMutationStatus status, string code)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
        }

        private static void AssertClosed(NativeFiles native)
        {
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

    }
}
