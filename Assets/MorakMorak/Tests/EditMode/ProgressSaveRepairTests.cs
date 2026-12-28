using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSaveRecoveryTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveRepairTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;

        [TestCase(false)]
        [TestCase(true)]
        public void RepairPublishesExactBackupBytesAndPreservesEvidence(bool hasDamagedCurrent)
        {
            var test = new Fixture(hasDamagedCurrent);
            var staged = test.Stage();
            var ready = test.Confirm(staged);
            Assert.That(ready.Diagnostic, Is.Null);
            var publication = test.Writer.Publish(ready.Ready);
            var verified = test.Writer.VerifyPublication(publication);
            var final = test.Writer.FinalizePublication(verified);

            Assert.That(final.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(publication.PortResult.ObservedGuarantees, Is.EqualTo(hasDamagedCurrent
                ? StorageGuarantees.AtomicRepairPreservingBackup : StorageGuarantees.AtomicCreate));
            Assert.That(test.QuarantineWrites, Is.EqualTo(hasDamagedCurrent ? 1 : 0));
            CollectionAssert.AreEqual(test.BackupBytes, verified.Current.Value.CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, verified.Previous.Value.CopyBytes());
            if (hasDamagedCurrent)
            {
                CollectionAssert.AreEqual(test.OriginalBytes, verified.Quarantine.Value.CopyBytes());
            }

            Assert.That(test.Test.Port.Stored(test.Quarantine).State.Exists, Is.EqualTo(hasDamagedCurrent));
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.False);
        }

        [TestCase("offer-only", "StorageWriteIntentMismatch")]
        [TestCase("capability", "StorageCapabilityUnavailable")]
        [TestCase("changed-original", "StorageObservationChanged")]
        [TestCase("changed-backup", "StorageObservationChanged")]
        [TestCase("wrong-version", "StorageVersionChanged")]
        [TestCase("wrong-backup-version", "StorageVersionChanged")]
        public void AdmissionRequiresExplicitSelectionAndPinnedStates(string fault, string code)
        {
            var test = new Fixture(true);
            if (fault == "capability")
            {
                test.Test.Port.Capabilities &= ~StorageGuarantees.AtomicRepairPreservingBackup;
            }
            else if (fault == "changed-original")
            {
                test.Test.Port.Put(Current, new byte[] { 33 });
            }
            else if (fault == "changed-backup")
            {
                test.Test.Port.Put(Backup, test.BackupBytes.Append((byte)' ').ToArray());
            }

            var current = test.Test.Port.Stored(Current);
            var backup = test.Test.Port.Stored(Backup);
            int acquisitions = test.Test.Port.Acquisitions;
            var result = test.Prepare(fault == "offer-only" ? test.Offer : test.Selection,
                fault == "wrong-version" ? StorageFileState.Absent : test.OriginalState,
                fault == "wrong-backup-version" ? StorageFileState.Absent : null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Candidate, Is.Null);
            if (fault == "capability")
            {
                Assert.That(result.Diagnostic.Details, Does.Contain(nameof(StorageGuarantees.AtomicRepairPreservingBackup)));
                Assert.That(test.Test.Port.Acquisitions, Is.EqualTo(acquisitions));
            }
            if (fault == "wrong-backup-version") { Assert.That(result.Diagnostic.Field, Is.EqualTo("storage.previousNormal")); }
            Assert.That(test.QuarantineWrites, Is.Zero);
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(test.Test.Port.Stored(test.Quarantine).State.Exists, Is.False);
            Assert.That(test.Test.Port.Stored(Current), Is.SameAs(current));
            Assert.That(test.Test.Port.Stored(Backup), Is.SameAs(backup));
        }

        [TestCase("write", "InjectedQuarantineFailure")]
        [TestCase("bytes", "StorageQuarantineMismatch")]
        [TestCase("flush", "StorageQuarantineFlushUnverified")]
        [TestCase("missing", "StorageQuarantineMismatch")]
        [TestCase("reread", "InjectedQuarantineReadFailure")]
        public void FailedQuarantineBlocksTemporaryAndPreservesOriginals(string fault, string code)
        {
            var test = new Fixture(true);
            test.Test.Port.StageQuarantine = (_, bytes) =>
            {
                if (fault != "missing")
                {
                    test.Test.Port.Put(test.Quarantine, fault == "flush" || fault == "reread" ? bytes : new byte[] { 42 });
                }
                if (fault == "write")
                {
                    return StorageMutationResult.PartiallyApplied(new FeatureDiagnostic("InjectedQuarantineFailure", "storage.quarantine"));
                }
                if (fault == "reread")
                {
                    test.Test.Port.ReadOverride = file => file.Equals(test.Quarantine)
                        ? FeatureValidationResult<StorageFileRead>.Failure(new FeatureDiagnostic(code, "storage.quarantine")) : null;
                }

                return StorageMutationResult.Applied(fault == "flush" ? StorageGuarantees.None : StorageGuarantees.FileFlush);
            };

            var staged = test.Stage();

            Assert.That(staged.Diagnostic.Code, Is.EqualTo(code));
            if (fault == "reread") { Assert.That(staged.QuarantineRead.Error.Code, Is.EqualTo(code)); }
            else { Assert.That(staged.QuarantineRead.Value.State.Exists, Is.EqualTo(fault != "missing")); }
            Assert.That(staged.Verified, Is.Null);
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.False);
            CollectionAssert.AreEqual(test.OriginalBytes, test.Test.Port.Stored(Current).CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, test.Test.Port.Stored(Backup).CopyBytes());
            Assert.That(test.PublishCalls, Is.Zero);
            var quarantine = test.Test.Port.Stored(test.Quarantine);
            test.Test.Port.ReadOverride = null;
            var observed = test.ObserveFresh();
            var recovery = test.Test.Decide(observed);
            if (fault == "missing")
            {
                Assert.That(recovery.Status, Is.EqualTo(Decision.BackupAvailable));
                var selected = test.Test.Recovery.SelectBackup(recovery, recovery.ReadVersion, test.Test.Source, true, EvidenceState.Clear);
                var retry = test.Prepare(selected, test.Test.Port.Stored(Current).State,
                    operation: new StorageOperation(test.Test.Operation.Owner, Guid.NewGuid()));
                Assert.That(retry.Candidate, Is.Not.Null);
                Assert.That(test.Test.Port.ReleaseLease(retry.Candidate.Lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
            }
            else
            {
                Assert.That(recovery.Status, Is.EqualTo(Decision.Held));
                Assert.That(recovery.Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            }
            Assert.That(test.Test.Port.Stored(test.Quarantine), Is.SameAs(quarantine));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
        }

        [TestCase("backup")]
        [TestCase("quarantine")]
        [TestCase("current")]
        [TestCase("temporary")]
        public void ChangedEvidenceBlocksRepairBeforePublication(string role)
        {
            var test = new Fixture(true);
            var staged = test.Stage();
            var changed = role == "backup" ? Backup : role == "current" ? Current
                : role == "temporary" ? test.Temporary : test.Quarantine;
            test.Test.Port.Put(changed, new byte[] { 42 });
            var current = test.Test.Port.Stored(Current);
            var backup = test.Test.Port.Stored(Backup);
            var quarantine = test.Test.Port.Stored(test.Quarantine);
            var temporary = test.Test.Port.Stored(test.Temporary);

            var result = test.Confirm(staged);

            Assert.That(result.Ready, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageVersionChanged"));
            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(test.Test.Port.Stored(Current), Is.SameAs(current));
            Assert.That(test.Test.Port.Stored(Backup), Is.SameAs(backup));
            Assert.That(test.Test.Port.Stored(test.Quarantine), Is.SameAs(quarantine));
            Assert.That(test.Test.Port.Stored(test.Temporary), Is.SameAs(temporary));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            CollectionAssert.AreEqual(new byte[] { 42 }, test.Test.Port.Stored(changed).CopyBytes());
        }

        [TestCase("unknown", "InjectedRepairOutcome")]
        [TestCase("backup", "StoragePublishedBackupMismatch")]
        [TestCase("quarantine", "StorageQuarantineMismatch")]
        public void RepairCannotConfirmUntilBackupAndQuarantineAreObserved(string fault, string code)
        {
            var test = new Fixture(true);
            var ready = test.Confirm(test.Stage());
            Assert.That(ready.Diagnostic, Is.Null);
            if (fault == "unknown")
            {
                test.Test.Port.PublishOverride = (_, _) => StorageMutationResult.OutcomeUnknown(
                    new FeatureDiagnostic("InjectedRepairOutcome", "storage.publish"));
            }

            var publication = test.Writer.Publish(ready.Ready);
            if (fault != "unknown")
            {
                test.Test.Port.Put(fault == "backup" ? Backup : test.Quarantine, new byte[] { 42 });
            }

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(test.Test.Port.Stored(Backup).State.Exists, Is.True);
            Assert.That(test.Test.Port.Stored(test.Quarantine).State.Exists, Is.True);
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            if (fault == "unknown")
            {
                CollectionAssert.AreEqual(test.OriginalBytes, test.Test.Port.Stored(Current).CopyBytes());
                CollectionAssert.AreEqual(test.BackupBytes, test.Test.Port.Stored(test.Temporary).CopyBytes());
            }
        }

        [Test]
        public void PortRejectionRetainsRepairEvidenceForExplicitReview()
        {
            var test = new Fixture(true);
            var ready = test.Confirm(test.Stage());
            test.Test.Port.PublishOverride = (_, _) => StorageMutationResult.NotApplied(
                new FeatureDiagnostic("StorageVersionChanged", "storage.current"));

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(test.Writer.Publish(ready.Ready)));

            Assert.That(final.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.UnresolvedEvidence));
            Assert.That(final.Diagnostic.Code, Is.EqualTo("StorageVersionChanged"));
            Assert.That(final.Cleanup.Diagnostic.Code, Is.EqualTo("StorageRepairEvidenceHeld"));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            CollectionAssert.AreEqual(test.OriginalBytes, test.Test.Port.Stored(Current).CopyBytes());
            CollectionAssert.AreEqual(test.OriginalBytes, test.Test.Port.Stored(test.Quarantine).CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, test.Test.Port.Stored(Backup).CopyBytes());
            CollectionAssert.AreEqual(test.BackupBytes, test.Test.Port.Stored(test.Temporary).CopyBytes());
            var observation = test.ObserveFresh();
            var reconciled = test.Writer.ReconcilePublication(final, observation, test.Test.Source, true);
            Assert.That(reconciled.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(reconciled.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(reconciled.Recovery.Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LostRepairResponsePreservesEvidenceAndBlocksAFreshWriter(bool replacedBeforeResponse)
        {
            var test = new Fixture(true);
            var backup = test.Test.Port.Stored(Backup);
            var ready = test.Confirm(test.Stage()).Ready;
            Assert.That(ready, Is.Not.Null);
            var replace = test.Test.Port.PublishOverride;
            int attempts = 0;
            test.Test.Port.PublishOverride = (lease, request) =>
            {
                attempts++;
                if (replacedBeforeResponse) { replace(lease, request); }
                throw new TimeoutException();
            };

            var published = test.Writer.Publish(ready);
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(published));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo("StoragePublicationUnknown"));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(test.Writer.Publish(ready).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            var current = test.Test.Port.Stored(Current);
            var quarantine = test.Test.Port.Stored(test.Quarantine);
            var temporary = test.Test.Port.Stored(test.Temporary);
            CollectionAssert.AreEqual(replacedBeforeResponse ? test.BackupBytes : test.OriginalBytes, current.CopyBytes());
            CollectionAssert.AreEqual(test.OriginalBytes, quarantine.CopyBytes());
            Assert.That(temporary.State.Exists, Is.EqualTo(!replacedBeforeResponse));
            if (!replacedBeforeResponse) { CollectionAssert.AreEqual(test.BackupBytes, temporary.CopyBytes()); }

            var observation = test.ObserveFresh();
            var reconciled = test.Writer.ReconcilePublication(final, observation, test.Test.Source, true);
            Assert.That(reconciled.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(reconciled.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(reconciled.Recovery.Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            var requestForRetry = new Preparation.Request(observation.Operation, test.Test, StoragePublishMode.Repair,
                test.Selection, current.State, backup.State, test.Candidate);
            int acquisitions = test.Test.Port.Acquisitions;
            var refused = new Preparation(test.Test.Port, new ProgressSaveDocumentWriter())
                .Prepare(requestForRetry, test.Test.Source, true, _ => true, EvidenceState.Clear);
            Assert.That(refused.Candidate, Is.Null);
            Assert.That(refused.Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Test.Port.Acquisitions, Is.EqualTo(acquisitions));
            Assert.That(test.Test.Port.Stored(Current), Is.SameAs(current));
            Assert.That(test.Test.Port.Stored(Backup), Is.SameAs(backup));
            Assert.That(test.Test.Port.Stored(test.Quarantine), Is.SameAs(quarantine));
            Assert.That(test.Test.Port.Stored(test.Temporary), Is.SameAs(temporary));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(test.PublishCalls, Is.EqualTo(replacedBeforeResponse ? 1 : 0));
        }

        internal sealed class Fixture
        {
            internal readonly Scenario Test = new Scenario();
            internal readonly Preparation Writer;
            internal readonly ProgressSaveRecovery.Result Offer;
            internal readonly ProgressSaveRecovery.Result Selection;
            internal readonly StorageFileState OriginalState;
            internal readonly StorageOperation RepairOperation;
            internal readonly StorageFileId Temporary;
            internal readonly StorageFileId Quarantine;
            internal readonly byte[] OriginalBytes;
            internal readonly byte[] BackupBytes;
            internal readonly ProgressSaveEnvelope Candidate;
            internal int QuarantineWrites;
            internal int PublishCalls;

            internal Fixture(bool damaged, bool keepHistory = false)
            {
                Test.Port.Capabilities |= StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicRepairPreservingBackup;
                Candidate = Successor(Running(Test.Source), '3');
                Test.Put(Backup, Candidate);
                BackupBytes = new[] { (byte)' ' }.Concat(Test.Port.Stored(Backup).CopyBytes()).ToArray();
                Test.Port.Put(Backup, BackupBytes);
                if (keepHistory)
                {
                    var backup = Test.Port.Stored(Backup);
                    Test.Port.PublicationEvidence.Add(new StoragePublicationEvidence(backup.State, backup.State, StorageFileState.Absent));
                    Test.Port.ReadHistoryOverride = _ => backup;
                }
                if (damaged)
                {
                    OriginalBytes = new[] { (byte)'{' };
                    Test.Port.Put(Current, OriginalBytes);
                }

                OriginalState = Test.Port.Stored(Current).State;
                Offer = Test.Decide();
                Selection = Test.Recovery.SelectBackup(Offer, Offer.ReadVersion, Test.Source, true, EvidenceState.Clear);
                Assert.That(Selection.Status, Is.EqualTo(Decision.BackupReady));
                Test.Port.AcceptFreshOperation = true;
                RepairOperation = new StorageOperation(Test.Operation.Owner, Guid.NewGuid());
                Temporary = StorageFileId.Temporary(RepairOperation.OperationId);
                Quarantine = StorageFileId.Quarantine(RepairOperation.OperationId);
                Writer = new Preparation(Test.Port, new ProgressSaveDocumentWriter());
                Test.Port.StageQuarantine = (_, bytes) =>
                {
                    QuarantineWrites++;
                    Test.Port.Put(Quarantine, bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Test.Port.StageTemporary = (_, bytes) =>
                {
                    Assert.That(Test.Port.Stored(Quarantine).State.Exists, Is.EqualTo(damaged));
                    Test.Port.Put(Temporary, bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Test.Port.PublishOverride = (_, request) =>
                {
                    PublishCalls++;
                    Assert.That(request.Mode, Is.EqualTo(StoragePublishMode.Repair));
                    Test.Port.Put(Current, Test.Port.Stored(Temporary).CopyBytes());
                    Test.Port.Remove(Temporary);
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
            }

            internal Preparation.Result Prepare(ProgressSaveRecovery.Result selection, StorageFileState expectedCurrent,
                StorageFileState expectedBackup = null, StorageOperation operation = null, ProgressSaveEnvelope candidate = null,
                Func<StorageOperation, bool> active = null) =>
                Writer.Prepare(new Preparation.Request(operation ?? RepairOperation, Test, StoragePublishMode.Repair, selection,
                    expectedCurrent, expectedBackup ?? selection.Observation.Files.Single(file => file.File.Equals(Backup)).Read.State,
                    candidate ?? selection.Candidate ?? Candidate), Test.Source, true,
                    active ?? (ticket => ReferenceEquals(ticket, operation ?? RepairOperation)), EvidenceState.Clear);

            internal ProgressSaveStorageObserver.Observation ObserveFresh()
            {
                var operation = new StorageOperation(Test.Operation.Owner, Guid.NewGuid());
                Test.Port.UseOperation(operation);
                var observer = new ProgressSaveStorageObserver(Test.Port, new ProgressSaveDocumentWriter());
                return observer.Observe(operation, Test.Source, true, (_, _, _) =>
                    FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                        new ProgressSaveStorageObserver.Evidence(Test.Source, Candidate)));
            }

            internal Preparation.StagingResult Stage()
            {
                var result = Prepare(Selection, OriginalState);
                Assert.That(result.Diagnostic, Is.Null);
                return Writer.Stage(result.Candidate);
            }

            internal Preparation.PrepublicationResult Confirm(Preparation.StagingResult staged)
            {
                Assert.That(staged.Diagnostic, Is.Null);
                return Writer.ConfirmForPublication(staged.Verified, _ =>
                    new Preparation.WriteContext(Test, Test.Operation.Owner, Test.Source, true, EvidenceState.Clear));
            }
        }
    }
}
