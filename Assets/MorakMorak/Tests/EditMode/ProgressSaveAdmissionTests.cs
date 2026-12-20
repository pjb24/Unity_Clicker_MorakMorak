using System;
using System.Linq;
using System.Threading;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveAdmissionTests
    {
        [TestCase(OperationKind.Save)]
        [TestCase(OperationKind.Read)]
        [TestCase(OperationKind.ReplaceSession)]
        public void SameKeySerializesAllOperationsWhileAnotherKeyCanStart(OperationKind activeKind)
        {
            var test = new Fixture();
            var first = test.Bind(test.NewSession());
            var second = test.Bind(test.NewSession(), "slot-0002");
            var active = Started(test.Admission.Request(first, activeKind, "original"));

            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.True);
            Assert.That(test.Admission.IsActiveWriteTicket(active.Operation), Is.EqualTo(activeKind != OperationKind.Read));
            Assert.That(test.Admission.GetWriteContext(active.Operation) == null, Is.EqualTo(activeKind == OperationKind.Read));
            Deferred(test.Admission.Request(first, OperationKind.Read, "read"), "StorageAdmissionBusy");
            Deferred(test.Admission.Request(first, OperationKind.ReplaceSession, "restore"), "StorageAdmissionBusy");
            var save = test.Admission.Request(first, OperationKind.Save, "extra");
            Assert.That(save.Status, Is.EqualTo(activeKind == OperationKind.ReplaceSession ? AdmissionStatus.Deferred : AdmissionStatus.Pending));

            var other = Started(test.Admission.Request(second, OperationKind.Save, "other"));
            Assert.That(other.Operation.Owner.SlotId, Is.EqualTo("slot-0002"));
            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.True);
        }

        [Test]
        public void MergedIntentsCaptureLatestHolderOnlyWhenAdmitted()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(binding, OperationKind.Save, "first"));
            var firstCapture = Valid(test.Admission.Capture(active));
            var firstPending = test.Admission.Request(binding, OperationKind.Save, "manual");
            var secondPending = test.Admission.Request(binding, OperationKind.Save, "scheduled");
            Assert.That(firstPending.Status, Is.EqualTo(AdmissionStatus.Pending));
            Assert.That(secondPending.Status, Is.EqualTo(AdmissionStatus.Pending));
            Success(binding.Session.Tap(binding.Session.Current.Gameplay.State.Stamp, 1));
            Assert.That(Valid(test.Admission.Capture(active)), Is.SameAs(firstCapture));
            Deferred(test.Admission.TakePending(binding), "StorageAdmissionBusy");

            Assert.That(test.Admission.Complete(active), Is.True);
            Assert.That(test.Admission.TryAdoptCompletion(active), Is.True);
            Assert.That(test.Admission.TryAdoptCompletion(active), Is.False);
            var next = Started(test.Admission.TakePending(binding));
            CollectionAssert.AreEqual(new[] { firstPending.Intent, secondPending.Intent }, next.Intents);
            Assert.That(next.Operation.OperationId, Is.Not.EqualTo(active.Operation.OperationId));
            var latest = Valid(test.Admission.Capture(next));
            Assert.That(latest.Capture.GameplayRevision, Is.GreaterThan(firstCapture.Capture.GameplayRevision));
            Assert.That(latest.Facts.TapCount, Is.GreaterThan(firstCapture.Facts.TapCount));
            Assert.That(test.Admission.Complete(active), Is.False);
            Assert.That(test.Admission.IsActiveTicket(next.Operation), Is.True);
        }

        [Test]
        public void RebindingSameKeyRetiresOldIntentsButWaitsForActiveIo()
        {
            var test = new Fixture();
            var old = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(old, OperationKind.Save, "original"));
            var pending = test.Admission.Request(old, OperationKind.Save, "old pending").Intent;
            var replacement = Valid(test.Admission.Bind(old.Owner, test.NewSession(), test.Source, true, out var superseded));

            CollectionAssert.AreEqual(new[] { pending }, superseded);
            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.False);
            Assert.That(test.Admission.GetWriteContext(active.Operation), Is.Null);
            Deferred(test.Admission.Request(replacement, OperationKind.ReplaceSession, "restore"), "StorageAdmissionBusy");
            Deferred(test.Admission.Request(old, OperationKind.Save, "old caller"), "StorageAdmissionStale");
            Assert.That(test.Admission.Complete(active), Is.True);
            Assert.That(test.Admission.TryAdoptCompletion(active), Is.False);
            Deferred(test.Admission.TakePending(replacement), "StorageIntentAbsent");
            Assert.That(Started(test.Admission.Request(replacement, OperationKind.ReplaceSession, "restore")).Binding, Is.SameAs(replacement));
        }

        [Test]
        public void MovingSessionToAnotherSlotInvalidatesOldTicketAndKeepsNewLaneIndependent()
        {
            var test = new Fixture();
            var session = test.NewSession();
            var old = test.Bind(session);
            var active = Started(test.Admission.Request(old, OperationKind.Save, "old slot"));
            var replacement = test.Bind(session, "slot-0002");
            var next = Started(test.Admission.Request(replacement, OperationKind.Save, "new slot"));

            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.False);
            Assert.That(test.Admission.Complete(active), Is.True);
            Assert.That(test.Admission.TryAdoptCompletion(active), Is.False);
            Assert.That(test.Admission.IsActiveTicket(next.Operation), Is.True);
            Assert.That(Valid(test.Admission.Capture(next)).Owner.SlotId, Is.EqualTo("slot-0002"));
        }

        [Test]
        public void CancelRevokesTicketAndCanRemoveAnIndividualPendingCaller()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(binding, OperationKind.Save, "first"));
            var cancelled = test.Admission.Request(binding, OperationKind.Save, "cancel").Intent;
            var retained = test.Admission.Request(binding, OperationKind.Save, "keep").Intent;
            Assert.That(test.Admission.CancelPending(binding, cancelled), Is.True);
            Assert.That(test.Admission.CancelPending(binding, cancelled), Is.False);

            Assert.That(test.Admission.Cancel(active), Is.True);
            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.False);
            Deferred(test.Admission.TakePending(binding), "StorageAdmissionBusy");
            Assert.That(test.Admission.Complete(active), Is.True);
            Assert.That(test.Admission.TryAdoptCompletion(active), Is.False);
            Assert.That(Started(test.Admission.TakePending(binding)).Intents.Single(), Is.SameAs(retained));
        }

        [Test]
        public void UnknownFromOldIoBlocksWritesAcrossBindingsWhileRecoveryReadCanStart()
        {
            var test = new Fixture();
            var old = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(old, OperationKind.Save, "first"));
            var replacement = test.Bind(test.NewSession());
            Assert.That(test.Admission.Complete(active, EvidenceState.PublicationOutcomeUnknown), Is.True);
            Deferred(test.Admission.Request(replacement, OperationKind.Save, "after unknown"), "OutcomeUnknown");
            Deferred(test.Admission.Request(replacement, OperationKind.ReplaceSession, "replace"), "OutcomeUnknown");
            var read = Started(test.Admission.Request(replacement, OperationKind.Read, "inspect evidence"));
            Assert.That(test.Admission.IsActiveTicket(read.Operation), Is.True);
            Assert.That(test.Admission.IsActiveWriteTicket(read.Operation), Is.False);
            Assert.That(test.Admission.Complete(active), Is.False);
            Assert.That(test.Admission.Complete(read), Is.True);
            Deferred(test.Admission.Request(replacement, OperationKind.Save, "before reconciliation"), "OutcomeUnknown");
        }

        [Test]
        public void PendingAdmissionRechecksServiceAndSessionBeforeCapture()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(binding, OperationKind.Read, "diagnostic"));
            var pending = test.Admission.Request(binding, OperationKind.Save, "queued").Intent;
            Assert.That(test.Admission.UpdateConditions(binding, false, EvidenceState.Clear), Is.Null);
            Assert.That(test.Admission.IsActiveTicket(active.Operation), Is.False);
            Assert.That(test.Admission.Complete(active), Is.True);
            Deferred(test.Admission.TakePending(binding), "MissingFeatureHandler");
            Assert.That(test.Admission.UpdateConditions(binding, true, EvidenceState.Clear), Is.Null);
            Success(binding.Session.Close());
            Deferred(test.Admission.TakePending(binding), "SessionClosed");
            CollectionAssert.AreEqual(new[] { pending }, test.Admission.Detach(binding));
        }

        [Test]
        public void RecoveryReadCanProceedWhileEarlierSaveIntentWaitsForEvidence()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var active = Started(test.Admission.Request(binding, OperationKind.Save, "first"));
            var pending = test.Admission.Request(binding, OperationKind.Save, "queued").Intent;
            Assert.That(test.Admission.Complete(active, EvidenceState.PublicationOutcomeUnknown), Is.True);
            Deferred(test.Admission.TakePending(binding), "OutcomeUnknown");

            var read = Started(test.Admission.Request(binding, OperationKind.Read, "recovery"));
            Assert.That(test.Admission.Complete(read), Is.True);
            Deferred(test.Admission.TakePending(binding), "OutcomeUnknown");
            Assert.That(test.Admission.UpdateConditions(binding, true, EvidenceState.Clear), Is.Null);
            Assert.That(Started(test.Admission.TakePending(binding)).Intents.Single(), Is.SameAs(pending));
        }

        [Test]
        public void WorkerCanCompleteOriginalTicketButOnlyOwnerThreadCanCaptureOrAdopt()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var ticket = Started(test.Admission.Request(binding, OperationKind.Save, "manual"));
            var copy = new StorageOperation(ticket.Operation.Owner, ticket.Operation.OperationId);
            Assert.That(test.Admission.IsActiveTicket(copy), Is.False);
            Assert.That(test.Admission.GetWriteContext(ticket.Operation).SessionIdentity, Is.SameAs(binding));

            bool completed = false;
            bool adopted = true;
            string error = null;
            var worker = new Thread(() =>
            {
                error = test.Admission.Capture(ticket).Error.Code;
                completed = test.Admission.Complete(ticket);
                adopted = test.Admission.TryAdoptCompletion(ticket);
            });
            worker.Start();
            worker.Join();

            Assert.That(error, Is.EqualTo("SessionThreadMismatch"));
            Assert.That(completed, Is.True);
            Assert.That(adopted, Is.False);
            Assert.That(test.Admission.TryAdoptCompletion(ticket), Is.True);
        }

        [Test]
        public void CompletionCannotBeAppliedAfterAnotherTicketStarts()
        {
            var test = new Fixture();
            var binding = test.Bind(test.NewSession());
            var first = Started(test.Admission.Request(binding, OperationKind.Save, "first"));
            Assert.That(test.Admission.Complete(first), Is.True);
            var next = Started(test.Admission.Request(binding, OperationKind.Save, "next"));
            Assert.That(test.Admission.TryAdoptCompletion(first), Is.False);
            Assert.That(test.Admission.Complete(first), Is.False);
            Assert.That(test.Admission.IsActiveTicket(next.Operation), Is.True);
        }

        private static Ticket Started(ProgressSaveAdmission.Result result)
        {
            Assert.That(result.Status, Is.EqualTo(AdmissionStatus.Started));
            Assert.That(result.Ticket, Is.Not.Null);
            return result.Ticket;
        }

        private static void Deferred(ProgressSaveAdmission.Result result, string code)
        {
            Assert.That(result.Status, Is.EqualTo(AdmissionStatus.Deferred));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Ticket, Is.Null);
        }

        private sealed class Fixture
        {
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly ProgressSaveSource Source = ProgressSaveGameplayValidationTests.Source();
            private readonly PrototypeSupplyTestData _supply = new PrototypeSupplyTestData();

            internal GameSession NewSession() => Valid(GameSession.Create(Source.Definition, _supply.Configuration.Catalog,
                _supply.Configuration.Graph, new ConfigurationJsonCodec(), new Clock()));

            internal Binding Bind(GameSession session, string slot = "slot-0001") => Valid(Admission.Bind(
                Valid(ProgressSaveKey.Create("game-0003", slot)), session, Source, true, out _));
        }
    }
}
