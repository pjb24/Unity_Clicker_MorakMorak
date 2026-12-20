using System.Linq;
using System.Numerics;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementCandidateTests
    {
        [Test]
        public void StagedProjectionCarriesFactsAndRemainingApprovalBehindRunningFence()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var session = test.Game.Session;
            var before = session.Current;
            Assert.That(before.Gameplay.Facts.ProductionAcquired, Is.EqualTo(N("2")));
            test.Game.Clock.Counter += 3;
            Assert.That(session.Observe().IsSuccessful, Is.True);
            int published = 0;
            session.Published += _ => published++;
            var candidate = Valid(Prepare(test, ExactValue.One));

            Assert.That(candidate.Projection.GameplayRevision, Is.EqualTo(before.Gameplay.State.Stamp.Revision + 1));
            Assert.That(candidate.Projection.Deltas.Single().Produced, Is.EqualTo(ExactValue.One));
            Assert.That(candidate.Projection.Deltas.Single().CompletedUnitCycles, Is.EqualTo(new BigInteger(3)));
            Assert.That(candidate.Projection.Facts.ProductionAcquired, Is.EqualTo(N("3")));
            Assert.That(candidate.Projection.State.Balance, Is.EqualTo(N("3")));
            Assert.That(candidate.Projection.Facts.TapCount, Is.EqualTo(before.Gameplay.Facts.TapCount));
            Assert.That(candidate.Projection.Facts.PurchaseSpent, Is.EqualTo(before.Gameplay.Facts.PurchaseSpent));
            Assert.That(candidate.Projection.ConfirmedOfflineSeconds, Is.EqualTo(ExactValue.Zero));
            Assert.That(candidate.Projection.ConsumedOfflineSeconds, Is.EqualTo(ExactValue.One));
            Assert.That(candidate.ReceiptTime.ActivePlay, Is.EqualTo(N("6")));
            Assert.That(candidate.ReceiptTime.Simulation, Is.EqualTo(N("7")));
            Assert.That(candidate.ReceiptFence, Is.EqualTo(1));
            Assert.That(candidate.ReceiptTime.Pending.Single().Receipt, Is.EqualTo(2));
            Assert.That(candidate.UnnumberedRanges.Single().ResumeFrom, Is.EqualTo(ExactValue.One));
            Assert.That(candidate.UnnumberedRanges.Single().ApprovedSpan.To, Is.EqualTo(N("4")));
            Assert.That(candidate.NextIntervalConsumed, Is.EqualTo(ExactValue.One));
            Assert.That(candidate.Basis.ReadVersion, Is.EqualTo(test.Game.Port.Stored(StorageFileId.Current).State.Version));
            Assert.That(candidate.Head.Range.Allocation.Policy, Is.SameAs(test.Game.Policy));

            var revalidated = Valid(test.Game.Save.RevalidateOfflineSettlement(test.Game.Binding, candidate));
            Assert.That(revalidated.Projection.Facts.ProductionAcquired, Is.EqualTo(candidate.Projection.Facts.ProductionAcquired));
            Assert.That(Valid(Prepare(test, N("4"))).UnnumberedRanges, Is.Empty);
            Assert.That(published, Is.Zero);
            test.AssertUnchanged(before);
        }

        [TestCase("3/2", "7/2", "5/2", false)]
        [TestCase("2", "4", "0", true)]
        public void RecordedApprovalSeparatesConfirmedWeightedPayoutFromTheNewDelta(string duration, string next, string offset, bool finished)
        {
            var source = OfflineIntervalEligibilityTests.Source();
            var test = new OfflineIntervalEligibilityTests.Scenario(source);
            var original = ProgressSaveRestoreValidationTests.Running(source);
            var p = original.Payload;
            var observation = new ProgressSaveObservation(0, ProgressSaveObservation.Measurement.Measured, 0, null);
            var start = test.Observe(source, new ProgressSaveEnvelope(original.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts,
                p.Time, observation, new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(p.Capture.GameplayRevision, 0), p.Ledger)));
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Closed(source));
            var evidence = test.Evaluate(basis, start);
            var allocation = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(evidence)));
            var before = test.Session.Current;
            var candidate = Valid(test.Save.PrepareOfflineSettlement(test.Binding, before.Gameplay.State.Stamp, allocation, N("2"), N(duration)));
            var confirmedReceipt = basis.File.Original.Payload.Ledger.Receipts.Single();

            Assert.That(confirmedReceipt.AutomationDeltas.Single().Produced, Is.EqualTo(N("1/4")));
            Assert.That(before.Gameplay.Facts.ProductionAcquired, Is.EqualTo(N("3/4")));
            Assert.That(candidate.Projection.ConfirmedOfflineSeconds, Is.EqualTo(N("2")));
            Assert.That(candidate.Projection.Deltas.Single().Produced, Is.EqualTo(N("3/2")));
            Assert.That(candidate.Projection.Facts.ProductionAcquired, Is.EqualTo(N("9/4")));
            Assert.That(candidate.Projection.Facts.Automations.Single(row => row.ContentId == "automation-0001").CompletedUnitCycles,
                Is.EqualTo(new BigInteger(5)));
            Assert.That(candidate.NextIntervalConsumed, Is.EqualTo(N(next)));
            Assert.That(candidate.ReceiptTime.ActivePlay, Is.EqualTo(N("4")));
            Assert.That(candidate.ReceiptTime.HeadConsumed, Is.EqualTo(N(offset)));
            Assert.That(candidate.ReceiptTime.LastCompletedReceipt, Is.EqualTo(finished ? 1 : 0));
            Assert.That(candidate.ReceiptTime.Pending.Count, Is.EqualTo(finished ? 0 : 1));
            Assert.That(candidate.UnnumberedRanges, Is.Empty);
            Assert.That(test.Session.Current, Is.SameAs(before));
            Assert.That(basis.File.Original.Payload.Ledger.Intervals.Single().Consumed, Is.EqualTo(N("2")));
        }

        [Test]
        public void RevalidationRejectsChangedPendingEvenAtTheSameGameplayRevision()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("1", "1");
            var candidate = Valid(Prepare(test, ExactValue.One));
            var before = test.Game.Session.Current;
            test.Game.Clock.Counter += 3;
            Assert.That(test.Game.Session.Observe().IsSuccessful, Is.True);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            var rejected = test.Game.Save.RevalidateOfflineSettlement(test.Game.Binding, candidate);
            Assert.That(rejected.Error.Code, Is.EqualTo("StaleOfflineSettlement"));
            Assert.That(rejected.Value, Is.Null);
            Assert.That(Valid(Prepare(test, ExactValue.One)).ReceiptTime.Pending.Single().Receipt, Is.EqualTo(2));
            test.AssertUnchanged(before);
        }

        [TestCase("binding", "StaleOfflineSettlement")]
        [TestCase("file", "StorageObservationChanged")]
        [TestCase("budget", "OperationBudgetExceeded")]
        public void RevalidationRejectsChangedContextSourceOrBudget(string fault, string code)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("1", "1");
            var measured = new NumericBudget();
            var candidate = Valid(Prepare(test, ExactValue.One, measured));
            var before = test.Game.Session.Current;
            var binding = test.Game.Binding;
            var budget = new NumericBudget();
            if (fault == "binding")
            {
                binding = new SessionOfflineProductionCalculationTests.Fixture("1", "1").Game.Binding;
            }
            if (fault == "file") { test.Game.Port.Put(StorageFileId.Current, new byte[] { 42 }); }
            if (fault == "budget")
            {
                int available = measured.Operations - 1;
                while (budget.Operations < NumericBudget.MaximumOperations - available) { budget.Consume(); }
            }
            var rejected = test.Game.Save.RevalidateOfflineSettlement(binding, candidate, budget);
            Assert.That(rejected.Error.Code, Is.EqualTo(code));
            Assert.That(rejected.Value, Is.Null);
            Assert.That(test.Game.Session.Current, Is.SameAs(before));
            Assert.That(test.Allocation.Consumed, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void CandidateFactsAreValidatedWithoutChangingTheRunningValidationContract()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("0", "1");
            var live = test.Game.Session.Current.Gameplay;
            var candidate = Valid(Prepare(test, ExactValue.One));
            Assert.That(candidate.Projection.Deltas.Single().CompletedUnitCycles, Is.EqualTo(new BigInteger(3)));
            Assert.That(candidate.Projection.Deltas.Single().Produced, Is.EqualTo(ExactValue.Zero));

            var projected = candidate.Projection;
            var state = new GameStateSnapshot(live.State.Stamp, projected.State.ResourceId, projected.State.Balance, projected.State.Automations);
            var facts = projected.Facts;
            var detachedFacts = new FactSnapshot(live.Facts.Stamp, facts.ResourceId, facts.TapCount, facts.TapAcquired,
                facts.ProductionAcquired, facts.TotalAcquired, facts.PurchaseSpent, facts.Automations, live.Facts.RestoreEvidence);
            var source = test.Game.Binding.Source;
            var catalog = new PrototypeSupplyTestData().Configuration.Catalog;
            var validator = new GameplayStateValidator(catalog, source.Definition.Policy, source.Provenance.DefinitionIdentity);
            Assert.That(validator.Validate(state, detachedFacts, new NumericBudget()).Error.Code, Is.EqualTo("InconsistentGameState"));
            Assert.That(validator.Validate(live.State, live.Facts, new NumericBudget()).IsValid, Is.True);
        }

        private static FeatureValidationResult<OfflineSettlementCandidate> Prepare(SessionOfflineProductionCalculationTests.Fixture test,
            ExactValue duration, NumericBudget budget = null) =>
            test.Game.Save.PrepareOfflineSettlement(test.Game.Binding, test.Game.Session.Current.Gameplay.State.Stamp,
                test.Allocation, ExactValue.Zero, duration, budget);
    }
}
