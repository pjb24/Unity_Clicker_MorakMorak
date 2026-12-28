using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;
using Writer = MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineBackupRecoveryTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void VerifiedSuccessorRestoresItsCursorAndRepairsOnlyOnExplicitWrite(bool damaged)
        {
            var test = new Fixture(damaged);
            var selection = Valid(test.Restore.SelectOfflineSuccessor(test.SelectBackup(), test.Confirmed));
            Assert.That(selection.Status, Is.EqualTo(Decision.SuccessorReady));
            Assert.That(selection.Candidate.Payload.Time.HeadConsumed, Is.EqualTo(ExactValue.One));

            var oldCurrent = test.Port.Stored(StorageFileId.Current);
            var oldBackup = test.Port.Stored(StorageFileId.PreviousNormal);
            var applied = Valid(test.Restore.Apply(test.Preparation));
            Assert.That(applied.Snapshot.Gameplay.State.Balance, Is.EqualTo(test.Confirmed.ConfirmedEnvelope.Payload.State.Balance));
            Assert.That(applied.Basis.Candidate.Payload.Ledger.GenerationId, Is.EqualTo(test.Confirmed.ConfirmedReceipt.GenerationId));
            Assert.That(applied.Basis.Candidate.Payload.Ledger.Intervals.Single().Consumed, Is.EqualTo(test.Confirmed.ConfirmedReceipt.Span.To));
            Assert.That(applied.Basis.Candidate.Payload.Time.Pending.Single().Receipt,
                Is.EqualTo(test.Confirmed.ConfirmedEnvelope.Payload.Time.Pending.Single().Receipt));
            Assert.That(applied.Basis.WriteBlock.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
            Assert.That(test.Port.Stored(StorageFileId.Current).State.Version, Is.EqualTo(oldCurrent.State.Version));
            if (damaged) { CollectionAssert.AreEqual(oldCurrent.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes()); }
            CollectionAssert.AreEqual(oldBackup.CopyBytes(), test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            Assert.That(test.PublishCalls, Is.EqualTo(1));

            var repair = test.Repair(selection);
            Assert.That(repair.Status, Is.EqualTo(Writer.PublicationStatus.WriteConfirmed));
            CollectionAssert.AreEqual(test.Write.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(oldBackup.CopyBytes(), test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            var quarantine = StorageFileId.Quarantine(repair.Operation.OperationId);
            Assert.That(test.Port.Stored(quarantine).State.Exists, Is.EqualTo(damaged));
            if (damaged) { CollectionAssert.AreEqual(oldCurrent.CopyBytes(), test.Port.Stored(quarantine).CopyBytes()); }
            Assert.That(test.Fresh.Session.Current, Is.SameAs(applied.Snapshot));
            if (!damaged)
            {
                var read = test.Read();
                Valid(test.Restore.Apply(test.Preparation));
                var save = new SessionProgressSave(test.Fresh.Admission, test.Port, test.Codec);
                var stamp = test.Fresh.Session.Current.Gameplay.State.Stamp;
                var eligibility = save.EvaluateOfflineInterval(test.Fresh.Binding, stamp, read, 1, test.Fresh.Policy);
                var allocation = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(eligibility)));
                Assert.That(save.PrepareOfflineHead(test.Fresh.Binding, stamp, allocation, ExactValue.Zero, ExactValue.One).IsValid, Is.False);
                var resumed = Valid(save.PrepareOfflineHead(test.Fresh.Binding, stamp, allocation, ExactValue.One, ExactValue.One));
                Assert.That(resumed.Span.From, Is.EqualTo(ExactValue.One));
            }
        }

        [TestCase("missing-proof", "OfflineSuccessorUnverified")]
        [TestCase("fork", "InconsistentSaveHistory")]
        [TestCase("backup-version", "InconsistentSaveHistory")]
        [TestCase("changed-after-selection", "StorageObservationChanged")]
        public void UnprovenSuccessorLeavesFilesAndLiveStateUntouched(string fault, string code)
        {
            var test = new Fixture(damaged: true, fork: fault == "fork");
            var oldLive = test.Fresh.Session.Current;
            if (fault == "backup-version")
            {
                test.Port.Put(StorageFileId.PreviousNormal, test.BackupBytes.Append((byte)' ').ToArray());
            }
            var selection = test.SelectBackup();
            if (fault == "changed-after-selection") { test.Port.Put(StorageFileId.Current, new byte[] { 3 }); }
            var current = test.Port.Stored(StorageFileId.Current);
            var backup = test.Port.Stored(StorageFileId.PreviousNormal);
            var outcome = test.Restore.SelectOfflineSuccessor(selection, fault == "missing-proof" ? null : test.Confirmed);

            Assert.That(outcome.Error.Code, Is.EqualTo(code));
            Assert.That(selection.Basis, Is.Null);
            Assert.That(test.Fresh.Session.Current, Is.SameAs(oldLive));
            Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void ReobservingASyncedSuccessorRepairWithoutItsPublicationRecordKeepsWritesHeld()
        {
            var test = new Fixture(damaged: false);
            var selection = Valid(test.Restore.SelectOfflineSuccessor(test.SelectBackup(), test.Confirmed));
            Assert.That(test.Restore.Cancel(test.Preparation), Is.Null);
            var live = test.Fresh.Session.Current;
            var final = test.Repair(selection, loseResponseAfterSync: true);
            Assert.That(final.Status, Is.EqualTo(Writer.PublicationStatus.OutcomeUnknown));

            var operation = new StorageOperation(test.Fresh.Binding.Owner, Guid.NewGuid());
            var source = test.Fresh.Binding.Source;
            var backup = selection.Observation.Files.Single(file => file.File.Equals(StorageFileId.PreviousNormal));
            var observed = new ProgressSaveStorageObserver(test.Port, test.Codec).Observe(operation, source, true,
                (file, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                    new ProgressSaveStorageObserver.Evidence(source, file.Equals(StorageFileId.Current) ? selection.Candidate : backup.Original)));
            Assert.That(observed.IsStable, Is.True);

            var writer = new Writer(test.Port, test.Codec);
            var recovered = writer.ReconcilePublication(final, observed, source, true);

            Assert.That(recovered.Status, Is.EqualTo(Writer.PublicationStatus.OutcomeUnknown));
            Assert.That(recovered.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(recovered.Recovery.WriteBlock.Code, Is.EqualTo("StoragePublishedHistoryMismatch"));
            Assert.That(recovered.Recovery.Candidate, Is.Null);
            Assert.That(test.Fresh.Session.Current, Is.SameAs(live));
            Assert.That(test.PublishCalls, Is.EqualTo(2));
            Assert.That(test.Port.CleanupCalls, Is.Zero);
            CollectionAssert.AreEqual(test.Write.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [Test]
        public void CopyingAnOlderBackupToMissingCurrentDoesNotAuthorizeSettlementOrNormalWrite()
        {
            var test = new Fixture(damaged: false);
            test.SelectBackup();
            var selected = test.Preparation.Basis;
            Assert.That(test.Restore.Cancel(test.Preparation), Is.Null);
            Assert.That(test.Repair(selected).Status, Is.EqualTo(Writer.PublicationStatus.WriteConfirmed));

            var read = test.Read();
            Assert.That(read.Status, Is.EqualTo(Decision.ReadReady));
            Assert.That(read.WriteBlock.Code, Is.EqualTo("OfflineBackupLineageUnresolved"));
            Valid(test.Restore.Apply(test.Preparation));
            var save = new SessionProgressSave(test.Fresh.Admission, test.Port, test.Codec);
            var stamp = test.Fresh.Session.Current.Gameplay.State.Stamp;
            var eligibility = save.EvaluateOfflineInterval(test.Fresh.Binding, stamp, read, 1, test.Fresh.Policy);
            Assert.That(eligibility.Diagnostic.Code, Is.EqualTo("OfflineBackupLineageUnresolved"));
            var request = test.Fresh.Admission.Request(test.Fresh.Binding, ProgressSaveAdmission.OperationKind.Save, "normal write");
            Assert.That(save.Seal(request.Ticket, StoragePublishMode.Rotate, read).Error.Code, Is.EqualTo("OfflineBackupLineageUnresolved"));
            CollectionAssert.AreEqual(test.BackupBytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        private sealed class Fixture
        {
            private readonly Scenario _original;
            private readonly ProgressSaveEnvelope _backup;
            internal Fixture(bool damaged, bool fork = false)
            {
                var calculation = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
                _original = calculation.Game;
                Port.AcceptFreshOperation = true;
                Write = OfflineSettlementWriteTests.Prepare(calculation);
                ConfigureStaging(_original);
                Port.PublishOverride = (lease, request) => { PublishCalls++; return Rotate(_original, lease, request); };
                Confirmed = _original.Save.PublishOfflineWrite(_original.Save.StageOfflineSettlement(Write));
                Assert.That(Confirmed.Status, Is.EqualTo(Writer.PublicationStatus.WriteConfirmed));
                var parent = Write.Queue.Boundary.Basis.File.Original;
                _backup = fork ? ProgressSaveRecoveryTests.Successor(parent, '9') : parent;
                BackupBytes = Valid(Codec.Encode(_backup));
                // Model the older on-disk snapshot while retaining the confirmed successor in memory.
                Port.PublicationEvidence.Clear();
                Port.Put(StorageFileId.PreviousNormal, BackupBytes);
                if (damaged) { Port.Put(StorageFileId.Current, new byte[] { (byte)'{' }); }
                else { Port.Remove(StorageFileId.Current); }
                Fresh = new Scenario(_original.Binding.Source, policy: _original.Policy);
                Restore = new SessionProgressRestore(Fresh.Admission, Port, Codec);
            }

            internal ProgressSaveStorageObservationTests.PortDouble Port => _original.Port;
            internal ProgressSaveDocumentWriter Codec { get; } = new ProgressSaveDocumentWriter();
            internal Scenario Fresh { get; }
            internal SessionProgressRestore Restore { get; }
            internal SessionProgressRestore.Preparation Preparation { get; private set; }
            internal OfflineSettlementWriteCandidate Write { get; }
            internal SessionProgressSave.OfflinePublicationOutcome Confirmed { get; }
            internal byte[] BackupBytes { get; }
            internal int PublishCalls { get; private set; }

            internal Result Read()
            {
                Preparation = Valid(Restore.Begin(Fresh.Binding, Fresh.Binding.Owner, "recover progress"));
                return Valid(Restore.Read(Preparation, (_, state, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                    new ProgressSaveStorageObserver.Evidence(Fresh.Binding.Source,
                        state.Version == Confirmed.ConfirmedVersion ? Confirmed.ConfirmedEnvelope : _backup))));
            }

            internal SessionProgressRestore.Preparation SelectBackup()
            {
                var read = Read();
                Valid(Restore.SelectBackup(Preparation, read.ReadVersion));
                return Preparation;
            }

            internal Writer.FinalizationResult Repair(Result selection, bool loseResponseAfterSync = false)
            {
                var operation = new StorageOperation(Fresh.Binding.Owner, Guid.NewGuid());
                Port.Capabilities |= StorageGuarantees.AtomicRepairPreservingBackup | StorageGuarantees.AtomicCreate;
                if (loseResponseAfterSync) { Port.Capabilities |= StorageGuarantees.DirectorySync; }
                Port.StageQuarantine = (lease, bytes) =>
                {
                    Port.Put(StorageFileId.Quarantine(lease.Operation.OperationId), bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Port.PublishOverride = (lease, request) =>
                {
                    PublishCalls++;
                    Assert.That(request.Mode, Is.EqualTo(StoragePublishMode.Repair));
                    var temp = StorageFileId.Temporary(lease.Operation.OperationId);
                    Port.Put(StorageFileId.Current, Port.Stored(temp).CopyBytes());
                    Port.Remove(temp);
                    return loseResponseAfterSync
                        ? StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StoragePublicationCloseFailed", "storage.publish"), StorageGuarantees.DirectorySync)
                        : StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
                var writer = new Writer(Port, Codec);
                var request = new Writer.Request(operation, this, StoragePublishMode.Repair, selection,
                    selection.Observation.Files.Single(file => file.File.Equals(StorageFileId.Current)).Read.State,
                    selection.Observation.Files.Single(file => file.File.Equals(StorageFileId.PreviousNormal)).Read.State, selection.Candidate);
                var prepared = writer.Prepare(request, Fresh.Binding.Source, true, _ => true, EvidenceState.Clear);
                Assert.That(prepared.Diagnostic, Is.Null);
                var staged = writer.Stage(prepared.Candidate);
                Assert.That(staged.Diagnostic, Is.Null);
                var ready = writer.ConfirmForPublication(staged.Verified, _ => new Writer.WriteContext(this, Fresh.Binding.Owner,
                    Fresh.Binding.Source, true, EvidenceState.Clear));
                return writer.FinalizePublication(writer.VerifyPublication(writer.Publish(ready.Ready)));
            }
        }
    }
}
