using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.AndroidSaveRepairVerificationTests;
using Fixture = MorakMorak.Tests.EditMode.ProgressSaveRepairTests.Fixture;
using NativeFiles = MorakMorak.Tests.EditMode.AndroidProgressSavePublicationTests.FileOperationsDouble;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveRepairReconciliationTests
    {
        [Test]
        public void Observe_AfterPartialQuarantineWriteHoldsWithoutASecondPublicationAttempt()
        {
            var test = new Fixture(damaged: true);
            var port = test.Test.Port;
            var current = port.Stored(StorageFileId.Current);
            var backup = port.Stored(StorageFileId.PreviousNormal);
            var partial = new byte[] { (byte)'[' };
            port.StageQuarantine = (_, _) =>
            {
                port.Put(test.Quarantine, partial);
                return StorageMutationResult.PartiallyApplied(new FeatureDiagnostic("InjectedQuarantineWrite", "storage.quarantine"));
            };

            var staging = test.Stage();
            var observed = test.ObserveFresh();
            var recovery = test.Test.Decide(observed);

            Assert.That(staging.Diagnostic.Code, Is.EqualTo("InjectedQuarantineWrite"));
            Assert.That(staging.Verified, Is.Null);
            Assert.That(recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(recovery.WriteBlock, Is.Not.Null);
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            CollectionAssert.AreEqual(partial, port.Stored(test.Quarantine).CopyBytes());
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(port.CleanupCalls, Is.Zero);
        }

        [TestCase(true, false, "pre-sync", "StorageDirectorySyncFailed", false, true, "StorageRecoveryEvidenceHeld")]
        [TestCase(true, false, "rename-response", "StoragePublicationUnknown", true, false, "StorageRecoveryEvidenceHeld")]
        [TestCase(true, false, "last-sync", "StorageDirectorySyncFailed", true, false, "StorageRecoveryEvidenceHeld")]
        [TestCase(true, false, "quarantine-missing", "StorageDirectorySyncFailed", true, false, "StorageQuarantineMismatch")]
        [TestCase(false, false, "rename-response", "StoragePublicationUnknown", true, false, "StoragePublicationGuaranteeUnverified")]
        [TestCase(false, true, "link-response", "StoragePublicationUnknown", true, true, "StorageRecoveryEvidenceHeld")]
        [TestCase(false, true, "link-sync", "StorageDirectorySyncFailed", true, true, "StorageRecoveryEvidenceHeld")]
        [TestCase(false, true, "unlink", "StoragePublicationUnknown", true, true, "StorageRecoveryEvidenceHeld")]
        [TestCase(false, true, "last-sync", "StorageDirectorySyncFailed", true, false, "StoragePublicationGuaranteeUnverified")]
        [TestCase(false, false, "close", "StoragePublicationCloseFailed", true, false, "OfflineBackupLineageUnresolved")]
        [TestCase(false, false, "backup-changed", "StoragePublicationCloseFailed", true, false, "StoragePublicationEvidenceMismatch")]
        [TestCase(false, true, "history-missing", "StoragePublicationCloseFailed", true, false, "StoragePublishedHistoryMismatch")]
        public void Reobserve_InterruptedRepairPreservesFilesAndKeepsWritesBlocked(bool damaged, bool useLink, string fault, string publicationCode,
            bool replaced, bool temporaryRemains, string recoveryCode)
        {
            var test = new Fixture(damaged, keepHistory: fault != "backup-changed");
            var port = test.Test.Port;
            var backup = port.Stored(StorageFileId.PreviousNormal);
            var native = new NativeFiles
            {
                HasRenameNoReplace = !useLink,
                LoseSlotChangeResult = fault == "rename-response" || fault == "link-response",
                SlotUnlinkError = fault == "unlink" ? AndroidSaveErrno.Io : 0,
                FailSlotCloseAfterChange = fault == "close" || fault == "history-missing" || fault == "backup-changed"
            };
            switch (fault)
            {
                case "pre-sync": native.FailSlotSyncNumber = 2; break;
                case "link-sync": native.FailSlotSyncNumber = 3; break;
                case "last-sync":
                case "quarantine-missing": native.FailSlotSyncNumber = useLink ? 4 : 3; break;
            }

            var publication = PublishThroughAndroid(test, native);
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            var expected = fault == "pre-sync" ? Status.NotApplied : Status.OutcomeUnknown;
            Assert.That(final.Status, Is.EqualTo(expected));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(publicationCode));
            Assert.That(final.EvidenceState, Is.EqualTo(replaced ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.UnresolvedEvidence));
            Assert.That(test.Writer.Publish(publication.Request).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            CollectionAssert.AreEqual(replaced ? test.BackupBytes : test.OriginalBytes, port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(temporaryRemains));
            Assert.That(port.Stored(test.Quarantine).State.Exists, Is.EqualTo(damaged));
            if (damaged) { CollectionAssert.AreEqual(test.OriginalBytes, port.Stored(test.Quarantine).CopyBytes()); }
            if (useLink && temporaryRemains)
            {
                var names = AndroidProgressSavePublicationTests.Context();
                Assert.That(native.SameSlotFile(names.CurrentName, names.TemporaryName), Is.True);
            }

            if (fault == "quarantine-missing") { port.Remove(test.Quarantine); }
            if (fault == "history-missing") { port.PublicationEvidence.Clear(); }
            if (fault == "backup-changed")
            {
                port.Put(StorageFileId.PreviousNormal, test.BackupBytes.Append((byte)' ').ToArray());
            }
            var observedBackup = port.Stored(StorageFileId.PreviousNormal);
            var current = port.Stored(StorageFileId.Current);
            var temporary = port.Stored(test.Temporary);
            var quarantine = port.Stored(test.Quarantine);
            int changes = native.SlotChanges.Count;
            var observation = test.ObserveFresh();
            var reconciled = test.Writer.ReconcilePublication(final, observation, test.Test.Source, true);

            Assert.That(reconciled.Status, Is.EqualTo(expected));
            Assert.That(reconciled.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(reconciled.Recovery.WriteBlock.Code, Is.EqualTo(recoveryCode));
            Assert.That(reconciled.Recovery.Candidate, Is.Null);
            Assert.That(test.Prepare(test.Selection, test.OriginalState).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(observedBackup));
            Assert.That(port.Stored(test.Temporary), Is.SameAs(temporary));
            Assert.That(port.Stored(test.Quarantine), Is.SameAs(quarantine));
            Assert.That(port.PublicationEvidence.Count, Is.EqualTo(fault == "history-missing" || fault == "backup-changed" ? 0 : 1));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(native.SlotChanges.Count, Is.EqualTo(changes));
        }
    }
}
