using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflinePublicationEvidenceVerificationTests
    {
        [TestCase("temporary", "StoragePublishedDirectoryMismatch")]
        [TestCase("rotation-copy", "StoragePublishedDirectoryMismatch")]
        [TestCase("current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase("backup-bytes", "StoragePublishedBackupMismatch")]
        [TestCase("record-removed", "StoragePublishedHistoryMismatch")]
        [TestCase("wrong-old-backup", "StoragePublishedHistoryMismatch")]
        [TestCase("read-failed", "StoragePublicationReadbackFailed")]
        [TestCase("lease-lost", "StorageLeaseNotOwned")]
        public void AChangeDuringTheFinalEvidenceReadPreventsAdoption(string fault, string code)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var game = test.Game;
            var candidate = OfflineSettlementWriteTests.Prepare(test);
            var live = game.Session.Current;
            ConfigureStaging(game);
            int historyReads = 0;
            StorageFileId residual = null;
            game.Port.PublishOverride = (lease, request) =>
            {
                var mutation = Rotate(game, lease, request);
                var sealedCandidate = game.Port.Stored(StorageFileId.Current);
                game.Port.ReadHistoryOverride = row =>
                {
                    if (++historyReads == 2)
                    {
                        switch (fault)
                        {
                            case "temporary": residual = StorageFileId.Temporary(lease.Operation.OperationId); break;
                            case "rotation-copy": residual = request.RotationCopy; break;
                            case "current-bytes": game.Port.Put(StorageFileId.Current, new byte[] { 1 }); break;
                            case "backup-bytes": game.Port.Put(StorageFileId.PreviousNormal, new byte[] { 2 }); break;
                            case "record-removed": game.Port.PublicationEvidence.Clear(); break;
                            case "wrong-old-backup":
                                game.Port.PublicationEvidence[0] = new StoragePublicationEvidence(row.Candidate, row.Current, row.Candidate);
                                break;
                            case "read-failed": throw new IOException();
                            case "lease-lost": game.Port.Fault = "lease-check"; break;
                        }
                        if (residual != null) { game.Port.Put(residual, new byte[] { 3 }); }
                    }
                    return sealedCandidate;
                };
                return StorageMutationResult.Applied(mutation.ObservedGuarantees | StorageGuarantees.DirectorySync);
            };
            game.Port.Capabilities |= StorageGuarantees.DirectorySync;
            var staged = game.Save.StageOfflineSettlement(candidate);
            Assert.That(staged.IsReady, Is.True);
            int releases = game.Port.Releases;

            var outcome = game.Save.PublishOfflineWrite(staged);

            Assert.That(historyReads, Is.EqualTo(2));
            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(outcome.AwaitingAdoption, Is.False);
            Assert.That(outcome.ConfirmedEnvelope, Is.Null);
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(game.Port.CleanupCalls, Is.Zero);
            Assert.That(game.Port.Releases, Is.EqualTo(releases + 1));
            if (residual != null) { Assert.That(game.Port.Stored(residual).State.Exists, Is.True); }
        }

        [TestCase("normal", PublicationStatus.WriteConfirmed, EvidenceState.Clear, null, null)]
        [TestCase("release-failed", PublicationStatus.WriteConfirmed, EvidenceState.UnresolvedEvidence, null, "StorageLeaseReleaseFailed")]
        [TestCase("missing-sync", PublicationStatus.OutcomeUnknown, EvidenceState.PublicationOutcomeUnknown, "StoragePublicationGuaranteeUnverified", null)]
        [TestCase("missing-sync-and-release", PublicationStatus.OutcomeUnknown, EvidenceState.PublicationOutcomeUnknown, "StoragePublicationGuaranteeUnverified", "StorageLeaseReleaseFailed")]
        [TestCase("lost-sync-support", PublicationStatus.NotApplied, EvidenceState.Clear, "StorageCapabilityUnavailable", null)]
        public void DirectorySyncAndLeaseReleaseHaveSeparateOutcomes(string fault, PublicationStatus status,
            EvidenceState evidence, string code, string releaseCode)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var game = test.Game;
            var candidate = OfflineSettlementWriteTests.Prepare(test);
            var original = game.Port.Stored(StorageFileId.Current);
            var live = game.Session.Current;
            ConfigureStaging(game);
            game.Port.Capabilities |= StorageGuarantees.DirectorySync;
            int dispatches = 0;
            int historyReads = 0;
            game.Port.PublishOverride = (lease, request) =>
            {
                dispatches++;
                var mutation = Rotate(game, lease, request);
                game.Port.ReadHistoryOverride = _ =>
                {
                    historyReads++;
                    return game.Port.Stored(StorageFileId.Current);
                };
                return fault == "missing-sync" || fault == "missing-sync-and-release" ? mutation
                    : StorageMutationResult.Applied(mutation.ObservedGuarantees | StorageGuarantees.DirectorySync);
            };
            var staged = game.Save.StageOfflineSettlement(candidate);
            Assert.That(staged.IsReady, Is.True);
            if (releaseCode != null) { game.Port.Fault = "release"; }
            if (fault == "lost-sync-support") { game.Port.Capabilities &= ~StorageGuarantees.DirectorySync; }
            int releases = game.Port.Releases;

            var outcome = game.Save.PublishOfflineWrite(staged);

            bool confirmed = status == PublicationStatus.WriteConfirmed;
            bool dispatched = status != PublicationStatus.NotApplied;
            Assert.That(outcome.Status, Is.EqualTo(status));
            Assert.That(outcome.Diagnostic == null ? null : outcome.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(outcome.ReleaseDiagnostic == null ? null : outcome.ReleaseDiagnostic.Code, Is.EqualTo(releaseCode));
            Assert.That(outcome.Evidence, Is.EqualTo(evidence));
            Assert.That(outcome.AwaitingAdoption, Is.EqualTo(confirmed));
            Assert.That(outcome.ConfirmedVersion, Is.EqualTo(confirmed ? candidate.Version : null));
            Assert.That(dispatches, Is.EqualTo(dispatched ? 1 : 0));
            Assert.That(historyReads, Is.EqualTo(confirmed ? 2 : 0));
            Assert.That(game.Port.Releases, Is.EqualTo(releases + 1));
            Assert.That(game.Port.CleanupCalls, Is.EqualTo(dispatched ? 0 : 1));
            CollectionAssert.AreEqual(dispatched ? candidate.CopyBytes() : original.CopyBytes(),
                game.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal).State.Version, Is.EqualTo(dispatched ? original.State.Version : null));
            Assert.That(game.Session.Current, Is.SameAs(live));
            if (confirmed) { Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.True); }
        }
    }
}
