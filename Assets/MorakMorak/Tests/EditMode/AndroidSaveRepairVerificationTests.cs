using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using Fixture = MorakMorak.Tests.EditMode.ProgressSaveRepairTests.Fixture;
using NativeFiles = MorakMorak.Tests.EditMode.AndroidProgressSavePublicationTests.FileOperationsDouble;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRepairVerificationTests
    {
        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, false, false)]
        [TestCase(true, false, true)]
        public void VerifyAndFinalize_ConfirmsFilesAndRecordsLeaseReleaseSeparately(bool damaged, bool useLink, bool releaseFails)
        {
            var test = new Fixture(damaged, keepHistory: true);
            var port = test.Test.Port;
            var native = new NativeFiles { HasRenameNoReplace = !useLink };
            var publication = PublishThroughAndroid(test, native);
            int releases = port.Releases;

            var verification = test.Writer.VerifyPublication(publication);

            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            Assert.That(verification.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(port.Releases, Is.EqualTo(releases));
            Assert.That(native.SlotChanges, Is.EqualTo(damaged ? new[] { "rename" }
                : useLink ? new[] { "link", "unlink" } : new[] { "rename-no-replace" }));
            CollectionAssert.AreEqual(test.BackupBytes, verification.Current.Value.CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, verification.Previous.Value.CopyBytes());
            Assert.That(verification.Current.Value.State.Version, Is.EqualTo(publication.Request.Publication.Temporary.Version));
            Assert.That(verification.Previous.Value.State.Version, Is.EqualTo(publication.Request.Publication.PreviousNormal.Version));
            if (damaged)
            {
                CollectionAssert.AreEqual(test.OriginalBytes, verification.Quarantine.Value.CopyBytes());
                Assert.That(verification.Quarantine.Value.State.Version, Is.EqualTo(test.OriginalState.Version));
            }
            else
            {
                Assert.That(verification.Quarantine, Is.Null);
            }
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(damaged));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(verification.Directory.Value.PublicationEvidence.Count, Is.EqualTo(1));

            port.Fault = releaseFails ? "release" : null;
            var final = test.Writer.FinalizePublication(verification);

            Assert.That(final.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(final.Diagnostic, Is.Null);
            Assert.That(final.EvidenceState, Is.EqualTo(releaseFails ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear));
            Assert.That(final.ReleaseDiagnostic == null ? null : final.ReleaseDiagnostic.Code,
                Is.EqualTo(releaseFails ? "StorageLeaseReleaseFailed" : null));
            Assert.That(test.Writer.FinalizePublication(verification), Is.SameAs(final));
            Assert.That(port.Releases, Is.EqualTo(releases + 1));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(damaged));
        }

        [TestCase(false, "current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase(true, "backup-bytes", "StoragePublishedBackupMismatch")]
        [TestCase(true, "quarantine-bytes", "StorageQuarantineMismatch")]
        [TestCase(true, "quarantine-missing", "StorageQuarantineMismatch")]
        [TestCase(false, "unexpected-quarantine", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "foreign-quarantine", "StoragePublishedDirectoryMismatch")]
        [TestCase(false, "temporary", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "temporary-during-history", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "rotation-copy", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "history-missing", "StoragePublishedHistoryMismatch")]
        [TestCase(false, "history-added", "StoragePublishedHistoryMismatch")]
        [TestCase(true, "history-version", "StoragePublishedHistoryMismatch")]
        [TestCase(false, "history-bytes", "StoragePublishedHistoryMismatch")]
        [TestCase(true, "history-read-failed", "StoragePublicationReadbackFailed")]
        [TestCase(true, "lease", "StorageLeaseNotOwned")]
        public void Verify_LateChangesPreventConfirmationAndPreserveTheObservedFiles(bool damaged, string fault, string code)
        {
            var test = new Fixture(damaged, keepHistory: fault != "history-added");
            var port = test.Test.Port;
            var publication = PublishThroughAndroid(test, new NativeFiles());
            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            int currentReads = 0;
            var foreignQuarantine = StorageFileId.Quarantine(Guid.NewGuid());
            var rotationCopy = StorageFileId.RotationCopy(test.RepairOperation.OperationId);
            var changed = new byte[] { 42 };
            port.ReadOverride = file =>
            {
                if (file.Equals(StorageFileId.Current) && ++currentReads == 2)
                {
                    switch (fault)
                    {
                        case "current-bytes": return DifferentBytes(file);
                        case "quarantine-missing": port.Remove(test.Quarantine); break;
                        case "unexpected-quarantine": port.Put(test.Quarantine, changed); break;
                        case "foreign-quarantine": port.Put(foreignQuarantine, changed); break;
                        case "temporary": port.Put(test.Temporary, changed); break;
                        case "rotation-copy": port.Put(rotationCopy, changed); break;
                        case "history-missing": port.PublicationEvidence.Clear(); break;
                        case "history-added":
                            var backup = port.Stored(StorageFileId.PreviousNormal).State;
                            port.PublicationEvidence.Add(new StoragePublicationEvidence(backup, backup, StorageFileState.Absent));
                            break;
                        case "history-version": port.ReadHistoryOverride = _ => StorageFileRead.Absent; break;
                        case "history-bytes": port.ReadHistoryOverride = record => StorageFileRead.Present(changed, record.Candidate.Version); break;
                        case "history-read-failed": port.ReadHistoryOverride = _ => throw new IOException(); break;
                        case "temporary-during-history":
                            port.ReadHistoryOverride = _ =>
                            {
                                port.Put(test.Temporary, changed);
                                return port.Stored(StorageFileId.PreviousNormal);
                            };
                            break;
                        case "lease": port.Fault = "lease-check"; break;
                    }
                }
                if (currentReads == 2 && ((fault == "backup-bytes" && file.Equals(StorageFileId.PreviousNormal))
                    || (fault == "quarantine-bytes" && file.Equals(test.Quarantine))))
                {
                    return DifferentBytes(file);
                }
                return null;
            };

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(currentReads, Is.EqualTo(2));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(final.Cleanup, Is.Null);
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(damaged && fault != "quarantine-missing" || fault == "unexpected-quarantine"));
            Assert.That(port.Stored(foreignQuarantine).State.Exists, Is.EqualTo(fault == "foreign-quarantine"));
            Assert.That(port.Stored(rotationCopy).State.Exists, Is.EqualTo(fault == "rotation-copy"));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(fault == "temporary" || fault == "temporary-during-history"));
            Assert.That(test.Prepare(test.Selection, test.OriginalState).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            FeatureValidationResult<StorageFileRead> DifferentBytes(StorageFileId file) =>
                FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(changed, port.Stored(file).State.Version));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Verify_SyncCapabilityRequiresAnObservedDirectorySyncBeforeW6(bool damaged)
        {
            var test = new Fixture(damaged);
            var publication = PublishThroughAndroid(test, new NativeFiles(), omitSync: true);
            var port = test.Test.Port;
            int reads = port.Reads;

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo("StoragePublicationGuaranteeUnverified"));
            Assert.That(final.Verification.Current, Is.Null);
            Assert.That(port.Reads, Is.EqualTo(reads));
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(damaged));
            Assert.That(port.CleanupCalls, Is.Zero);
        }

        internal static Preparation.PublicationResult PublishThroughAndroid(Fixture test, NativeFiles native, bool omitSync = false)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var port = test.Test.Port;
            port.Capabilities |= StorageGuarantees.DirectorySync;
            var ready = test.Confirm(test.Stage()).Ready;
            Assert.That(ready, Is.Not.Null);
            port.PublishOverride = (lease, request) =>
            {
                const string Quarantine = "progress.repair.quarantine";
                bool damaged = request.Current.Exists;
                native.PutFile(template.PreviousNormalName);
                if (damaged)
                {
                    native.PutFile(template.CurrentName);
                    native.PutFile(Quarantine);
                }

                ulong backup = native.SlotFileIdentity(template.PreviousNormalName);
                ulong quarantine = damaged ? native.SlotFileIdentity(Quarantine) : 0;
                ulong temporary = native.SlotFileIdentity(template.TemporaryName);
                var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, lease.Operation, request,
                    template.CurrentName, template.PreviousNormalName, template.TemporaryName, damaged ? Quarantine : null,
                    confirmationEntries: damaged ? 20 : 16, checkBeforeMutation: () => port.CheckLease(lease));
                var result = new AndroidProgressSavePublication(native).Publish(context);
                if (native.HasFile(context.CurrentName) && native.SlotFileIdentity(context.CurrentName) == temporary)
                {
                    port.Put(StorageFileId.Current, port.Stored(test.Temporary).CopyBytes());
                }
                if (!native.HasFile(context.TemporaryName)) { port.Remove(test.Temporary); }
                if (result.Status != StorageMutationStatus.Applied) { return result; }

                Assert.That(native.SlotFileIdentity(context.CurrentName), Is.EqualTo(temporary));
                Assert.That(native.SlotFileIdentity(context.PreviousNormalName), Is.EqualTo(backup));
                Assert.That(native.HasFile(Quarantine), Is.EqualTo(damaged));
                if (damaged) { Assert.That(native.SlotFileIdentity(Quarantine), Is.EqualTo(quarantine)); }
                Assert.That(native.HasFile(context.TemporaryName), Is.False);
                return omitSync ? StorageMutationResult.Applied(request.RequiredPublicationGuarantee) : result;
            };
            return test.Writer.Publish(ready);
        }

    }
}
