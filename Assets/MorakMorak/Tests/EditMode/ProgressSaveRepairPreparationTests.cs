using System;
using System.IO;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using Fixture = MorakMorak.Tests.EditMode.ProgressSaveRepairTests.Fixture;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveRepairPreparationTests
    {
        [TestCase("budget", "SaveIoBudgetExceeded")]
        [TestCase("changed-current", "StorageObservationChanged")]
        [TestCase("closed-quarantine", "InjectedCloseFailure")]
        [TestCase("lost-lease", "StorageLeaseNotOwned")]
        [TestCase("temporary-response", "StorageTemporaryWriteFailed")]
        public void Stage_RequiresStableOriginalsAndVerifiedQuarantineBeforeStagingCandidate(string fault, string code)
        {
            var test = new Fixture(damaged: true);
            var port = test.Test.Port;
            var prepared = test.Prepare(test.Selection, test.OriginalState).Candidate;
            Assert.That(prepared, Is.Not.Null);
            bool writesQuarantine = fault != "budget" && fault != "changed-current";
            if (fault == "budget")
            {
                var budget = test.RepairOperation.Budget;
                Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
            }
            if (fault == "changed-current") { port.Put(StorageFileId.Current, new byte[] { 42 }); }
            if (fault == "closed-quarantine" || fault == "lost-lease")
            {
                var stage = port.StageQuarantine;
                port.StageQuarantine = (lease, bytes) =>
                {
                    var written = stage(lease, bytes);
                    if (fault == "closed-quarantine")
                    {
                        return StorageMutationResult.PartiallyApplied(new FeatureDiagnostic(code, "storage.quarantine/close"),
                            StorageGuarantees.FileFlush);
                    }
                    port.Fault = "lease-check";
                    return written;
                };
            }
            if (fault == "temporary-response")
            {
                var stage = port.StageTemporary;
                port.StageTemporary = (lease, bytes) =>
                {
                    stage(lease, bytes);
                    throw new IOException();
                };
            }
            var current = port.Stored(StorageFileId.Current);
            var backup = port.Stored(StorageFileId.PreviousNormal);

            var result = test.Writer.Stage(prepared);

            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Verified, Is.Null);
            Assert.That(test.QuarantineWrites, Is.EqualTo(writesQuarantine ? 1 : 0));
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(writesQuarantine));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(fault == "temporary-response"));
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(test.PublishCalls, Is.Zero);
        }

        [TestCase(false, "quarantine", "StorageObservationChanged")]
        [TestCase(true, "history-added", "StorageObservationChanged")]
        [TestCase(true, "history-bytes", "CompatibilityReviewRequired")]
        [TestCase(true, "same-version-current", "StorageVersionChanged")]
        public void Confirm_W4RejectsLateEvidenceOrDifferentBytes(bool damaged, string fault, string code)
        {
            var test = new Fixture(damaged, keepHistory: fault == "history-bytes");
            var port = test.Test.Port;
            var staged = test.Stage();
            Assert.That(staged.Verified, Is.Not.Null);
            var current = port.Stored(StorageFileId.Current);
            var backup = port.Stored(StorageFileId.PreviousNormal);
            switch (fault)
            {
                case "quarantine": port.Put(test.Quarantine, new byte[] { 42 }); break;
                case "history-added":
                    port.PublicationEvidence.Add(new StoragePublicationEvidence(backup.State, backup.State, StorageFileState.Absent));
                    break;
                case "history-bytes":
                    port.ReadHistoryOverride = row => StorageFileRead.Present(new byte[] { 42 }, row.Candidate.Version);
                    break;
                case "same-version-current":
                    port.ReadOverride = file => file.Equals(StorageFileId.Current)
                        ? FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(new byte[] { 42 }, current.State.Version)) : null;
                    break;
            }

            var result = test.Confirm(staged);

            Assert.That(result.Ready, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.True);
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.True);
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(test.PublishCalls, Is.Zero);
        }

        [TestCase(false, "unchanged", "TestStop")]
        [TestCase(true, "unchanged", "TestStop")]
        [TestCase(false, "current", "StorageVersionChanged")]
        [TestCase(true, "backup", "StorageVersionChanged")]
        [TestCase(true, "temporary", "StorageVersionChanged")]
        [TestCase(true, "quarantine", "StorageVersionChanged")]
        [TestCase(false, "unexpected-quarantine", "StorageObservationChanged")]
        [TestCase(true, "history-removed", "StorageObservationChanged")]
        [TestCase(true, "history-bytes", "CompatibilityReviewRequired")]
        [TestCase(false, "history-added", "StorageObservationChanged")]
        [TestCase(true, "budget", "SaveIoBudgetExceeded")]
        public void Publish_W5RechecksTheManagedFilesAndHistoryBeforeTheAdapterMayMutate(bool damaged, string fault, string code)
        {
            const string Prefix = "MorakMorak-RepairPreparation-";
            string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.Combine(parent, Prefix + Guid.NewGuid().ToString("N"));
            var owner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var operation = new StorageOperation(owner, Guid.NewGuid());
            var adapter = new RepairBoundaryDouble();
            var store = ProgressSaveFileStore.CreateWithPublicationContext(root, adapter);
            var lease = GameplayModelTestData.Valid(store.AcquireLease(operation));
            try
            {
                string slot = Path.Combine(root, "saves", owner.GameId, owner.SlotId);
                string currentPath = Path.Combine(slot, "progress.json");
                string backupPath = Path.Combine(slot, "progress.last-good.json");
                var original = new byte[] { 1, 2 };
                var candidate = new byte[] { 3, 4 };
                File.WriteAllBytes(backupPath, candidate);
                StorageFileState quarantine = null;
                if (damaged)
                {
                    File.WriteAllBytes(currentPath, original);
                    Assert.That(store.CreateQuarantine(lease, original).Status, Is.EqualTo(StorageMutationStatus.Applied));
                    quarantine = ReadState(StorageFileId.Quarantine(operation.OperationId));
                }
                Assert.That(store.CreateTemporary(lease, candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var backup = ReadState(StorageFileId.PreviousNormal);
                var history = new StoragePublicationEvidence(backup, backup, StorageFileState.Absent);
                string token = backup.Version.TrimEnd('=').Replace('+', '-').Replace('/', '_');
                string historyPath = Path.Combine(slot, "publication-v1." + token + "." + token + ".none");
                bool hasHistory = fault != "history-added";
                if (hasHistory) { File.WriteAllBytes(historyPath, candidate); }
                var request = new StoragePublishRequest(operation, StoragePublishMode.Repair, ReadState(StorageFileId.Current),
                    backup, ReadState(StorageFileId.Temporary(operation.OperationId)), quarantine,
                    expectedRepairHistory: hasHistory ? new[] { history } : Array.Empty<StoragePublicationEvidence>());
                adapter.Check = context =>
                {
                    switch (fault)
                    {
                        case "current": File.WriteAllBytes(currentPath, original); break;
                        case "backup": File.WriteAllBytes(backupPath, original); break;
                        case "temporary": File.WriteAllBytes(Path.Combine(slot, context.TemporaryName), original); break;
                        case "quarantine": File.WriteAllBytes(Path.Combine(slot, context.QuarantineName), candidate); break;
                        case "unexpected-quarantine":
                            File.WriteAllBytes(Path.Combine(slot, "progress." + operation.OperationId.ToString("N") + ".quarantine"), original);
                            break;
                        case "history-removed": File.Delete(historyPath); break;
                        case "history-bytes": File.WriteAllBytes(historyPath, original); break;
                        case "history-added": File.WriteAllBytes(historyPath, candidate); break;
                        case "budget":
                            var budget = operation.Budget;
                            Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
                            break;
                    }
                    var files = DataPaths().ToDictionary(path => path, File.ReadAllBytes);
                    var diagnostic = context.CheckBeforeMutation();
                    Assert.That(context.CheckBeforeMutation().Code, Is.EqualTo("StorageLeaseNotOwned"));
                    CollectionAssert.AreEquivalent(files.Keys, DataPaths());
                    foreach (var file in files) { CollectionAssert.AreEqual(file.Value, File.ReadAllBytes(file.Key)); }
                    return diagnostic ?? new FeatureDiagnostic("TestStop", "storage.publish");
                };

                var result = store.Publish(lease, request);

                Assert.That(adapter.Calls, Is.EqualTo(1));
                Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
                Assert.That(store.RemoveTemporary(lease, request.Temporary).Diagnostic.Code, Is.EqualTo("StorageTemporaryOwnershipUnverified"));

                string[] DataPaths() => Directory.GetFiles(slot).Where(path => Path.GetFileName(path) != "progress.lock").ToArray();
            }
            finally
            {
                store.ReleaseLease(lease);
                if (Directory.Exists(root))
                {
                    Assert.That(Path.GetDirectoryName(Path.GetFullPath(root)), Is.EqualTo(parent).IgnoreCase);
                    Assert.That(Path.GetFileName(root), Does.StartWith(Prefix));
                    Directory.Delete(root, recursive: true);
                }
            }

            StorageFileState ReadState(StorageFileId file) => GameplayModelTestData.Valid(store.Read(operation, file)).State;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Publish_AndroidRepairMustPassTheLeaseBoundCheckBeforeItsModeRuns(bool damaged)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            var modes = new AndroidRepairDouble();
            var present = template.Request.Temporary;
            var request = new StoragePublishRequest(template.Operation, StoragePublishMode.Repair,
                damaged ? present : StorageFileState.Absent, present, present, damaged ? present : null);
            const string Quarantine = "progress.repair.quarantine";
            native.PutFile(template.PreviousNormalName);
            if (damaged)
            {
                native.PutFile(template.CurrentName);
                native.PutFile(Quarantine);
            }
            int checks = 0;
            var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, template.Operation, request,
                template.CurrentName, template.PreviousNormalName, template.TemporaryName, damaged ? Quarantine : null, confirmationEntries: 12,
                checkBeforeMutation: () =>
                {
                    checks++;
                    return new FeatureDiagnostic("StorageLeaseNotOwned", "storage.lease");
                });

            var result = new AndroidProgressSavePublication(native, modes).Publish(context);

            Assert.That(checks, Is.EqualTo(1));
            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageLeaseNotOwned"));
            Assert.That(modes.Calls, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.HasFile(context.TemporaryName), Is.True);
            Assert.That(native.HasFile(context.PreviousNormalName), Is.True);
            Assert.That(native.HasFile(context.CurrentName), Is.EqualTo(damaged));
            Assert.That(native.HasFile(Quarantine), Is.EqualTo(damaged));
            Assert.That(native.OpenHandles, Is.Zero);
        }

        private sealed class AndroidRepairDouble : IAndroidSavePublicationModes
        {
            internal int Calls { get; private set; }
            public AndroidSavePublicationModes ImplementedModes => AndroidSavePublicationModes.RepairMissing | AndroidSavePublicationModes.RepairOccupied;

            public StorageMutationResult Publish(AndroidSavePublicationExecution execution)
            {
                Calls++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("UnexpectedRepairDispatch", "storage.publish"));
            }
        }

        private sealed class RepairBoundaryDouble : IContextualProgressSaveFilePublication, IContextualProgressSaveRepairCapabilities
        {
            internal Func<ProgressSaveFilePublicationContext, FeatureDiagnostic> Check { get; set; }
            internal int Calls { get; private set; }
            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) =>
                StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicRepairPreservingBackup;
            public StorageGuarantees GetRepairCapabilities(string rootDirectory, string ownerDirectory, bool hasCurrent) =>
                hasCurrent ? StorageGuarantees.AtomicRepairPreservingBackup : StorageGuarantees.AtomicCreate;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                Calls++;
                return StorageMutationResult.NotApplied(Check(context));
            }
        }
    }
}
