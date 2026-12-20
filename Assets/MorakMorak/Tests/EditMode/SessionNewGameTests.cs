using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.SessionProgressRestoreTests;
using AdmissionStatus = MorakMorak.Application.ProgressSaveAdmission.AdmissionStatus;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionNewGameTests
    {
        private static readonly byte[] Appeared = { 123 };

        [Test]
        public void ConfirmedAbsenceAndCancellationDoNotPublishOrAuthorizeInitialCreation()
        {
            var test = new Scenario();
            var before = test.Game.Session.Current;
            int published = 0;
            test.Game.Session.Published += _ => published++;
            test.Game.Evaluate(0);
            Assert.That(test.Game.Evaluate(90).Diagnostic.Code, Is.EqualTo("StorageSaveBasisUnavailable"));

            var empty = ReadEmpty(test);
            Assert.That(test.Restore.Apply(empty).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));
            Assert.That(test.Restore.Cancel(empty), Is.Null);
            Assert.That(test.Restore.StartNewGame(empty, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StorageRestoreTicketUnavailable"));
            var save = test.Game.Requests.RequestManual("save without new game").Ticket;
            var result = test.Game.Requests.Seal(save, StoragePublishMode.Create, test.Game.Observe(save.Operation));
            Assert.That(result.Error.Code, Is.EqualTo("StorageNewGameApprovalRequired"));
            Assert.That(test.Game.Admission.IsActiveTicket(save.Operation), Is.False);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(published, Is.Zero);
            Assert.That(test.Game.PublishCalls, Is.Zero);
            Assert.That(test.Game.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
        }

        [Test]
        public void ExplicitApprovalPublishesOnceAndQueuesOneExpectedAbsentSave()
        {
            var test = new Scenario();
            var session = test.Game.Session;
            Assert.That(session.Tap(session.Current.Gameplay.State.Stamp, 0).IsSuccessful, Is.True);
            var old = session.Current;
            int published = 0;
            session.Published += _ => published++;
            var empty = ReadEmpty(test);
            var started = Valid(test.Restore.StartNewGame(empty, test.Game.Binding.Owner));

            Assert.That(started.Snapshot, Is.SameAs(session.Current));
            Assert.That(started.Snapshot.Gameplay.State.Stamp.Revision, Is.Zero);
            Assert.That(started.Snapshot.Gameplay.Facts.TapCount.IsZero, Is.True);
            Assert.That(started.Snapshot.Gameplay.State.Stamp.SameExecution(old.Gameplay.State.Stamp), Is.False);
            Assert.That(started.Snapshot.ActivePlay, Is.EqualTo(ExactValue.Zero));
            Assert.That(session.NextCommandSequence, Is.EqualTo(0L));
            Assert.That(published, Is.EqualTo(1));
            Assert.That(test.Game.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
            Assert.That(test.Restore.StartNewGame(empty, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StorageRestoreTicketUnavailable"));

            var request = test.Game.Requests.TakePending();
            Assert.That(request.Status, Is.EqualTo(AdmissionStatus.Started));
            Assert.That(request.Ticket.Intents.Single(), Is.SameAs(started.InitialSave));
            var work = Valid(test.Game.Requests.Seal(request.Ticket, StoragePublishMode.Create, started.Basis));
            test.Game.Port.UseOperation(request.Ticket.Operation);
            var publish = test.Game.Port.PublishOverride;
            StoragePublishRequest dispatched = null;
            test.Game.Port.PublishOverride = (lease, fileRequest) =>
            {
                dispatched = fileRequest;
                return publish(lease, fileRequest);
            };

            var saved = test.Game.Save.Execute(work);
            Assert.That(saved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(test.Game.Save.TryAdopt(saved), Is.True);
            Assert.That(dispatched.RequiredPublicationGuarantee, Is.EqualTo(StorageGuarantees.AtomicCreate));
            Assert.That(dispatched.Current.Exists || dispatched.PreviousNormal.Exists, Is.False);
            Assert.That(saved.Finalization.Verification.VerifiedCurrent.Payload.Ledger.GenerationSequence, Is.EqualTo(1));
            Assert.That(test.Game.Requests.TakePending().Diagnostic.Code, Is.EqualTo("StorageIntentAbsent"));
            Assert.That(test.Game.PublishCalls, Is.EqualTo(1));
            Assert.That(published, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FileAppearanceAfterEmptyReadPreventsNewGamePublication(bool current)
        {
            var test = new Scenario();
            var before = test.Game.Session.Current;
            var empty = ReadEmpty(test);
            var file = current ? StorageFileId.Current : StorageFileId.PreviousNormal;
            test.Game.Port.Put(file, Appeared);

            Assert.That(test.Restore.StartNewGame(empty, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Game.Requests.TakePending().Diagnostic.Code, Is.EqualTo("StorageIntentAbsent"));
            CollectionAssert.AreEqual(Appeared, test.Game.Port.Stored(file).CopyBytes());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FileAppearanceAfterApprovalPreservesFilesAndAlreadyPublishedSession(bool current)
        {
            var test = new Scenario();
            var empty = ReadEmpty(test);
            var started = Valid(test.Restore.StartNewGame(empty, test.Game.Binding.Owner));
            var ticket = test.Game.Requests.TakePending().Ticket;
            var work = Valid(test.Game.Requests.Seal(ticket, StoragePublishMode.Create, started.Basis));
            var file = current ? StorageFileId.Current : StorageFileId.PreviousNormal;
            test.Game.Port.Put(file, Appeared);
            test.Game.Port.UseOperation(ticket.Operation);

            var failed = test.Game.Save.Execute(work);

            Assert.That(failed.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(failed.Diagnostic.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(test.Game.PublishCalls, Is.Zero);
            Assert.That(test.Game.Session.Current, Is.SameAs(started.Snapshot));
            CollectionAssert.AreEqual(Appeared, test.Game.Port.Stored(file).CopyBytes());
        }

        [TestCase("capability", "StorageCapabilityUnavailable")]
        [TestCase("clock", "InvalidFrequency")]
        [TestCase("budget", "OperationBudgetExceeded")]
        [TestCase("target", "StaleRestoreTarget")]
        public void FailedStartupDoesNotQueueSavesOrReplaceTheLiveSession(string fault, string code)
        {
            var test = new Scenario();
            var before = test.Game.Session.Current;
            var empty = ReadEmpty(test);
            var budget = new NumericBudget();
            switch (fault)
            {
                case "capability": test.Game.Port.Capabilities &= ~StorageGuarantees.AtomicCreate; break;
                case "clock": test.Game.Clock.Frequency = 0; break;
                case "budget": while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); } break;
                case "target": Assert.That(test.Game.Session.FocusChanged(false).IsSuccessful, Is.True); break;
            }

            Assert.That(test.Restore.StartNewGame(empty, test.Game.Binding.Owner, budget).Error.Code, Is.EqualTo(code));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Game.Requests.TakePending().Diagnostic.Code, Is.EqualTo("StorageIntentAbsent"));
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [Test]
        public void AnotherSlotAndHeldEvidenceCannotBeApproved()
        {
            var test = new Scenario();
            var other = Valid(ProgressSaveKey.Create("game-0003", "slot-0002"));
            var before = test.Game.Session.Current;
            var empty = ReadEmpty(test);
            Assert.That(test.Restore.StartNewGame(empty, other).Error.Code, Is.EqualTo("SaveOwnerMismatch"));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Game.Admission.UpdateConditions(test.Game.Binding, true, EvidenceState.PublicationOutcomeUnknown), Is.Null);
            Assert.That(test.Restore.StartNewGame(empty, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StaleRestoreTarget"));
            Assert.That(test.Restore.Begin(test.Game.Binding, test.Game.Binding.Owner, "restart").Error.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [Test]
        public void BackupMayBeOfferedButCannotAuthorizeANewGame()
        {
            var test = new Scenario();
            var original = test.Put(StorageFileId.PreviousNormal);
            var before = test.Game.Session.Current;
            var preparation = test.Begin();
            var offer = Valid(test.Restore.Read(preparation, test.Resolve));
            Assert.That(offer.Status, Is.EqualTo(Decision.BackupAvailable));
            Assert.That(test.Restore.StartNewGame(preparation, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));
            Valid(test.Restore.SelectBackup(preparation, offer.ReadVersion));
            Assert.That(test.Restore.StartNewGame(preparation, test.Game.Binding.Owner).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));
            Assert.That(test.Restore.Cancel(preparation), Is.Null);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            CollectionAssert.AreEqual(original, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [Test]
        public void RepeatedApprovalAfterInitialIntentCancellationCannotResetTheStartedGame()
        {
            var test = new Scenario();
            var binding = test.Game.Binding;
            var started = Valid(test.Restore.StartNewGame(ReadEmpty(test), binding.Owner));
            Assert.That(test.Game.Admission.CancelPending(binding, started.InitialSave), Is.True);
            Assert.That(test.Game.Session.Tap(started.Snapshot.Gameplay.State.Stamp, 0).IsSuccessful, Is.True);
            var afterInput = test.Game.Session.Current;
            var emptyAgain = ReadEmpty(test);

            Assert.That(test.Restore.StartNewGame(emptyAgain, binding.Owner).Error.Code, Is.EqualTo("StorageNewGameAlreadyStarted"));
            Assert.That(test.Game.Session.Current, Is.SameAs(afterInput));
            Assert.That(test.Game.Requests.TakePending().Diagnostic.Code, Is.EqualTo("StorageIntentAbsent"));
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void InitialCreationApprovalEndsOnConfirmedWriteOrReplacement(bool confirmed)
        {
            var test = new Scenario();
            var binding = test.Game.Binding;
            var started = Valid(test.Restore.StartNewGame(ReadEmpty(test), binding.Owner));
            if (confirmed)
            {
                var initial = test.Game.Requests.TakePending().Ticket;
                var work = Valid(test.Game.Requests.Seal(initial, StoragePublishMode.Create, started.Basis));
                test.Game.Port.UseOperation(initial.Operation);
                Assert.That(test.Game.Save.Execute(work).Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                test.Game.Port.Remove(StorageFileId.Current);
            }
            else
            {
                Assert.That(test.Game.Admission.Detach(binding).Single(), Is.SameAs(started.InitialSave));
                binding = Valid(test.Game.Admission.Bind(binding.Owner, binding.Session, binding.Source, true, out _));
            }

            var subsequent = test.Game.Admission.Request(binding, ProgressSaveAdmission.OperationKind.Save, "try create again").Ticket;
            var rejected = test.Game.Save.Seal(subsequent, StoragePublishMode.Create, test.Game.Observe(subsequent.Operation));
            Assert.That(rejected.Error.Code, Is.EqualTo("StorageNewGameApprovalRequired"));
            Assert.That(test.Game.PublishCalls, Is.EqualTo(confirmed ? 1 : 0));
        }

        private static SessionProgressRestore.Preparation ReadEmpty(Scenario test)
        {
            var preparation = test.Begin();
            Assert.That(Valid(test.Restore.Read(preparation)).Status, Is.EqualTo(Decision.NoData));
            return preparation;
        }
    }
}
