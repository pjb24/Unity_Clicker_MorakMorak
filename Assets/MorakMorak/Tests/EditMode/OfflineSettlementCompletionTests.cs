using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementCompletionTests
    {
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void ConfirmedReleaseErrorAndFailedNotificationDoNotReplaySettlement(bool afterAdoption, bool notifyBeforeReconciliation)
        {
            var test = new Fixture();
            var game = test.Game;
            if (!afterAdoption) { game.Port.Fault = "release"; }
            var file = test.Publish();
            game.Port.Fault = afterAdoption ? "release" : null;
            var adopted = Valid(game.Save.AdoptOfflineWrite(file));
            game.Port.Fault = null;
            var live = game.Session.Current;
            var current = game.Port.Stored(StorageFileId.Current);
            var backup = game.Port.Stored(StorageFileId.PreviousNormal);
            int callbacks = 0;
            SessionProgressSave.OfflineSettlementDelivery delivery = null;
            ProgressSaveLedger.SettlementReceipt deliveredReceipt = null;
            void ReportFailure()
            {
                delivery = Valid(game.Save.ReportOfflineSettlement(adopted, received =>
                {
                    callbacks++;
                    deliveredReceipt = received.Receipt;
                    throw new InvalidOperationException("injected receipt notification failure");
                }));
            }

            Assert.That(file.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(adopted.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            Assert.That(adopted.AdoptionReleaseDiagnostic != null, Is.EqualTo(afterAdoption));
            Assert.That(file.ReleaseDiagnostic != null, Is.EqualTo(!afterAdoption));
            Assert.That(game.Admission.UpdateConditions(game.Binding, true, EvidenceState.Clear), Is.Null);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "held for inspection").Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            if (notifyBeforeReconciliation) { ReportFailure(); }

            var proof = game.Save.ReconcileOfflineWrite(game.Binding, file);
            Assert.That(proof.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(proof.Diagnostic, Is.Null);
            Assert.That(proof.RequiresRestore, Is.False);
            Assert.That(proof.Confirmed.AwaitingAdoption, Is.False);
            Assert.That(proof.Confirmed.ConfirmedVersion, Is.EqualTo(adopted.Basis.ReadVersion));
            Assert.That(proof.Confirmed.ConfirmedReceipt.GenerationId, Is.EqualTo(adopted.Receipt.GenerationId));
            Assert.That(proof.Confirmed.ConfirmedReceipt.Span.To, Is.EqualTo(adopted.Receipt.Span.To));
            Assert.That(game.Save.AdoptOfflineWrite(proof.Confirmed).IsValid, Is.False);
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(test.Publications, Is.EqualTo(1));
            var newer = game.Admission.Request(game.Binding, OperationKind.Save, "newer write");
            Assert.That(newer.Status, Is.EqualTo(AdmissionStatus.Started));
            if (!notifyBeforeReconciliation) { ReportFailure(); }
            Assert.That(delivery.Notified, Is.False);
            Assert.That(delivery.NotificationError.Code, Is.EqualTo("StorageSaveNotificationFailed"));
            Assert.That(delivery.NotificationError.TargetId, Is.EqualTo(adopted.OperationId.ToString("N")));
            Assert.That(delivery.Settlement.Acquired, Is.EqualTo(adopted.Acquired));
            Assert.That(deliveredReceipt, Is.SameAs(adopted.Receipt));
            Assert.That(game.Save.ReportOfflineSettlement(adopted, _ => callbacks++).Error.Code, Is.EqualTo("StorageSaveResultAlreadyDelivered"));
            Assert.That(callbacks, Is.EqualTo(1));
            Assert.That(game.Save.ReconcileOfflineWrite(game.Binding, file).Diagnostic.Code, Is.EqualTo("StoragePublicationTicketMismatch"));
            Assert.That(game.Admission.IsActiveTicket(newer.Ticket.Operation), Is.True);
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(live.Gameplay.State.Balance, Is.EqualTo(adopted.Basis.Candidate.Payload.State.Balance));
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(game.Port.CleanupCalls, Is.Zero);
            Assert.That(test.Publications, Is.EqualTo(1));
            Assert.That(test.Rotations, Is.EqualTo(1));
        }

        [Test]
        public void RejectedWriteKeepsItsCleanupErrorAndResidualUntilCleanObservation()
        {
            var test = new Fixture();
            var game = test.Game;
            var current = game.Port.Stored(StorageFileId.Current);
            var backup = game.Port.Stored(StorageFileId.PreviousNormal);
            var live = game.Session.Current;
            game.Port.PublishOverride = (_, _) => StorageMutationResult.NotApplied(new FeatureDiagnostic("InjectedRejection", "storage.publish"));
            game.Port.CleanupOverride = (_, _) => StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("InjectedCleanupFailure", "storage.temporary"));
            var outcome = game.Save.PublishOfflineWrite(game.Save.StageOfflineSettlement(test.Candidate));
            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo("InjectedRejection"));
            Assert.That(outcome.Cleanup.Diagnostic.Code, Is.EqualTo("InjectedCleanupFailure"));
            Assert.That(outcome.ReleaseDiagnostic, Is.Null);
            var held = game.Save.ReconcileOfflineWrite(game.Binding, outcome);
            Assert.That(held.Diagnostic, Is.Not.Null);
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), game.Port.Stored(outcome.TemporaryFile).CopyBytes());
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "still held").Diagnostic.Code, Is.EqualTo("StorageRecoveryEvidenceHeld"));
            game.Port.Remove(outcome.TemporaryFile);

            var resolved = game.Save.ReconcileOfflineWrite(game.Binding, outcome);
            Assert.That(resolved.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(resolved.Diagnostic, Is.Null);
            Assert.That(resolved.Confirmed, Is.Null);
            Assert.That(game.Port.CleanupCalls, Is.EqualTo(1));
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(test.Publications, Is.Zero);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "after clean reread").Status, Is.EqualTo(AdmissionStatus.Started));
        }

        [Test]
        public void OutOfOrderReportsKeepOriginalReceiptsAndCannotCompleteTheNewerTicket()
        {
            var test = new Fixture();
            var game = test.Game;
            var first = Valid(game.Save.AdoptOfflineWrite(test.Publish()));
            var start = test.Candidate.Queue.Settlement.Head.Range.Allocation.Evidence.Start;
            var eligible = game.Save.EvaluateOfflineInterval(game.Binding, game.Session.Current.Gameplay.State.Stamp,
                first.Basis, first.Receipt.Span.IntervalOrdinal, game.Policy, start);
            var remainder = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(eligible)));
            var next = Valid(game.Save.PrepareOfflineSettlement(game.Binding, game.Session.Current.Gameplay.State.Stamp,
                remainder, remainder.Consumed, ExactValue.One));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, next));
            var second = Valid(game.Save.AdoptOfflineWrite(test.Publish(write)));
            var newer = game.Admission.Request(game.Binding, OperationKind.Save, "current write");
            Assert.That(newer.Status, Is.EqualTo(AdmissionStatus.Started));
            var live = game.Session.Current;
            var current = game.Port.Stored(StorageFileId.Current);
            var backup = game.Port.Stored(StorageFileId.PreviousNormal);
            var delivered = new List<Guid>();

            var newerResult = Valid(game.Save.ReportOfflineSettlement(second, value => delivered.Add(value.OperationId)));
            var olderResult = Valid(game.Save.ReportOfflineSettlement(first, value =>
            {
                delivered.Add(value.OperationId);
                Assert.That(game.Save.ReportOfflineSettlement(first, _ => Assert.Fail()).Error.Code, Is.EqualTo("StorageSaveReportingInProgress"));
            }));
            Assert.That(newerResult.Notified, Is.True);
            Assert.That(olderResult.Notified, Is.True);
            Assert.That(olderResult.Settlement.Receipt.GenerationId, Is.EqualTo(first.Receipt.GenerationId));
            Assert.That(newerResult.Settlement.Receipt.GenerationId, Is.EqualTo(second.Receipt.GenerationId));
            Assert.That(newerResult.Settlement.Receipt.Span.From, Is.EqualTo(olderResult.Settlement.Receipt.Span.To));
            CollectionAssert.AreEqual(new[] { second.OperationId, first.OperationId }, delivered);
            Assert.That(game.Save.ReportOfflineSettlement(first, _ => Assert.Fail()).Error.Code, Is.EqualTo("StorageSaveResultAlreadyDelivered"));
            Assert.That(game.Admission.IsActiveTicket(newer.Ticket.Operation), Is.True);
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(test.Publications, Is.EqualTo(2));
            Assert.That(test.Rotations, Is.EqualTo(2));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeliveryFailureOrReplacementDoesNotReplayAConfirmedSettlement(bool replaced)
        {
            var test = new Fixture();
            var game = test.Game;
            var adopted = Valid(game.Save.AdoptOfflineWrite(test.Publish()));
            var live = game.Session.Current;
            var current = game.Port.Stored(StorageFileId.Current);
            var backup = game.Port.Stored(StorageFileId.PreviousNormal);
            Scenario replacement = null;
            SessionReadSnapshot replacementProgress = null;
            if (replaced)
            {
                replacement = new Scenario(game.Binding.Source);
                replacementProgress = replacement.Session.Current;
                Valid(game.Admission.Bind(game.Binding.Owner, replacement.Session, replacement.Binding.Source, true, out _));
            }
            int callbacks = 0;
            var delivered = Valid(game.Save.ReportOfflineSettlement(adopted, _ => { callbacks++; throw new InvalidOperationException(); }));
            Assert.That(delivered.Notified, Is.False);
            Assert.That(callbacks, Is.EqualTo(replaced ? 0 : 1));
            Assert.That(delivered.NotificationError == null, Is.EqualTo(replaced));
            if (!replaced) { Assert.That(delivered.NotificationError.TargetId, Is.EqualTo(adopted.OperationId.ToString("N"))); }
            Assert.That(delivered.Settlement.Acquired, Is.EqualTo(adopted.Acquired));
            Assert.That(game.Save.ReportOfflineSettlement(adopted, _ => Assert.Fail()).IsValid, Is.False);
            Assert.That(game.Session.Current, Is.SameAs(live));
            if (replaced) { Assert.That(replacement.Session.Current, Is.SameAs(replacementProgress)); }
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(test.Publications, Is.EqualTo(1));
            Assert.That(test.Rotations, Is.EqualTo(1));
        }

        private sealed class Fixture
        {
            internal Fixture()
            {
                var settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
                Game = settlement.Game;
                Candidate = OfflineSettlementWriteTests.Prepare(settlement);
                Game.Session.Published += _ => Publications++;
                ConfigureStaging(Game);
                Game.Port.PublishOverride = (lease, request) =>
                {
                    Rotations++;
                    return Rotate(Game, lease, request);
                };
            }

            internal Scenario Game { get; }
            internal OfflineSettlementWriteCandidate Candidate { get; }
            internal int Publications { get; private set; }
            internal int Rotations { get; private set; }
            internal SessionProgressSave.OfflinePublicationOutcome Publish(OfflineSettlementWriteCandidate write = null) =>
                Game.Save.PublishOfflineWrite(Game.Save.StageOfflineSettlement(write ?? Candidate));
        }
    }
}
