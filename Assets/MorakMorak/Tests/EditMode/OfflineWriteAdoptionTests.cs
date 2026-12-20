using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineWriteAdoptionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void VerifiedSettlementAppliesOnceAndReturnsTheExactReceiptAfterPublication(bool observerThrows)
        {
            var test = new Fixture();
            var game = test.Game;
            var original = game.Session.Current;
            int notifications = 0;
            if (observerThrows) { game.Session.Published += _ => throw new InvalidOperationException(); }
            game.Session.Published += snapshot =>
            {
                notifications++;
                Assert.That(snapshot, Is.SameAs(game.Session.Current));
                Assert.That(snapshot.Gameplay.State.Balance, Is.EqualTo(test.Candidate.Envelope.Payload.State.Balance));
            };
            var file = test.Publish();
            Assert.That(game.Session.Current, Is.SameAs(original));
            Assert.That(notifications, Is.Zero);
            game.Port.ReadOverride = _ =>
            {
                Assert.That(game.Save.AdoptOfflineWrite(file).Error.Code, Is.EqualTo("OfflineAdoptionAlreadyAttempted"));
                return null;
            };
            var adopted = Valid(game.Save.AdoptOfflineWrite(file));

            var confirmed = file.ConfirmedEnvelope.Payload;
            var current = game.Session.Current;
            Assert.That(current.Gameplay.State.Stamp.SameExecution(original.Gameplay.State.Stamp), Is.True);
            Assert.That(current.Gameplay.State.Stamp.Revision, Is.EqualTo(original.Gameplay.State.Stamp.Revision + 1));
            Assert.That(current.Gameplay.Facts.ProductionAcquired, Is.EqualTo(confirmed.Facts.ProductionAcquired));
            Assert.That(current.ActivePlay, Is.EqualTo(confirmed.Time.ActivePlay));
            Assert.That(current.Simulation, Is.EqualTo(confirmed.Time.Simulation));
            Assert.That(adopted.Receipt, Is.SameAs(file.ConfirmedReceipt));
            Assert.That(adopted.Acquired, Is.EqualTo(test.Candidate.Queue.Settlement.Projection.Production.Acquired));
            Assert.That(adopted.Basis.ReadVersion, Is.EqualTo(file.ConfirmedVersion));
            Assert.That(adopted.Notifications.Count, Is.EqualTo(observerThrows ? 1 : 0));
            Assert.That(game.Save.AdoptOfflineWrite(file).IsValid, Is.False);
            Assert.That(game.Save.DeferOfflineAdoption(file), Is.False);
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(game.Session.Current, Is.SameAs(current));
        }

        [Test]
        public void PartialSettlementContinuesFromItsNewNumberedHeadAndConfirmedBaseline()
        {
            var test = new Fixture();
            var game = test.Game;
            var first = Valid(game.Save.AdoptOfflineWrite(test.Publish()));
            var originalAllocation = test.Candidate.Queue.Settlement.Head.Range.Allocation;
            var eligible = game.Save.EvaluateOfflineInterval(game.Binding, game.Session.Current.Gameplay.State.Stamp, first.Basis,
                first.Receipt.Span.IntervalOrdinal, game.Policy, originalAllocation.Evidence.Start);
            var remainder = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(eligible)));
            Assert.That(remainder.Consumed, Is.EqualTo(first.Receipt.Span.To));
            var head = Valid(game.Save.PrepareOfflineHead(game.Binding, game.Session.Current.Gameplay.State.Stamp, remainder, remainder.Consumed, ExactValue.One));
            Assert.That(head.Receipt, Is.EqualTo(first.Basis.Candidate.Payload.Time.Pending[0].Receipt));
            var settlement = Valid(game.Save.PrepareOfflineSettlement(game.Binding, game.Session.Current.Gameplay.State.Stamp,
                remainder, remainder.Consumed, ExactValue.One));
            var write = Valid(game.Save.PrepareOfflineSettlementWrite(game.Binding, settlement));
            var second = Valid(game.Save.AdoptOfflineWrite(game.Save.PublishOfflineWrite(game.Save.StageOfflineSettlement(write))));

            Assert.That(second.Receipt.Span.From, Is.EqualTo(first.Receipt.Span.To));
            Assert.That(second.Receipt.Span.To, Is.EqualTo(N("2")));
            Assert.That(second.Basis.Candidate.Payload.Ledger.Receipts.Count, Is.EqualTo(2));
            Assert.That(second.Basis.Candidate.Payload.Time.HeadConsumed, Is.EqualTo(N("2")));
            Assert.That(game.Session.Current.Gameplay.State.Balance, Is.EqualTo(second.Basis.Candidate.Payload.State.Balance));
        }

        [TestCase("not-applied", "OfflineFileConfirmationRequired")]
        [TestCase("unknown", "OfflineFileConfirmationRequired")]
        [TestCase("stale-head", "StaleOfflineSettlement")]
        [TestCase("changed-current", "StorageObservationChanged")]
        [TestCase("budget", "OperationBudgetExceeded")]
        [TestCase("replaced-session", "StaleOfflineSettlement")]
        [TestCase("capability-lost", "StorageCapabilityUnavailable")]
        public void UnconfirmedOrMismatchedResultsPreserveLiveValues(string fault, string expected)
        {
            var test = new Fixture();
            var game = test.Game;
            if (fault == "not-applied")
            {
                game.Port.PublishOverride = (_, _) => StorageMutationResult.NotApplied(new FeatureDiagnostic("InjectedRejection", "storage.publish"));
            }
            if (fault == "unknown") { game.Port.PublishOverride = (_, _) => throw new TimeoutException(); }
            var file = game.Save.PublishOfflineWrite(game.Save.StageOfflineSettlement(test.Candidate));
            if (fault == "capability-lost") { game.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }
            if (fault == "stale-head") { Assert.That(game.Session.Observe().IsSuccessful, Is.True); }
            if (fault == "changed-current") { game.Port.Put(StorageFileId.Current, new byte[] { 7 }); }
            Binding replacementBinding = null;
            if (fault == "replaced-session")
            {
                var replacement = new Scenario(game.Binding.Source);
                replacementBinding = Valid(game.Admission.Bind(game.Binding.Owner, replacement.Session, replacement.Binding.Source, true, out _));
            }
            var budget = new NumericBudget();
            if (fault == "budget") { while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); } }
            var live = game.Session.Current;
            var bytes = game.Port.Stored(StorageFileId.Current).CopyBytes();
            int notifications = 0;
            game.Session.Published += _ => notifications++;

            var rejected = game.Save.AdoptOfflineWrite(file, budget);
            Assert.That(rejected.Error.Code, Is.EqualTo(expected));
            Assert.That(rejected.Value, Is.Null);
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(notifications, Is.Zero);
            CollectionAssert.AreEqual(bytes, game.Port.Stored(StorageFileId.Current).CopyBytes());
            if (file.Status == PublicationStatus.WriteConfirmed)
            {
                Assert.That(game.Admission.Request(replacementBinding ?? game.Binding, OperationKind.Save, "recapture").Diagnostic.Code,
                    Is.EqualTo("StorageRecoveryEvidenceHeld"));
            }
        }

        [Test]
        public void ConfirmedCompactionUpdatesTheBaselineWithoutPublishingOrPaying()
        {
            var source = Source();
            var game = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(game, source, OfflineHistoryCompactionTests.Completed(game, source));
            var write = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis));
            ConfigureStaging(game);
            game.Port.PublishOverride = (lease, request) => Rotate(game, lease, request);
            var live = game.Session.Current;
            int notifications = 0;
            game.Session.Published += _ => notifications++;
            var adopted = Valid(game.Save.AdoptOfflineWrite(game.Save.PublishOfflineWrite(game.Save.StageOfflineHistoryCompaction(write))));

            Assert.That(adopted.Receipt, Is.Null);
            Assert.That(adopted.Acquired, Is.Null);
            Assert.That(adopted.Basis.ReadVersion, Is.EqualTo(write.Version));
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(notifications, Is.Zero);
            var next = game.Admission.Request(game.Binding, OperationKind.Save, "after compaction");
            Assert.That(next.Status, Is.EqualTo(AdmissionStatus.Started));
            Valid(game.Save.Seal(next.Ticket, StoragePublishMode.Rotate, adopted.Basis));
        }

        private sealed class Fixture
        {
            private readonly SessionOfflineProductionCalculationTests.Fixture _settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");

            internal Fixture()
            {
                Candidate = OfflineSettlementWriteTests.Prepare(_settlement);
                ConfigureStaging(Game);
                Game.Port.PublishOverride = (lease, request) => Rotate(Game, lease, request);
            }

            internal Scenario Game => _settlement.Game;
            internal OfflineSettlementWriteCandidate Candidate { get; }

            internal SessionProgressSave.OfflinePublicationOutcome Publish()
            {
                var file = Game.Save.PublishOfflineWrite(Game.Save.StageOfflineSettlement(Candidate));
                Assert.That(file.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                return file;
            }
        }
    }
}
