using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.SessionProgressRestoreTests;
using EvaluationStatus = MorakMorak.Application.SessionSaveRequests.EvaluationStatus;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionProgressRestoreApplyTests
    {
        [Test]
        public void CurrentRestorePublishesOnceAndPreservesValuesWithNewExecutionScope()
        {
            var test = new Scenario();
            var session = test.Game.Session;
            var old = session.Current.Gameplay.State.Stamp;
            var oldToken = session.CurrentInputToken;
            Assert.That(session.Tap(old, 0, oldToken).IsSuccessful, Is.True);
            var before = session.Current;
            var original = test.Put(StorageFileId.Current);
            int published = 0;
            int canceled = 0;
            session.Published += _ => published++;
            session.InputCancelled += _ => canceled++;
            var preparation = test.Begin();
            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            var applied = Valid(test.Restore.Apply(preparation));

            var live = session.Current.Gameplay.State.Stamp;
            Assert.That(applied.Snapshot, Is.SameAs(session.Current));
            Assert.That(live.SameExecution(old), Is.False);
            Assert.That(live.Revision, Is.EqualTo(basis.Candidate.Payload.Capture.GameplayRevision));
            Assert.That(applied.Snapshot.Gameplay.State.Balance, Is.EqualTo(basis.Candidate.Payload.State.Balance));
            Assert.That(applied.Snapshot.Gameplay.Facts.TapCount, Is.EqualTo(basis.Candidate.Payload.Facts.TapCount));
            Assert.That(applied.Snapshot.ActivePlay, Is.EqualTo(basis.Candidate.Payload.Time.ActivePlay));
            Assert.That(session.NextCommandSequence, Is.EqualTo(0L));
            var capture = Valid(session.CaptureProgress(test.Game.Binding.Owner, test.Game.Binding.Source));
            var pending = capture.Time.Pending.Single();
            Assert.That(pending.Context.Revision, Is.EqualTo(basis.Candidate.Payload.Time.Pending[0].Context.Revision));
            Assert.That(pending.Receipt, Is.EqualTo(basis.Candidate.Payload.Time.Pending[0].Receipt));
            Assert.That(pending.Duration, Is.EqualTo(basis.Candidate.Payload.Time.Pending[0].Duration));
            Assert.That(capture.Capture.ObservationRevision, Is.Zero);
            Assert.That(test.Game.Save.HasUnsavedProgress(test.Game.Binding), Is.False);
            Assert.That(session.Tap(before.Gameplay.State.Stamp, 0, oldToken).Error.Code, Is.EqualTo("SessionOwnerMismatch"));
            Assert.That(session.Tap(live, 0, oldToken).Error.Code, Is.EqualTo("StaleSessionInput"));
            Assert.That(session.NextCommandSequence, Is.EqualTo(0L));
            Assert.That(applied.InputToken.Owner, Is.SameAs(live.Owner));
            Assert.That(test.Restore.Apply(preparation).Error.Code, Is.EqualTo("StorageRestoreTicketUnavailable"));
            Assert.That(published, Is.EqualTo(1));
            Assert.That(canceled, Is.EqualTo(1));
            CollectionAssert.AreEqual(original, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [Test]
        public void RestoredCurrentIsTheFirstRotationBaselineAndClocksRestartFromTheNewRun()
        {
            var test = new Scenario();
            var original = test.Put(StorageFileId.Current);
            test.Game.Evaluate(0);
            test.Game.Evaluate(80);
            var preparation = test.Begin();
            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            test.Game.Clock.Counter = 300;
            Valid(test.Restore.Apply(preparation));
            Assert.That(test.Game.Evaluate(300).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Game.Evaluate(303).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Game.Session.Observe().IsSuccessful, Is.True);
            var captured = Valid(test.Game.Session.CaptureProgress(test.Game.Binding.Owner, test.Game.Binding.Source));
            Assert.That(captured.Time.Pending.Count, Is.EqualTo(2));
            Assert.That(captured.Time.Pending[1].Duration, Is.EqualTo(ExactValue.One));
            Assert.That(captured.Capture.ObservationRevision, Is.EqualTo(1));
            Assert.That(test.Game.Evaluate(389).Status, Is.EqualTo(EvaluationStatus.Waiting));
            var ticket = test.Game.Evaluate(390).Request.Ticket;
            test.Game.Port.UseOperation(ticket.Operation);
            var target = test.Game.Binding.Source;
            var read = new ProgressSaveStorageObserver(test.Game.Port, new MorakMorak.Infrastructure.ProgressSaveDocumentWriter())
                .Observe(ticket.Operation, target, true, test.Resolve);
            var observed = new ProgressSaveRecovery().Decide(read, target, true, EvidenceState.Clear);
            var saved = test.Game.Save.Execute(Valid(test.Game.Save.Seal(ticket, StoragePublishMode.Rotate, observed)));
            Assert.That(saved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            var ledger = saved.Finalization.Verification.VerifiedCurrent.Payload.Ledger;
            Assert.That(ledger.ParentGenerationId, Is.EqualTo(basis.Candidate.Payload.Ledger.GenerationId));
            CollectionAssert.AreEqual(original, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [Test]
        public void BackupRequiresSelectionAndAppliesWithoutTreatingBackupAsConfirmedCurrent()
        {
            var test = new Scenario();
            var original = test.Put(StorageFileId.PreviousNormal);
            var preparation = test.Begin();
            var offer = Valid(test.Restore.Read(preparation, test.Resolve));
            Assert.That(test.Restore.Apply(preparation).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));
            Valid(test.Restore.SelectBackup(preparation, offer.ReadVersion));
            var applied = Valid(test.Restore.Apply(preparation));
            Assert.That(applied.Basis.Status, Is.EqualTo(Decision.BackupReady));
            Assert.That(test.Game.Save.HasUnsavedProgress(test.Game.Binding), Is.True);
            Assert.That(test.Game.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
            CollectionAssert.AreEqual(original, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [TestCase("budget", "OperationBudgetExceeded")]
        [TestCase("clock", "InvalidFrequency")]
        [TestCase("file", "StorageObservationChanged")]
        [TestCase("lifetime", "StaleRestoreTarget")]
        [TestCase("lease", "StorageLeaseNotOwned")]
        public void ApplyFailureReleasesAdmissionAndPreservesLiveProgress(string fault, string code)
        {
            var test = new Scenario();
            var before = test.Game.Session.Current;
            var bytes = test.Put(StorageFileId.Current);
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, test.Resolve));
            var budget = new NumericBudget();
            int published = 0;
            test.Game.Session.Published += _ => published++;
            switch (fault)
            {
                case "budget":
                    while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); }
                    break;
                case "clock":
                    test.Game.Clock.Frequency = 0;
                    break;
                case "file":
                    bytes = new byte[] { 123 };
                    test.Game.Port.Put(StorageFileId.Current, bytes);
                    break;
                case "lifetime":
                    test.Game.Port.ReadOverride = file =>
                    {
                        if (file.Equals(StorageFileId.Current)) { test.Game.Session.FocusChanged(false); }
                        return null;
                    };
                    break;
                case "lease":
                    test.Game.Port.Fault = "lease-check";
                    break;
            }

            Assert.That(test.Restore.Apply(preparation, budget).Error.Code, Is.EqualTo(code));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Game.Admission.IsActiveTicket(preparation.Operation), Is.False);
            Assert.That(published, Is.Zero);
            Assert.That(test.Game.PublishCalls, Is.Zero);
            CollectionAssert.AreEqual(bytes, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [Test]
        public void EmptySlotDoesNotPublishProgress()
        {
            var test = new Scenario();
            var before = test.Game.Session.Current;
            var empty = test.Begin();
            Assert.That(Valid(test.Restore.Read(empty)).Status, Is.EqualTo(Decision.NoData));
            Assert.That(test.Restore.Apply(empty).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));
            Assert.That(test.Restore.Cancel(empty), Is.Null);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
        }

        [Test]
        public void ReleaseAndObserverFailuresDoNotUndoPublishedRestore()
        {
            var test = new Scenario();
            test.Put(StorageFileId.Current);
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, test.Resolve));
            test.Game.Port.Fault = "release";
            var session = test.Game.Session;
            FeatureDiagnostic nested = null;
            int notifications = 0;
            session.InputCancelled += _ => throw new InvalidOperationException();
            session.Published += snapshot =>
            {
                notifications++;
                nested = session.Tap(snapshot.Gameplay.State.Stamp, 0).Error;
            };

            var applied = Valid(test.Restore.Apply(preparation));
            Assert.That(applied.Snapshot, Is.SameAs(session.Current));
            Assert.That(applied.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            Assert.That(applied.NotificationErrors.Single().Code, Is.EqualTo("SessionNotificationFailed"));
            Assert.That(nested.Code, Is.EqualTo("SessionRequestInProgress"));
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(test.Game.Requests.RequestManual("after release failure").Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
        }
    }
}
