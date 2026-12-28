using System;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using NativeFiles = MorakMorak.Tests.EditMode.AndroidProgressSavePublicationTests.FileOperationsDouble;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRepairOccupiedTests
    {
        private const string Quarantine = "progress.repair.quarantine";
        private const int ConfirmationEntries = 7;

        [TestCase(true)]
        [TestCase(false)]
        public void Publish_RepairsOnlyTheCurrentNameAfterSyncAndKeepsBackupAndQuarantine(bool canCreateNames)
        {
            var native = new NativeFiles
            {
                HasRenameNoReplace = canCreateNames,
                ProbeLinkError = canCreateNames ? 0 : AndroidSaveErrno.NotSupported
            };
            int checks = 0;
            var context = Context(native, () =>
            {
                checks++;
                Assert.That(native.SlotSyncs, Is.EqualTo(2));
                return null;
            });
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);
            ulong quarantine = native.SlotFileIdentity(Quarantine);

            var result = RepairAdapter(native).Publish(context);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.DirectorySync));
            Assert.That(checks, Is.EqualTo(1));
            Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename" }));
            Assert.That(native.SlotSyncsAtFirstChange, Is.EqualTo(2));
            Assert.That(native.SlotSyncs, Is.EqualTo(3));
            Assert.That(native.SlotFileIdentity(context.CurrentName), Is.EqualTo(staged));
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup));
            Assert.That(native.SlotFileIdentity(Quarantine), Is.EqualTo(quarantine));
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.PreviousNormalName, Quarantine }));
            AssertClosed(native);
        }

        [TestCase("unsupported", "StorageCapabilityUnavailable", 0)]
        [TestCase("pre-sync", "StorageDirectorySyncFailed", 0)]
        [TestCase("quarantine-missing", "StorageVersionChanged", 0)]
        [TestCase("quarantine-mount", "StorageVersionChanged", 0)]
        [TestCase("quarantine-alias", "StorageRepairFileIdentityConflict", 0)]
        [TestCase("budget", "SaveIoBudgetExceeded", 0)]
        [TestCase("late-budget", "SaveIoBudgetExceeded", 1)]
        [TestCase("lease", "StorageLeaseNotOwned", 1)]
        [TestCase("version", "StorageVersionChanged", 1)]
        public void Publish_RejectsBeforeChangingAnyNameWhenPreparationIsUnconfirmed(string fault, string code, int checks)
        {
            var native = new NativeFiles
            {
                ProbeRenameError = fault == "unsupported" ? AndroidSaveErrno.NotSupported : 0,
                FailSlotSyncNumber = fault == "pre-sync" ? 2 : 0
            };
            int checkedLease = 0;
            var template = AndroidProgressSavePublicationTests.Context();
            var context = Context(native, () =>
            {
                checkedLease++;
                if (fault == "late-budget") { LimitEntries(template.Operation.Budget, ConfirmationEntries + 7); }
                if (fault == "lease") { return new FeatureDiagnostic(code, "storage.lease"); }
                return fault == "version" ? new FeatureDiagnostic(code, "storage.quarantine") : null;
            }, template);
            if (fault == "quarantine-missing") { native.RemoveFile(Quarantine); }
            if (fault == "quarantine-mount") { native.PutFile(Quarantine, mount: 2); }
            if (fault == "quarantine-alias") { native.AliasSlotFile(context.CurrentName, Quarantine); }
            if (fault == "budget") { LimitEntries(context.Operation.Budget, context.ConfirmationEntries + 11); }
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong original = native.SlotFileIdentity(context.CurrentName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);
            ulong quarantine = native.HasFile(Quarantine) ? native.SlotFileIdentity(Quarantine) : 0;

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.NotApplied, code);
            Assert.That(checkedLease, Is.EqualTo(checks));
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFileIdentity(context.CurrentName), Is.EqualTo(original));
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup));
            Assert.That(native.SlotFileIdentity(context.TemporaryName), Is.EqualTo(staged));
            Assert.That(native.HasFile(Quarantine), Is.EqualTo(fault != "quarantine-missing"));
            if (quarantine != 0) { Assert.That(native.SlotFileIdentity(Quarantine), Is.EqualTo(quarantine)); }
            AssertClosed(native);
        }

        [TestCase("progress.json")]
        [TestCase("progress.last-good.json")]
        [TestCase(Quarantine)]
        [TestCase("progress.candidate.tmp")]
        public void Publish_RejectsAFileReplacedDuringTheManagedCheck(string name)
        {
            var native = new NativeFiles();
            ulong replacement = 0;
            var context = Context(native, () =>
            {
                native.PutFile(name);
                replacement = native.SlotFileIdentity(name);
                return null;
            });

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, StorageMutationStatus.NotApplied, "StorageVersionChanged");
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.SlotFileIdentity(name), Is.EqualTo(replacement));
            Assert.That(native.SlotFiles, Is.EquivalentTo(new[] { context.CurrentName, context.PreviousNormalName, context.TemporaryName, Quarantine }));
            AssertClosed(native);
        }

        [TestCase("operation-disappeared", StorageMutationStatus.NotApplied, "StorageCapabilityUnavailable", false)]
        [TestCase("response-before-change", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", false)]
        [TestCase("response-after-change", StorageMutationStatus.OutcomeUnknown, "StoragePublicationUnknown", true)]
        [TestCase("post-sync", StorageMutationStatus.OutcomeUnknown, "StorageDirectorySyncFailed", true)]
        [TestCase("new-current", StorageMutationStatus.OutcomeUnknown, "StoragePublishedCurrentMismatch", true)]
        [TestCase("new-backup", StorageMutationStatus.OutcomeUnknown, "StoragePublishedBackupMismatch", true)]
        [TestCase("new-quarantine", StorageMutationStatus.OutcomeUnknown, "StorageQuarantineMismatch", true)]
        [TestCase("temporary-returned", StorageMutationStatus.OutcomeUnknown, "StorageVersionChanged", true)]
        [TestCase("close", StorageMutationStatus.OutcomeUnknown, "StoragePublicationCloseFailed", true)]
        public void Publish_StopsAfterOneReplacementAndKeepsAllRemainingEvidence(string fault, StorageMutationStatus status,
            string code, bool replaced)
        {
            var native = new NativeFiles
            {
                SlotRenameError = fault == "operation-disappeared" ? AndroidSaveErrno.NotSupported
                    : fault == "response-before-change" ? AndroidSaveErrno.Io : 0,
                LoseSlotChangeResult = fault == "response-after-change",
                FailSlotSyncNumber = fault == "post-sync" ? 3 : 0,
                FailSlotCloseAfterChange = fault == "close"
            };
            var context = Context(native);
            ulong staged = native.SlotFileIdentity(context.TemporaryName);
            ulong original = native.SlotFileIdentity(context.CurrentName);
            ulong backup = native.SlotFileIdentity(context.PreviousNormalName);
            ulong quarantine = native.SlotFileIdentity(Quarantine);
            native.OnSlotSync = sync =>
            {
                if (sync != 3) { return; }
                switch (fault)
                {
                    case "new-current": native.PutFile(context.CurrentName); break;
                    case "new-backup": native.PutFile(context.PreviousNormalName); break;
                    case "new-quarantine": native.PutFile(Quarantine); break;
                    case "temporary-returned": native.PutFile(context.TemporaryName); break;
                }
            };

            var result = RepairAdapter(native).Publish(context);

            AssertFailure(result, status, code, fault == "close" ? StorageGuarantees.DirectorySync : StorageGuarantees.None);
            Assert.That(native.SlotChanges, Is.EqualTo(new[] { "rename" }));
            Assert.That(native.SlotFileIdentity(context.CurrentName) == (replaced ? staged : original), Is.EqualTo(fault != "new-current"));
            Assert.That(native.SlotFileIdentity(context.PreviousNormalName) == backup, Is.EqualTo(fault != "new-backup"));
            Assert.That(native.SlotFileIdentity(Quarantine) == quarantine, Is.EqualTo(fault != "new-quarantine"));
            Assert.That(native.HasFile(context.TemporaryName), Is.EqualTo(!replaced || fault == "temporary-returned"));
            if (!replaced) { Assert.That(native.SlotFileIdentity(context.TemporaryName), Is.EqualTo(staged)); }
            AssertClosed(native);
        }

        private static ProgressSaveFilePublicationContext Context(NativeFiles native, Func<FeatureDiagnostic> check = null,
            ProgressSaveFilePublicationContext template = null)
        {
            template = template ?? AndroidProgressSavePublicationTests.Context();
            native.PutFile(template.CurrentName);
            native.PutFile(template.PreviousNormalName);
            native.PutFile(Quarantine);
            var state = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Repair, state, state, state, state);
            return new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, Quarantine, confirmationEntries: ConfirmationEntries,
                checkBeforeMutation: check ?? (() => null));
        }

        private static AndroidProgressSavePublication RepairAdapter(NativeFiles native) => new AndroidProgressSavePublication(native);

        private static void LimitEntries(StorageIoBudget budget, int remaining)
        {
            while (budget.DirectoryEntriesExamined < StorageIoBudget.MaximumDirectoryEntries - remaining)
            {
                Assert.That(budget.ExamineDirectoryEntry(), Is.Null);
            }
        }

        private static void AssertFailure(StorageMutationResult result, StorageMutationStatus status, string code,
            StorageGuarantees observed = StorageGuarantees.None)
        {
            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(observed));
        }

        private static void AssertClosed(NativeFiles native)
        {
            Assert.That(native.OpenHandles, Is.Zero);
            Assert.That(native.ScratchDirectories, Is.Zero);
        }

    }
}
