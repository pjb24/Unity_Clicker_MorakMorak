using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementInterruptionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void ConfirmedWriteCanBeReobservedAndAdoptedOnceAfterDeferral(bool interruptedAdoption)
        {
            var test = new Fixture();
            var game = test.Game;
            var live = game.Session.Current;
            var confirmed = test.Publish();
            if (interruptedAdoption)
            {
                game.Port.Fault = "lease";
                Assert.That(game.Save.AdoptOfflineWrite(confirmed).Error.Code, Is.EqualTo("StorageLeaseUnavailable"));
                game.Port.Fault = null;
            }
            else { Assert.That(game.Save.DeferOfflineAdoption(confirmed), Is.True); }
            Assert.That(game.Admission.UpdateConditions(game.Binding, true, EvidenceState.Clear), Is.Null);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "held before reobservation").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));

            var reobserved = game.Save.ReconcileOfflineWrite(game.Binding, confirmed);
            Assert.That(reobserved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(reobserved.Confirmed.AwaitingAdoption, Is.True);
            Assert.That(reobserved.Confirmed.OperationId, Is.EqualTo(confirmed.OperationId));
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(test.Notifications, Is.Zero);
            Assert.That(test.Writes, Is.EqualTo(1));

            // The reobserved confirmation can itself be interrupted before the sole adoption.
            Assert.That(game.Save.DeferOfflineAdoption(reobserved.Confirmed), Is.True);
            var retry = game.Save.ReconcileOfflineWrite(game.Binding, reobserved.Confirmed);
            Assert.That(retry.Confirmed.AwaitingAdoption, Is.True);
            var adopted = Valid(game.Save.AdoptOfflineWrite(retry.Confirmed));
            AssertReceipt(confirmed.ConfirmedReceipt, adopted.Receipt);
            Assert.That(game.Session.Current.Gameplay.State.Balance, Is.EqualTo(confirmed.ConfirmedEnvelope.Payload.State.Balance));
            Assert.That(game.Save.AdoptOfflineWrite(confirmed).IsValid, Is.False);
            Assert.That(game.Save.AdoptOfflineWrite(retry.Confirmed).Error.Code, Is.EqualTo("OfflineAdoptionAlreadyAttempted"));
            Assert.That(game.Save.ReconcileOfflineWrite(game.Binding, confirmed).Diagnostic.Code, Is.EqualTo("StoragePublicationTicketMismatch"));
            Assert.That(test.Notifications, Is.EqualTo(1));
            Assert.That(test.Writes, Is.EqualTo(1));
            Assert.That(game.Port.CleanupCalls, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReplacedSessionUsesTheReconciledBytesThroughRestore(bool replaceDuringPublication)
        {
            var test = new Fixture();
            var game = test.Game;
            var replacement = new Scenario(game.Binding.Source, policy: game.Policy);
            Binding binding = null;
            void ReplaceBinding() => binding = Valid(game.Admission.Bind(game.Binding.Owner, replacement.Session,
                replacement.Binding.Source, true, out _));
            var confirmed = test.Publish(afterRotation: replaceDuringPublication ? (Action)ReplaceBinding : null);
            if (!replaceDuringPublication) { ReplaceBinding(); }
            Assert.That(confirmed.AwaitingAdoption, Is.EqualTo(!replaceDuringPublication));

            var reobserved = game.Save.ReconcileOfflineWrite(binding, confirmed);
            Assert.That(reobserved.RequiresRestore, Is.True);
            Assert.That(reobserved.Confirmed.AwaitingAdoption, Is.False);
            Assert.That(game.Save.AdoptOfflineWrite(reobserved.Confirmed).IsValid, Is.False);
            Assert.That(game.Admission.Request(binding, OperationKind.Save, "held before restore").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));

            var restored = Restore(game.Admission, binding, game.Port);
            Assert.That(restored.ReadVersion, Is.EqualTo(confirmed.ConfirmedVersion));
            AssertReceipt(confirmed.ConfirmedReceipt, restored.Candidate.Payload.Ledger.Receipts.Single());
            Assert.That(replacement.Session.Current.Gameplay.State.Balance, Is.EqualTo(confirmed.ConfirmedEnvelope.Payload.State.Balance));
            Assert.That(test.Notifications, Is.Zero);
            Assert.That(test.Writes, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeferredSettlementStaysFencedWhileItsPublishedEvidenceDiffers(bool missingRecord)
        {
            var test = new Fixture();
            var game = test.Game;
            var live = game.Session.Current;
            var confirmed = test.Publish();
            Assert.That(game.Save.DeferOfflineAdoption(confirmed), Is.True);
            var current = game.Port.Stored(StorageFileId.Current);
            var originalRecord = game.Port.PublicationEvidence.Single();
            if (missingRecord) { game.Port.PublicationEvidence.Clear(); }
            else { game.Port.Put(StorageFileId.Current, current.CopyBytes().Append((byte)' ').ToArray()); }

            var held = game.Save.ReconcileOfflineWrite(game.Binding, confirmed);
            Assert.That(held.Confirmed, Is.Null);
            Assert.That(held.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "still held").Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            Assert.That(game.Save.PrepareRecoveredOfflineAllocation(game.Binding, live.Gameplay.State.Stamp, held.Recovery,
                confirmed.ConfirmedReceipt.Span.IntervalOrdinal, game.Policy).Error.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(test.Writes, Is.EqualTo(1));
            Assert.That(test.Notifications, Is.Zero);
            Assert.That(game.Port.CleanupCalls, Is.Zero);

            if (missingRecord) { game.Port.PublicationEvidence.Add(originalRecord); }
            else { game.Port.Put(StorageFileId.Current, current.CopyBytes()); }
            var reobserved = game.Save.ReconcileOfflineWrite(game.Binding, confirmed);
            Assert.That(reobserved.Confirmed.AwaitingAdoption, Is.True);
            Assert.That(game.Save.DeferOfflineAdoption(reobserved.Confirmed), Is.True);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ColdRestartUsesThePublishedCursorAcrossAdoptionAndLostDelivery(bool deliveredAfterAdoption, bool fullyConsumed)
        {
            var test = new Fixture();
            var game = test.Game;
            var confirmed = test.Publish(duration: fullyConsumed ? test.Approved : ExactValue.One);
            if (deliveredAfterAdoption)
            {
                var adopted = Valid(game.Save.AdoptOfflineWrite(confirmed));
                var report = Valid(game.Save.ReportOfflineSettlement(adopted, _ => throw new TimeoutException()));
                Assert.That(report.NotificationError.Code, Is.EqualTo("StorageSaveNotificationFailed"));
                Assert.That(game.Save.ReportOfflineSettlement(adopted, _ => Assert.Fail()).Error.Code, Is.EqualTo("StorageSaveResultAlreadyDelivered"));
                Assert.That(game.Save.AdoptOfflineWrite(confirmed).IsValid, Is.False);
            }
            Assert.That(test.Notifications, Is.EqualTo(deliveredAfterAdoption ? 1 : 0));
            Assert.That(game.Session.Close().IsSuccessful, Is.True);

            var fresh = new Scenario(game.Binding.Source, policy: game.Policy);
            fresh.Clock.UtcTicks = game.Clock.UtcTicks;
            var restored = Restore(fresh.Admission, fresh.Binding, game.Port);
            var save = new SessionProgressSave(fresh.Admission, game.Port, new ProgressSaveDocumentWriter());
            var live = fresh.Session.Current;
            var receipt = restored.Candidate.Payload.Ledger.Receipts.Single();
            AssertReceipt(confirmed.ConfirmedReceipt, receipt);
            Assert.That(live.Gameplay.State.Balance, Is.EqualTo(confirmed.ConfirmedEnvelope.Payload.State.Balance));
            var recovered = save.PrepareRecoveredOfflineAllocation(fresh.Binding, live.Gameplay.State.Stamp, restored,
                receipt.Span.IntervalOrdinal, fresh.Policy);
            if (fullyConsumed)
            {
                Assert.That(recovered.Error.Code, Is.EqualTo("OfflineApprovalRequired"));
                Assert.That(fresh.Session.Current, Is.SameAs(live));
            }
            else
            {
                var remainder = Valid(recovered);
                Assert.That(remainder.Consumed, Is.EqualTo(receipt.Span.To));
                Assert.That(remainder.Approved, Is.EqualTo(test.Approved));
                Assert.That(save.PrepareOfflineSettlement(fresh.Binding, live.Gameplay.State.Stamp, remainder,
                    receipt.Span.From, ExactValue.One).Error.Code, Is.EqualTo("OutOfOrder"));
                var next = Valid(save.PrepareOfflineSettlement(fresh.Binding, live.Gameplay.State.Stamp, remainder,
                    receipt.Span.To, ExactValue.One));
                Assert.That(next.Head.Span.From, Is.EqualTo(receipt.Span.To));
                ConfigureStaging(game);
                int continuationWrites = 0;
                game.Port.PublishOverride = (lease, request) =>
                {
                    continuationWrites++;
                    return Rotate(game, lease, request);
                };
                var write = Valid(save.PrepareOfflineSettlementWrite(fresh.Binding, next));
                var adopted = Valid(save.AdoptOfflineWrite(save.PublishOfflineWrite(save.StageOfflineSettlement(write))));
                AssertReceipt(receipt, adopted.Basis.Candidate.Payload.Ledger.Receipts[0]);
                Assert.That(adopted.Receipt.Span.From, Is.EqualTo(receipt.Span.To));
                Assert.That(adopted.Receipt.Span.To, Is.EqualTo(N("2")));
                Assert.That(adopted.Basis.Candidate.Payload.Ledger.Intervals.Single().Consumed, Is.EqualTo(adopted.Receipt.Span.To));
                Assert.That(continuationWrites, Is.EqualTo(1));
            }
            Assert.That(test.Writes, Is.EqualTo(1));
        }

        private static ProgressSaveRecovery.Result Restore(ProgressSaveAdmission admission, Binding binding,
            IStoragePort storage)
        {
            var restore = new SessionProgressRestore(admission, storage, new ProgressSaveDocumentWriter());
            var preparation = Valid(restore.Begin(binding, binding.Owner, "restart confirmed settlement"));
            Valid(restore.ReadProductStartup(preparation));
            return Valid(restore.Apply(preparation)).Basis;
        }

        private static void AssertReceipt(ProgressSaveLedger.SettlementReceipt expected, ProgressSaveLedger.SettlementReceipt actual)
        {
            Assert.That(actual.GenerationId, Is.EqualTo(expected.GenerationId));
            Assert.That(actual.GameplayRevision, Is.EqualTo(expected.GameplayRevision));
            Assert.That(actual.Span.IntervalOrdinal, Is.EqualTo(expected.Span.IntervalOrdinal));
            Assert.That(actual.Span.From, Is.EqualTo(expected.Span.From));
            Assert.That(actual.Span.To, Is.EqualTo(expected.Span.To));
        }

        private sealed class Fixture
        {
            private readonly SessionOfflineProductionCalculationTests.Fixture _test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");

            internal Fixture() { Game.Session.Published += _ => Notifications++; }
            internal Scenario Game => _test.Game;
            internal ExactValue Approved => _test.Allocation.Approved;
            internal int Notifications { get; private set; }
            internal int Writes { get; private set; }

            internal SessionProgressSave.OfflinePublicationOutcome Publish(Action afterRotation = null, ExactValue duration = null)
            {
                var candidate = Valid(Game.Save.PrepareOfflineSettlement(Game.Binding, Game.Session.Current.Gameplay.State.Stamp,
                    _test.Allocation, ExactValue.Zero, duration ?? ExactValue.One));
                var write = Valid(Game.Save.PrepareOfflineSettlementWrite(Game.Binding, candidate));
                ConfigureStaging(Game);
                Game.Port.PublishOverride = (lease, request) =>
                {
                    Writes++;
                    var result = Rotate(Game, lease, request);
                    if (afterRotation != null) { afterRotation(); }
                    return result;
                };
                var outcome = Game.Save.PublishOfflineWrite(Game.Save.StageOfflineSettlement(write));
                Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                return outcome;
            }
        }
    }
}
