using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineWriteStagingTests
    {
        [Test]
        public void SettlementOwnsTheSlotAndStagesTheExactSealedReceipt()
        {
            var test = new Fixture();
            var game = test.Game;
            var outcome = game.Save.StageOfflineSettlement(test.Candidate);
            Assert.That(outcome.IsReady, Is.True, outcome.Diagnostic == null ? null : outcome.Diagnostic.Code);
            Assert.That(outcome.TemporaryFile.OperationId, Is.EqualTo(test.Operation.OperationId));
            Assert.That(game.Port.Stored(outcome.TemporaryFile).State.Version, Is.EqualTo(test.Candidate.Version));
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), game.Port.Stored(outcome.TemporaryFile).CopyBytes());
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "regular save").Status, Is.EqualTo(AdmissionStatus.Pending));
            var restore = new SessionProgressRestore(game.Admission, game.Port, new ProgressSaveDocumentWriter());
            Assert.That(restore.Begin(game.Binding, game.Binding.Owner, "restore").Error.Code, Is.EqualTo("StorageAdmissionBusy"));
            Assert.That(game.Save.StageOfflineSettlement(test.Candidate).Diagnostic.Code, Is.EqualTo("StorageAdmissionBusy"));
            Assert.That(game.Port.Releases, Is.EqualTo(test.InitialReleases));

            Assert.That(game.Save.AbandonOfflineWrite(outcome), Is.Null);
            Assert.That(game.Save.AbandonOfflineWrite(outcome).Code, Is.EqualTo("StorageWriteTicketInactive"));
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "blocked by T").Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            Assert.That(game.Port.Stored(outcome.TemporaryFile).State.Exists, Is.True);
            Assert.That(game.Port.Releases, Is.EqualTo(test.InitialReleases + 1));
            test.AssertUnchanged();
        }

        [TestCase("save", "StorageAdmissionBusy")]
        [TestCase("restore", "StorageAdmissionBusy")]
        [TestCase("stale", "StaleOfflineSettlement")]
        [TestCase("old-version", "StorageObservationChanged")]
        [TestCase("capability", "StorageCapabilityUnavailable")]
        [TestCase("validation-budget", "SaveValidationBudgetExceeded")]
        [TestCase("io-budget", "SaveIoBudgetExceeded")]
        public void AdmissionAndBudgetFailuresDoNotCreateATemporary(string fault, string expected)
        {
            var test = new Fixture();
            var game = test.Game;
            var work = new ProgressSaveValidationWork();
            if (fault == "save") { Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "save").Ticket, Is.Not.Null); }
            if (fault == "restore")
            {
                var restore = new SessionProgressRestore(game.Admission, game.Port, new ProgressSaveDocumentWriter());
                Valid(restore.Begin(game.Binding, game.Binding.Owner, "restore"));
            }
            if (fault == "stale") { Assert.That(game.Session.Observe().IsSuccessful, Is.True); }
            if (fault == "old-version") { game.Port.Put(StorageFileId.Current, new byte[] { 3 }); }
            if (fault == "capability") { game.Port.Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush; }
            if (fault == "validation-budget") { work.Visit("ledger", ProgressSaveValidationWork.MaximumVisits); }
            if (fault == "io-budget")
            {
                game.Port.ReadOverride = file =>
                {
                    if (file.Equals(StorageFileId.PreviousNormal))
                    {
                        var budget = game.Port.Operation.Budget;
                        Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
                    }
                    return null;
                };
            }
            var live = game.Session.Current;
            var outcome = game.Save.StageOfflineSettlement(test.Candidate, work);
            Assert.That(outcome.IsReady, Is.False);
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo(expected));
            Assert.That(outcome.TemporaryFile, Is.Null);
            Assert.That(test.Operation, Is.Null);
            Assert.That(game.Session.Current, Is.SameAs(live));
            test.AssertNoPublication(currentChanged: fault == "old-version");
        }

        [TestCase("write", "InjectedWriteFailure")]
        [TestCase("partial", "InjectedPartialWrite")]
        [TestCase("flush", "StorageTemporaryFlushUnverified")]
        [TestCase("reread", "InjectedRereadFailure")]
        [TestCase("current", "StorageVersionChanged")]
        [TestCase("backup", "StorageVersionChanged")]
        [TestCase("temporary", "StorageVersionChanged")]
        [TestCase("head", "StorageWriteTicketInactive")]
        [TestCase("session", "StorageWriteSessionChanged")]
        public void AFailedTemporaryOrChangedPublicationBasisNeverReachesPublish(string fault, string expected)
        {
            var test = new Fixture();
            var game = test.Game;
            var stage = game.Port.StageTemporary;
            SessionReadSnapshot live = game.Session.Current;
            game.Port.StageTemporary = (lease, bytes) =>
            {
                var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                if (fault == "write") { return StorageMutationResult.NotApplied(new FeatureDiagnostic(expected, "storage")); }
                if (fault == "partial")
                {
                    game.Port.Put(temporary, new byte[] { 1 });
                    return StorageMutationResult.PartiallyApplied(new FeatureDiagnostic(expected, "storage"));
                }
                var result = stage(lease, bytes);
                if (fault == "flush") { return StorageMutationResult.Applied(); }

                int temporaryReads = 0;
                game.Port.ReadOverride = file =>
                {
                    if (file.Equals(temporary))
                    {
                        temporaryReads++;
                        if (fault == "reread") { return FeatureValidationResult<StorageFileRead>.Failure(new FeatureDiagnostic(expected, "storage")); }
                        if (fault == "temporary" && temporaryReads == 2) { game.Port.Put(temporary, new byte[] { 2 }); }
                    }
                    if (fault == "current" && file.Equals(StorageFileId.Current)) { game.Port.Put(file, new byte[] { 3 }); }
                    if (fault == "backup" && file.Equals(StorageFileId.PreviousNormal)) { game.Port.Put(file, new byte[] { 4 }); }
                    if (fault == "head" && file.Equals(StorageFileId.Current))
                    {
                        Assert.That(game.Session.Observe().IsSuccessful, Is.True);
                        live = game.Session.Current;
                    }
                    if (fault == "session" && file.Equals(StorageFileId.Current))
                    {
                        var replacement = new Scenario(game.Binding.Source);
                        Valid(game.Admission.Bind(game.Binding.Owner, replacement.Session, replacement.Binding.Source, true, out _));
                    }
                    return null;
                };
                return result;
            };

            var outcome = game.Save.StageOfflineSettlement(test.Candidate);
            Assert.That(outcome.IsReady, Is.False);
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo(expected));
            var refused = game.Save.PublishOfflineWrite(outcome);
            Assert.That(refused.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.NotApplied));
            Assert.That(refused.Diagnostic, Is.SameAs(outcome.Diagnostic));
            Assert.That(refused.ConfirmedReceipt, Is.Null);
            Assert.That(game.Port.Releases, Is.EqualTo(test.InitialReleases + 1));
            Assert.That(game.Port.Stored(outcome.TemporaryFile).State.Exists, Is.EqualTo(fault != "write"));
            if (fault != "write")
            {
                byte[] residual = fault == "partial" ? new byte[] { 1 } : fault == "temporary" ? new byte[] { 2 } : test.Candidate.CopyBytes();
                CollectionAssert.AreEqual(residual, game.Port.Stored(outcome.TemporaryFile).CopyBytes());
            }
            Assert.That(game.Session.Current, Is.SameAs(live));
            test.AssertNoPublication(currentChanged: fault == "current", backupChanged: fault == "backup");
        }

        [Test]
        public void CompactionUsesItsOwnValidatedLedgerWhenStaging()
        {
            var source = Source();
            var game = new Scenario(source);
            var predecessor = OfflineHistoryCompactionTests.Completed(game, source);
            var basis = SessionOfflineQueueTests.Restore(game, source, predecessor);
            var candidate = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis));
            var original = game.Port.Stored(StorageFileId.Current).CopyBytes();
            game.Port.StageTemporary = (lease, bytes) =>
            {
                game.Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            };
            var outcome = game.Save.StageOfflineHistoryCompaction(candidate);
            Assert.That(outcome.IsReady, Is.True, outcome.Diagnostic == null ? null : outcome.Diagnostic.Code);
            CollectionAssert.AreEqual(candidate.CopyBytes(), game.Port.Stored(outcome.TemporaryFile).CopyBytes());
            CollectionAssert.AreEqual(original, game.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(game.Save.AbandonOfflineWrite(outcome), Is.Null);
        }

        private sealed class Fixture
        {
            private readonly SessionOfflineProductionCalculationTests.Fixture _settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            private readonly SessionReadSnapshot _live;
            private readonly byte[] _current;
            private int _publishCalls;
            private int _sessionPublications;

            internal Fixture()
            {
                Candidate = OfflineSettlementWriteTests.Prepare(_settlement);
                _live = Game.Session.Current;
                _current = Game.Port.Stored(StorageFileId.Current).CopyBytes();
                InitialReleases = Game.Port.Releases;
                Game.Session.Published += _ => _sessionPublications++;
                Game.Port.StageTemporary = (lease, bytes) =>
                {
                    Operation = lease.Operation;
                    Game.Port.Put(StorageFileId.Temporary(Operation.OperationId), bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Game.Port.PublishOverride = (_, _) =>
                {
                    _publishCalls++;
                    return StorageMutationResult.Applied();
                };
            }

            internal Scenario Game => _settlement.Game;
            internal OfflineSettlementWriteCandidate Candidate { get; }
            internal int InitialReleases { get; }
            internal StorageOperation Operation { get; private set; }

            internal void AssertUnchanged()
            {
                _settlement.AssertUnchanged(_live);
                AssertNoPublication();
            }

            internal void AssertNoPublication(bool currentChanged = false, bool backupChanged = false)
            {
                Assert.That(_publishCalls, Is.Zero);
                Assert.That(_sessionPublications, Is.Zero);
                Assert.That(Game.Port.CleanupCalls, Is.Zero);
                CollectionAssert.AreEqual(currentChanged ? new byte[] { 3 } : _current, Game.Port.Stored(StorageFileId.Current).CopyBytes());
                var backup = Game.Port.Stored(StorageFileId.PreviousNormal);
                Assert.That(backup.State.Exists, Is.EqualTo(backupChanged));
                if (backupChanged) { CollectionAssert.AreEqual(new byte[] { 4 }, backup.CopyBytes()); }
            }
        }
    }
}
