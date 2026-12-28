using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionProgressSaveTests
    {
        [Test]
        public void CreatesAndRotatesUsingVerifiedVersionsAndOneGenerationPerSave()
        {
            var test = new Fixture();
            var first = test.Start();
            var creation = test.Service.Execute(test.Seal(first, StoragePublishMode.Create));
            Assert.That(creation.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(test.Service.TryAdopt(creation), Is.True);
            Assert.That(test.Service.TryAdopt(creation), Is.False);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.False);

            var original = creation.Finalization.Verification;
            Success(test.Session.Tap(test.Session.Current.Gameplay.State.Stamp, 1));
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.True);
            var next = test.Start();
            var rotation = test.Service.Execute(test.Seal(next, StoragePublishMode.Rotate, original.VerifiedCurrent));

            Assert.That(rotation.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(rotation.Work.Ticket, Is.SameAs(next));
            var verified = rotation.Finalization.Verification;
            var oldLedger = original.VerifiedCurrent.Payload.Ledger;
            var newLedger = verified.VerifiedCurrent.Payload.Ledger;
            Assert.That(oldLedger.GenerationSequence, Is.EqualTo(1));
            Assert.That(newLedger.GenerationSequence, Is.EqualTo(2));
            Assert.That(newLedger.ParentGenerationId, Is.EqualTo(oldLedger.GenerationId));
            Assert.That(newLedger.LineageId, Is.EqualTo(oldLedger.LineageId));
            Assert.That(newLedger.GenerationId, Is.Not.EqualTo(next.Operation.OperationId.ToString("N")));
            CollectionAssert.AreEqual(original.Current.Value.CopyBytes(), verified.Previous.Value.CopyBytes());
            Assert.That(test.PublishCalls, Is.EqualTo(2));
            Assert.That(test.Service.TryAdopt(rotation), Is.True);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.False);
        }

        [Test]
        public void FileConfirmationDoesNotMarkLaterLiveProgressSaved()
        {
            var test = new Fixture();
            var work = test.Seal(test.Start(), StoragePublishMode.Create);
            test.BeforePublish = () => Success(test.Session.Tap(test.Session.Current.Gameplay.State.Stamp, 1));

            var result = test.Service.Execute(work);

            Assert.That(result.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(result.Finalization.Verification.VerifiedCurrent.Payload.Facts.TapCount, Is.EqualTo(work.Capture.Facts.TapCount));
            Assert.That(test.Session.Current.Gameplay.Facts.TapCount.IsZero, Is.False);
            Assert.That(test.Service.TryAdopt(result), Is.True);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.True);
        }

        [Test]
        public void TicketRevokedDuringPrepublicationSkipsPublishAndRetainsStagingEvidence()
        {
            var test = new Fixture();
            var ticket = test.Start();
            var work = test.Seal(ticket, StoragePublishMode.Create);
            test.Port.ReadOverride = file =>
            {
                if (file.Equals(StorageFileId.Current) && test.Written)
                {
                    test.Admission.Cancel(ticket);
                }

                return null;
            };

            var result = test.Service.Execute(work);

            Assert.That(result.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(result.Evidence, Is.EqualTo(EvidenceState.UnresolvedEvidence));
            Assert.That(result.Prepublication.Diagnostic.Code, Is.EqualTo("StorageWriteSessionChanged"));
            Assert.That(test.Port.Stored(StorageFileId.Temporary(ticket.Operation.OperationId)).State.Exists, Is.True);
            Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(test.Service.TryAdopt(result), Is.False);
        }

        [Test]
        public void LateCompletionIsReturnedToOriginalTicketAndCannotUpdateReplacementSession()
        {
            var test = new Fixture();
            var original = test.Start();
            var work = test.Seal(original, StoragePublishMode.Create);
            ProgressSaveAdmission.Binding replacement = null;
            test.BeforePublish = () => replacement = test.Bind(test.NewSession());

            var result = test.Service.Execute(work);

            Assert.That(result.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(result.Work.Ticket, Is.SameAs(original));
            Assert.That(test.Service.TryAdopt(result), Is.False);
            Assert.That(test.Service.HasUnsavedProgress(replacement), Is.True);
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void UnknownOutcomeBlocksSameKeyAndCannotBeAdoptedAsConfirmed()
        {
            var test = new Fixture();
            var work = test.Seal(test.Start(), StoragePublishMode.Create);
            test.BeforePublish = () => throw new TimeoutException();

            var result = test.Service.Execute(work);

            Assert.That(result.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StoragePublicationUnknown"));
            Assert.That(test.Service.TryAdopt(result), Is.True);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.True);
            Assert.That(test.Admission.Request(test.Binding, ProgressSaveAdmission.OperationKind.Save, "retry").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Port.CleanupCalls, Is.Zero);
        }

        [Test]
        public void DuplicateExecutionCannotConsumeOriginalCompletion()
        {
            var test = new Fixture();
            var ticket = test.Start();
            var basis = test.Observe(ticket);
            var work = Valid(test.Service.Seal(ticket, StoragePublishMode.Create, basis));
            Assert.That(test.Service.Seal(ticket, StoragePublishMode.Create, basis).Error.Code, Is.EqualTo("StorageSaveTicketUnavailable"));
            var result = test.Service.Execute(work);
            var duplicate = test.Service.Execute(work);

            Assert.That(test.Service.TryAdopt(duplicate), Is.False);
            Assert.That(test.Service.TryAdopt(result), Is.True);
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void NewCurrentAfterSealBlocksOverwriteAndLeavesLiveProgressUnsaved()
        {
            var test = new Fixture();
            var work = test.Seal(test.Start(), StoragePublishMode.Create);
            var appeared = new byte[] { 7, 8 };
            test.Port.Put(StorageFileId.Current, appeared);

            var outcome = test.Service.Execute(work);

            Assert.That(outcome.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo("StorageObservationChanged"));
            CollectionAssert.AreEqual(appeared, test.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(test.Service.TryAdopt(outcome), Is.True);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.True);
            Assert.That(test.PublishCalls, Is.Zero);
        }

        [Test]
        public void InterruptedStagingReturnsOriginalTicketAndKeepsResidualForRecovery()
        {
            var test = new Fixture();
            var ticket = test.Start();
            var work = test.Seal(ticket, StoragePublishMode.Create);
            var temporary = StorageFileId.Temporary(ticket.Operation.OperationId);
            test.Port.StageTemporary = (_, bytes) =>
            {
                test.Port.Put(temporary, new[] { bytes[0] });
                throw new TimeoutException();
            };

            var outcome = test.Service.Execute(work);

            Assert.That(outcome.Work.Ticket, Is.SameAs(ticket));
            Assert.That(outcome.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.UnresolvedEvidence));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo("StorageTemporaryWriteFailed"));
            Assert.That(outcome.Diagnostic.Details, Is.EqualTo(nameof(TimeoutException)));
            Assert.That(outcome.Staging.Write.Status, Is.EqualTo(StorageMutationStatus.OutcomeUnknown));
            Assert.That(outcome.Staging.Verified, Is.Null);
            var residual = test.Port.Stored(temporary);
            Assert.That(residual.Length, Is.EqualTo(1));
            Assert.That(outcome.Staging.Observed.Value.HasSameBytes(residual), Is.True);
            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(test.Admission.IsActiveTicket(ticket.Operation), Is.False);
        }

        [TestCase("capacity", "write", StorageMutationStatus.NotApplied, SaveFollowUp.ActionRequired)]
        [TestCase("permission", "create", StorageMutationStatus.OutcomeUnknown, SaveFollowUp.RecoveryRequired)]
        [TestCase("partial", "write", StorageMutationStatus.PartiallyApplied, SaveFollowUp.RecoveryRequired)]
        [TestCase("flush", "flush", StorageMutationStatus.PartiallyApplied, SaveFollowUp.RecoveryRequired)]
        [TestCase("close", "close", StorageMutationStatus.PartiallyApplied, SaveFollowUp.RecoveryRequired)]
        [TestCase("reread", null, StorageMutationStatus.Applied, SaveFollowUp.RecoveryRequired)]
        public void StagingFailureAfterRotationPreservesBothGenerationsAndLiveProgress(string fault, string phase,
            StorageMutationStatus writeStatus, SaveFollowUp followUp)
        {
            var test = new Fixture();
            var first = test.Service.Execute(test.Seal(test.Start(), StoragePublishMode.Create));
            Assert.That(test.Service.TryAdopt(first), Is.True);
            Success(test.Session.Tap(test.Session.Current.Gameplay.State.Stamp, 1));
            var rotated = test.Service.Execute(test.Seal(test.Start(), StoragePublishMode.Rotate, first.Finalization.Verification.VerifiedCurrent));
            Assert.That(rotated.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(test.Service.TryAdopt(rotated), Is.True);
            var current = test.Port.Stored(StorageFileId.Current);
            var backup = test.Port.Stored(StorageFileId.PreviousNormal);
            Success(test.Session.Tap(test.Session.Current.Gameplay.State.Stamp, 2));
            var ticket = test.Start();
            var work = test.Seal(ticket, StoragePublishMode.Rotate, rotated.Finalization.Verification.VerifiedCurrent);
            var live = test.Session.Current;
            int sessionPublications = 0;
            test.Session.Published += _ => sessionPublications++;
            var temporary = StorageFileId.Temporary(ticket.Operation.OperationId);
            byte[] residual = null;
            var diagnostic = phase == null
                ? new FeatureDiagnostic("InjectedTemporaryReadFailure", "storage.temporary")
                : new FeatureDiagnostic("InjectedTemporaryWriteFailure", "storage.temporary/" + phase, details: fault);
            var guarantees = fault == "close" || fault == "reread" ? StorageGuarantees.FileFlush : StorageGuarantees.None;
            test.Port.StageTemporary = (_, bytes) =>
            {
                switch (writeStatus)
                {
                    case StorageMutationStatus.NotApplied:
                        return StorageMutationResult.NotApplied(diagnostic);
                    case StorageMutationStatus.OutcomeUnknown:
                        return StorageMutationResult.OutcomeUnknown(diagnostic);
                }
                residual = fault == "partial" ? bytes.Take(1).ToArray() : bytes;
                test.Port.Put(temporary, residual);
                if (phase != null) { return StorageMutationResult.PartiallyApplied(diagnostic, guarantees); }
                test.Port.ReadOverride = file => file.Equals(temporary) ? FeatureValidationResult<StorageFileRead>.Failure(diagnostic) : null;
                return StorageMutationResult.Applied(guarantees);
            };

            var outcome = test.Service.Execute(work);

            Assert.That(outcome.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(outcome.FollowUp, Is.EqualTo(followUp));
            Assert.That(outcome.Diagnostic, Is.SameAs(diagnostic));
            Assert.That(outcome.Staging.Write.Status, Is.EqualTo(writeStatus));
            Assert.That(outcome.Staging.Write.ObservedGuarantees, Is.EqualTo(guarantees));
            Assert.That(outcome.Staging.Verified, Is.Null);
            Assert.That(outcome.Prepublication, Is.Null);
            Assert.That(outcome.Finalization, Is.Null);
            Assert.That(test.PublishCalls, Is.EqualTo(2));
            Assert.That(test.Port.CleanupCalls, Is.Zero);
            Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            var storedTemporary = test.Port.Stored(temporary);
            Assert.That(storedTemporary.State.Exists, Is.EqualTo(residual != null));
            Assert.That(storedTemporary.CopyBytes(), Is.EqualTo(residual));
            if (phase == null) { Assert.That(outcome.Staging.Observed.Error, Is.SameAs(diagnostic)); }
            else if (writeStatus == StorageMutationStatus.PartiallyApplied)
            {
                CollectionAssert.AreEqual(residual, outcome.Staging.Observed.Value.CopyBytes());
            }
            else if (writeStatus == StorageMutationStatus.OutcomeUnknown)
            {
                Assert.That(outcome.Staging.Observed.Value.State.Exists, Is.False);
            }
            else { Assert.That(outcome.Staging.Observed, Is.Null); }
            Assert.That(test.Service.TryAdopt(outcome), Is.True);
            Assert.That(test.Service.HasUnsavedProgress(test.Binding), Is.True);
            Assert.That(sessionPublications, Is.Zero);
            Assert.That(test.Session.Current, Is.SameAs(live));
            Assert.That(test.Admission.IsActiveTicket(ticket.Operation), Is.False);
        }

        [Test]
        public void NewlyBoundSessionCannotRotateAnExistingFileBasedOnlyOnARead()
        {
            var test = new Fixture();
            var first = test.Service.Execute(test.Seal(test.Start(), StoragePublishMode.Create));
            Assert.That(test.Service.TryAdopt(first), Is.True);
            var replacement = test.Bind(test.NewSession());
            var next = test.Start(replacement);
            var basis = test.Observe(next, first.Finalization.Verification.VerifiedCurrent);

            Assert.That(basis.Status, Is.EqualTo(Decision.ReadReady));
            Assert.That(test.Service.Seal(next, StoragePublishMode.Rotate, basis).Error.Code, Is.EqualTo("StorageSaveBaselineUnbound"));
            Assert.That(test.Admission.IsActiveTicket(next.Operation), Is.False);
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        private sealed class Fixture
        {
            private readonly PrototypeSupplyTestData _supply = new PrototypeSupplyTestData();
            private readonly ProgressSaveSource _source = ProgressSaveGameplayValidationTests.Source();
            private readonly ProgressSaveKey _owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            private readonly IProgressSaveDocumentCodec _codec = new ProgressSaveDocumentWriter();
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly PortDouble Port;
            internal readonly SessionProgressSave Service;
            internal readonly ProgressSaveAdmission.Binding Binding;
            internal GameSession Session => Binding.Session;
            internal bool Written;
            internal Action BeforePublish;
            internal int PublishCalls;

            internal Fixture()
            {
                Port = new PortDouble(new StorageOperation(_owner, Guid.NewGuid()));
                Port.Capabilities |= StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
                Service = new SessionProgressSave(Admission, Port, _codec);
                Binding = Bind(NewSession());
                SessionProgressRestoreTests.ApproveForSaveTests(Admission, Binding, Port, _codec);
                Port.StageTemporary = (lease, bytes) =>
                {
                    Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                    Written = true;
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Port.PublishOverride = (lease, request) =>
                {
                    PublishCalls++;
                    if (BeforePublish != null)
                    {
                        BeforePublish();
                    }

                    if (request.Mode == StoragePublishMode.Rotate)
                    {
                        Port.Put(StorageFileId.PreviousNormal, Port.Stored(StorageFileId.Current).CopyBytes());
                    }

                    var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                    Port.Put(StorageFileId.Current, Port.Stored(temporary).CopyBytes());
                    Port.Remove(temporary);
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
            }

            internal GameSession NewSession() => Valid(GameSession.Create(_source.Definition, _supply.Configuration.Catalog,
                _supply.Configuration.Graph, new ConfigurationJsonCodec(), new Clock()));

            internal ProgressSaveAdmission.Binding Bind(GameSession session) => Valid(Admission.Bind(_owner, session, _source, true, out _));

            internal ProgressSaveAdmission.Ticket Start(ProgressSaveAdmission.Binding binding = null)
            {
                var started = Admission.Request(binding ?? Binding, ProgressSaveAdmission.OperationKind.Save, "manual");
                Assert.That(started.Status, Is.EqualTo(ProgressSaveAdmission.AdmissionStatus.Started));
                Port.UseOperation(started.Ticket.Operation);
                Written = false;
                return started.Ticket;
            }

            internal ProgressSaveRecovery.Result Observe(ProgressSaveAdmission.Ticket ticket, ProgressSaveEnvelope witness = null)
            {
                var observed = new ProgressSaveStorageObserver(Port, _codec).Observe(ticket.Operation, _source, true,
                    (file, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                        new ProgressSaveStorageObserver.Evidence(_source, file.Equals(StorageFileId.Current) ? witness : null)));
                return new ProgressSaveRecovery().Decide(observed, _source, true, EvidenceState.Clear);
            }

            internal SessionProgressSave.Work Seal(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode, ProgressSaveEnvelope witness = null) =>
                Valid(Service.Seal(ticket, mode, Observe(ticket, witness)));
        }
    }
}
