using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSavePublicationDispatchTests;
using static MorakMorak.Tests.EditMode.ProgressSaveWriteStagingTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRotationVerificationTests
    {
        [TestCase(true, false, false)]
        [TestCase(true, false, true)]
        [TestCase(false, false, false)]
        [TestCase(false, false, true)]
        [TestCase(false, true, false)]
        [TestCase(false, true, true)]
        public void VerifyAndFinalize_ConfirmsBothFilesAndRecordsLeaseReleaseSeparately(bool hasBackup, bool useLink, bool releaseFails)
        {
            var test = new Fixture(nonCanonicalCurrent: true, keepPrevious: hasBackup);
            var port = test.Test.Port;
            var oldCurrent = port.Stored(StorageFileId.Current);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = !useLink };
            var publication = PublishThroughAndroid(test, native);

            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            Assert.That(publication.PortResult.ObservedGuarantees,
                Is.EqualTo(StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.DirectorySync));
            var verification = test.Writer.VerifyPublication(publication);
            Assert.That(verification.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(port.Releases, Is.EqualTo(2));
            CollectionAssert.AreEqual(test.Prepared.CopyBytes(), verification.Current.Value.CopyBytes());
            Assert.That(verification.Current.Value.State.Version, Is.EqualTo(test.Prepared.Publication.Temporary.Version));
            CollectionAssert.AreEqual(oldCurrent.CopyBytes(), verification.Previous.Value.CopyBytes());
            Assert.That(verification.Previous.Value.State.Version, Is.EqualTo(oldCurrent.State.Version));
            Assert.That(verification.Directory.Value.Files, Is.EquivalentTo(new[] { StorageFileId.Current, StorageFileId.PreviousNormal }));
            var expectedCalls = hasBackup ? new[] { "rename", "rename" }
                : useLink ? new[] { "rename", "link", "unlink" } : new[] { "rename", "rename-no-replace" };
            Assert.That(native.SlotChanges, Is.EqualTo(expectedCalls));

            port.Fault = releaseFails ? "release" : null;
            var final = test.Writer.FinalizePublication(verification);

            Assert.That(final.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(final.Diagnostic, Is.Null);
            Assert.That(final.EvidenceState, Is.EqualTo(releaseFails ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear));
            Assert.That(final.ReleaseDiagnostic == null ? null : final.ReleaseDiagnostic.Code,
                Is.EqualTo(releaseFails ? "StorageLeaseReleaseFailed" : null));
            Assert.That(test.Writer.FinalizePublication(verification), Is.SameAs(final));
            Assert.That(port.Releases, Is.EqualTo(3));
            Assert.That(port.CleanupCalls, Is.Zero);
        }

        [TestCase(true, "current-version", "StoragePublishedCurrentMismatch")]
        [TestCase(false, "current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase(true, "backup-version", "StoragePublishedBackupMismatch")]
        [TestCase(false, "backup-bytes", "StoragePublishedBackupMismatch")]
        [TestCase(true, "backup-absent", "StoragePublishedBackupMismatch")]
        [TestCase(false, "rotation-copy", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "temporary", "StoragePublishedDirectoryMismatch")]
        [TestCase(false, "quarantine", "StoragePublishedDirectoryMismatch")]
        [TestCase(true, "lease", "StorageLeaseNotOwned")]
        public void Verify_RotationChangesDuringReadback_HoldsTheOutcome(bool hasBackup, string fault, string code)
        {
            var test = new Fixture(keepPrevious: hasBackup);
            var port = test.Test.Port;
            var publication = PublishThroughAndroid(test, new AndroidProgressSavePublicationTests.FileOperationsDouble());
            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            int currentReads = 0;
            var copy = test.Prepared.Publication.RotationCopy;
            var quarantine = StorageFileId.Quarantine(test.Test.Operation.OperationId);
            var changed = new byte[] { 7 };
            port.ReadOverride = file =>
            {
                if (fault == "backup-bytes" && currentReads == 2 && file.Equals(StorageFileId.PreviousNormal))
                {
                    return ChangedBytes(file);
                }
                if (!file.Equals(StorageFileId.Current) || ++currentReads != 2) { return null; }
                switch (fault)
                {
                    case "current-bytes": return ChangedBytes(file);
                    case "current-version": port.Put(file, changed); break;
                    case "backup-version": port.Put(StorageFileId.PreviousNormal, changed); break;
                    case "backup-absent": port.Remove(StorageFileId.PreviousNormal); break;
                    case "rotation-copy": port.Put(copy, changed); break;
                    case "temporary": port.Put(test.Temporary, changed); break;
                    case "quarantine": port.Put(quarantine, changed); break;
                    case "lease": port.Fault = "lease-check"; break;
                }
                return null;
            };

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(currentReads, Is.EqualTo(2));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(port.Stored(copy).State.Exists, Is.EqualTo(fault == "rotation-copy"));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(fault == "temporary"));
            Assert.That(port.Stored(quarantine).State.Exists, Is.EqualTo(fault == "quarantine"));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            FeatureValidationResult<StorageFileRead> ChangedBytes(StorageFileId file) =>
                FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(changed, port.Stored(file).State.Version));
        }

        [TestCase("copy-write", true, false, 0, "StorageRotationCopyWriteFailed", "StorageRecoveryEvidenceHeld")]
        [TestCase("copy-sync", true, false, 0, "StorageDirectorySyncFailed", "StorageRecoveryEvidenceHeld")]
        [TestCase("before-current", true, false, 0, "StorageVersionChanged", "StorageRecoveryEvidenceHeld")]
        [TestCase("current-response", true, false, 1, "StoragePublicationUnknown", "StorageRecoveryEvidenceHeld")]
        [TestCase("current-sync", false, false, 1, "StorageDirectorySyncFailed", "StorageRecoveryEvidenceHeld")]
        [TestCase("backup-response", true, false, 2, "StoragePublicationUnknown", "StoragePublicationGuaranteeUnverified")]
        [TestCase("backup-response", false, false, 2, "StoragePublicationUnknown", "StoragePublicationGuaranteeUnverified")]
        [TestCase("backup-response", false, true, 2, "StoragePublicationUnknown", "StorageRecoveryEvidenceHeld")]
        [TestCase("unlink", false, true, 3, "StoragePublicationUnknown", "StorageRecoveryEvidenceHeld")]
        [TestCase("backup-sync", true, false, 2, "StorageDirectorySyncFailed", "StoragePublicationGuaranteeUnverified")]
        [TestCase("backup-sync", false, true, 3, "StorageDirectorySyncFailed", "StoragePublicationGuaranteeUnverified")]
        [TestCase("close", true, false, 2, "StoragePublicationCloseFailed", null)]
        [TestCase("close", false, true, 3, "StoragePublicationCloseFailed", null)]
        [TestCase("unrelated-backup", true, false, 2, "StoragePublicationCloseFailed", "StoragePublicationEvidenceMismatch")]
        [TestCase("changed-readback", false, false, 2, "StoragePublicationCloseFailed", "StorageObservationChanged")]
        public void Reobserve_InterruptedRotationPreservesEvidenceAndRequiresTheOriginalSyncedFilePair(
            string fault, bool hasBackup, bool useLink, int nativeCalls, string publicationCode, string recoveryCode)
        {
            var test = new Fixture(nonCanonicalCurrent: true, keepPrevious: hasBackup);
            var port = test.Test.Port;
            var oldCurrent = port.Stored(StorageFileId.Current);
            var oldBackup = port.Stored(StorageFileId.PreviousNormal);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = !useLink };
            native.LoseSlotChangeResult = fault == "current-response";
            native.FailSlotCloseAfterChange = fault == "close" || fault == "unrelated-backup" || fault == "changed-readback";
            native.SlotUnlinkError = fault == "unlink" ? AndroidSaveErrno.Io : 0;
            switch (fault)
            {
                case "copy-sync": native.FailSlotSyncNumber = 3; break;
                case "current-sync": native.FailSlotSyncNumber = 4; break;
                case "backup-sync": native.FailSlotSyncNumber = useLink ? 6 : 5; break;
                case "backup-response": native.BeforeSlotChange = _ => native.LoseSlotChangeResult = native.SlotChanges.Count == 1; break;
            }

            var publication = PublishThroughAndroid(test, native, fault);
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));
            var expectedStatus = nativeCalls == 0 ? Status.NotApplied : Status.OutcomeUnknown;
            Assert.That(final.Status, Is.EqualTo(expectedStatus));
            Assert.That(final.EvidenceState, Is.EqualTo(nativeCalls == 0 ? EvidenceState.UnresolvedEvidence : EvidenceState.PublicationOutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(publicationCode));
            Assert.That(test.Writer.Publish(publication.Request).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            var copy = test.Prepared.Publication.RotationCopy;
            bool copyRemains = nativeCalls < 2 || useLink && (fault == "backup-response" || fault == "unlink");
            CollectionAssert.AreEqual(nativeCalls == 0 ? oldCurrent.CopyBytes() : test.Prepared.CopyBytes(),
                port.Stored(StorageFileId.Current).CopyBytes());
            var expectedBackup = nativeCalls < 2 ? oldBackup : oldCurrent;
            Assert.That(port.Stored(StorageFileId.PreviousNormal).HasSameBytes(expectedBackup), Is.True);
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(nativeCalls == 0));
            Assert.That(port.Stored(copy).State.Exists, Is.EqualTo(copyRemains));
            if (copyRemains)
            {
                var expectedCopy = fault == "copy-write" ? new byte[] { oldCurrent.CopyBytes()[0] } : oldCurrent.CopyBytes();
                CollectionAssert.AreEqual(expectedCopy, port.Stored(copy).CopyBytes());
                if (useLink)
                {
                    Assert.That(native.SameSlotFile("progress.last-good.json", "work.rotation-copy"), Is.True);
                }
            }

            if (fault == "unrelated-backup") { port.Put(StorageFileId.PreviousNormal, oldBackup.CopyBytes()); }
            var currentBeforeRecovery = port.Stored(StorageFileId.Current);
            var backupBeforeRecovery = port.Stored(StorageFileId.PreviousNormal);
            var temporaryBeforeRecovery = port.Stored(test.Temporary);
            var copyBeforeRecovery = port.Stored(copy);
            var operation = new StorageOperation(test.Test.Operation.Owner, Guid.NewGuid());
            port.UseOperation(operation);
            var observer = new ProgressSaveStorageObserver(port, new ProgressSaveDocumentWriter());
            var originalFiles = test.Request.Recovery.Observation.Files;
            var observed = observer.Observe(operation, test.Test.Source, true, (_, state, _) =>
                FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                    new ProgressSaveStorageObserver.Evidence(test.Test.Source, state.Version == test.Prepared.Publication.Temporary.Version
                        ? test.Prepared.Candidate : originalFiles.First(file => file.Read.State.Version == state.Version).Original)));
            if (fault == "changed-readback")
            {
                port.ReadOverride = file => file.Equals(StorageFileId.Current)
                    ? FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(new byte[] { 7 }, currentBeforeRecovery.State.Version))
                    : null;
            }
            var recovered = test.Writer.ReconcilePublication(final, observed, test.Test.Source, true);

            Assert.That(recovered.Status, Is.EqualTo(recoveryCode == null ? Status.WriteConfirmed : expectedStatus));
            Assert.That(recovered.Recovery.Status, Is.EqualTo(recoveryCode == null ? Decision.ReadReady : Decision.Held));
            Assert.That(recovered.Recovery.Diagnostic == null ? null : recovered.Recovery.Diagnostic.Code, Is.EqualTo(recoveryCode));
            if (recoveryCode != null) { Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown")); }
            Assert.That(native.SlotChanges.Count, Is.EqualTo(nativeCalls));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(currentBeforeRecovery));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backupBeforeRecovery));
            Assert.That(port.Stored(test.Temporary), Is.SameAs(temporaryBeforeRecovery));
            Assert.That(port.Stored(copy), Is.SameAs(copyBeforeRecovery));
        }

        private static Preparation.PublicationResult PublishThroughAndroid(Fixture test,
            AndroidProgressSavePublicationTests.FileOperationsDouble native, string fault = null)
        {
            var template = AndroidProgressSavePublicationTests.Context();
            var adapter = new AndroidProgressSavePublication(native);
            var port = test.Test.Port;
            port.Capabilities |= StorageGuarantees.DirectorySync;
            var ready = Ready(test);
            port.PublishOverride = (lease, request) =>
            {
                const string Copy = "work.rotation-copy";
                var oldCurrent = port.Stored(StorageFileId.Current);
                var sealedCandidate = port.Stored(test.Temporary);
                native.PutFile(template.CurrentName);
                var contents = new Dictionary<ulong, byte[]>
                {
                    [native.SlotFileIdentity(template.CurrentName)] = oldCurrent.CopyBytes(),
                    [native.SlotFileIdentity(template.TemporaryName)] = sealedCandidate.CopyBytes()
                };
                if (request.PreviousNormal.Exists)
                {
                    native.PutFile(template.PreviousNormalName);
                    contents.Add(native.SlotFileIdentity(template.PreviousNormalName), port.Stored(StorageFileId.PreviousNormal).CopyBytes());
                }
                var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, lease.Operation, request,
                    template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null,
                    confirmationEntries: 18, checkBeforeMutation: () => port.CheckLease(lease),
                    rotationCopyName: Copy, prepareRotationCopy: () =>
                    {
                        native.PutFile(Copy);
                        if (fault == "copy-write")
                        {
                            contents.Add(native.SlotFileIdentity(Copy), new[] { oldCurrent.CopyBytes()[0] });
                            return FeatureValidationResult<StorageFileState>.Failure(new FeatureDiagnostic("StorageRotationCopyWriteFailed", "storage.rotationCopy"));
                        }
                        contents.Add(native.SlotFileIdentity(Copy), oldCurrent.CopyBytes());
                        return FeatureValidationResult<StorageFileState>.Success(oldCurrent.State);
                    }, checkRotationCurrent: afterReplacement => fault == "before-current" && !afterReplacement
                        ? new FeatureDiagnostic("StorageVersionChanged", "storage.current") : null, checkRotationBackup: _ => null);
                var result = adapter.Publish(context);
                ProjectFile(context.CurrentName, StorageFileId.Current);
                ProjectFile(context.PreviousNormalName, StorageFileId.PreviousNormal);
                ProjectFile(context.TemporaryName, test.Temporary);
                ProjectFile(context.RotationCopyName, request.RotationCopy);
                return result;

                void ProjectFile(string name, StorageFileId file)
                {
                    if (native.HasFile(name)) { port.Put(file, contents[native.SlotFileIdentity(name)]); }
                    else { port.Remove(file); }
                }
            };
            return test.Writer.Publish(ready);
        }
    }
}
