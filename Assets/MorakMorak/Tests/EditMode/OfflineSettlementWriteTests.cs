using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementWriteTests
    {
        [Test]
        public void RoundTripBindsNewReceiptStateTimeAndSuccessorWithoutPublishing()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var live = test.Game.Session.Current;
            var write = Prepare(test);
            var confirmed = write.Queue.Boundary.Basis.File.Original.Payload.Ledger;
            var decoded = Valid(test.Game.Save.ValidateOfflineSettlementWrite(write, write.CopyBytes()));
            var payload = decoded.Payload;
            var receipt = payload.Ledger.Receipts.Single();
            Assert.That(write.ExpectedCurrentVersion, Is.EqualTo(test.Game.Port.Stored(StorageFileId.Current).State.Version));
            Assert.That(payload.Ledger.ParentGenerationId, Is.EqualTo(confirmed.GenerationId));
            Assert.That(payload.Ledger.GenerationSequence, Is.EqualTo(confirmed.GenerationSequence + 1));
            Assert.That(receipt.GenerationId, Is.EqualTo(payload.Ledger.GenerationId));
            Assert.That(receipt.GameplayRevision, Is.EqualTo(payload.Capture.GameplayRevision));
            Assert.That(receipt.Span.From, Is.EqualTo(ExactValue.Zero));
            Assert.That(receipt.Span.To, Is.EqualTo(ExactValue.One));
            Assert.That(receipt.AutomationDeltas.Single().Produced, Is.EqualTo(ExactValue.One));
            Assert.That(payload.State.Balance, Is.EqualTo(N("3")));
            Assert.That(payload.Facts.ProductionAcquired, Is.EqualTo(N("3")));
            Assert.That(payload.Time.Simulation, Is.EqualTo(N("7")));
            Assert.That(payload.Ledger.Intervals.Single().Consumed, Is.EqualTo(ExactValue.One));
            var copied = write.CopyBytes();
            copied[0] ^= 1;
            Assert.That(write.CopyBytes()[0], Is.Not.EqualTo(copied[0]));
            test.AssertUnchanged(live);
        }

        [TestCase("parent")]
        [TestCase("generation")]
        [TestCase("duplicate")]
        [TestCase("missing")]
        [TestCase("overlap")]
        [TestCase("amount")]
        [TestCase("cycles")]
        [TestCase("simulation")]
        [TestCase("consistent-amount")]
        [TestCase("lifecycle")]
        public void AChangedPayloadCannotPassSettlementWriteValidation(string fault)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            var live = test.Game.Session.Current;
            var write = Prepare(test);
            var p = write.Envelope.Payload;
            var ledger = p.Ledger;
            var receipt = ledger.Receipts.Single();
            var receipts = ledger.Receipts;
            var state = p.State;
            var facts = p.Facts;
            var time = p.Time;
            var lifecycle = p.Lifecycle;
            if (fault == "duplicate") { receipts = new[] { receipt, receipt }; }
            if (fault == "missing") { receipts = Array.Empty<SettlementReceipt>(); }
            if (fault == "overlap")
            {
                var shortReceipt = new SettlementReceipt(new ProgressSaveTime.OfflineSpan(receipt.Span.IntervalOrdinal, ExactValue.Zero, N("1/2")),
                    receipt.GenerationId, receipt.GameplayRevision, Array.Empty<ProductionDelta>());
                receipts = new[] { shortReceipt, receipt };
            }
            if (fault == "amount" || fault == "cycles" || fault == "consistent-amount")
            {
                var delta = receipt.AutomationDeltas.Single();
                var changed = new ProductionDelta(delta.ContentId, fault == "cycles" ? delta.CompletedUnitCycles + 1 : delta.CompletedUnitCycles,
                    fault == "cycles" ? delta.Produced : N("2"));
                receipts = new[] { new SettlementReceipt(receipt.Span, receipt.GenerationId, receipt.GameplayRevision, new[] { changed }) };
                if (fault == "consistent-amount")
                {
                    state = new ProgressSaveState(state.ResourceId, N("4"), state.Automations);
                    facts = new ProgressSaveFacts(facts.ResourceId, facts.TapCount, facts.TapAcquired, N("4"), N("14"), facts.PurchaseSpent,
                        facts.Automations.Select(row => row.ContentId == delta.ContentId
                            ? new AutomationFacts(row.ContentId, row.Purchases, row.Spent, N("4"), row.CompletedUnitCycles) : row));
                }
            }
            if (fault == "simulation")
            {
                time = new ProgressSaveTime(time.ActivePlay, N("8"), time.LastCompletedReceipt, time.HeadConsumed, time.Pending);
            }
            if (fault == "lifecycle")
            {
                lifecycle = new ProgressSaveLifecycle(lifecycle.Paused, lifecycle.Suspended, lifecycle.Closed, lifecycle.TimeFaulted,
                    lifecycle.WallStartUtcTicks, "ModifiedDiagnostic", lifecycle.ExcludedWallDuration);
            }
            ledger = new ProgressSaveLedger(ledger.LineageId, fault == "generation" ? ledger.ParentGenerationId : ledger.GenerationId,
                ledger.GenerationSequence, fault == "parent" ? Guid.NewGuid().ToString("N") : ledger.ParentGenerationId,
                ledger.NextIntervalOrdinal, ledger.Checkpoint, ledger.PriorGenerations, ledger.Intervals, receipts);
            var changedEnvelope = new ProgressSaveEnvelope(write.Envelope.Header, new ProgressSavePayload(p.Provenance, state, facts,
                time, p.Observation, lifecycle, p.Capture, ledger));
            var bytes = Valid(new ProgressSaveDocumentWriter().Encode(changedEnvelope));
            var result = test.Game.Save.ValidateOfflineSettlementWrite(write, bytes);
            Assert.That(result.Value, Is.Null);
            if (fault == "lifecycle") { Assert.That(result.Error.Code, Is.EqualTo("OfflineSettlementPayloadMismatch")); }
            if (fault == "consistent-amount") { Assert.That(result.Error.Field, Does.StartWith("#/payload/ledger/receipts")); }
            test.AssertUnchanged(live);
        }

        [Test]
        public void ExistingReceiptRemainsAndNormalWriteCannotAddSettlementHistory()
        {
            var source = Source();
            var test = new Scenario(source);
            var original = Running(source);
            var p = original.Payload;
            var observation = new ProgressSaveObservation(0, ProgressSaveObservation.Measurement.Measured, 0, null);
            var start = test.Observe(source, new ProgressSaveEnvelope(original.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts,
                p.Time, observation, new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(p.Capture.GameplayRevision, 0), p.Ledger)));
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Closed(source));
            var allocation = Valid(OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(test.Evaluate(basis, start))));
            var live = test.Session.Current;
            var settlement = Valid(test.Save.PrepareOfflineSettlement(test.Binding, live.Gameplay.State.Stamp, allocation, N("2"), N("3/2")));
            var write = Valid(test.Save.PrepareOfflineSettlementWrite(test.Binding, settlement));
            var predecessor = basis.File.Original;
            var copied = write.Envelope.Payload.Ledger.Receipts;
            Assert.That(copied[0], Is.SameAs(predecessor.Payload.Ledger.Receipts.Single()));
            Assert.That(copied.Count, Is.EqualTo(2));
            Assert.That(copied[1].Span.From, Is.EqualTo(N("2")));
            Assert.That(copied[1].Span.To, Is.EqualTo(N("7/2")));

            var catalog = new PrototypeSupplyTestData().Configuration.Catalog;
            var gameplay = new GameplayStateValidator(catalog, source.Definition.Policy, source.Provenance.DefinitionIdentity);
            var validator = new ProgressSaveRestoreValidator();
            Assert.That(validator.ValidateNormalWrite(write.Envelope, gameplay, live.Gameplay.State.Stamp.Evaluation,
                new ProgressSaveValidationWork(), predecessor).IsValid, Is.False);
            var previous = predecessor.Payload;
            var old = previous.Ledger;
            var successor = write.Envelope.Payload.Ledger;
            var ledger = new ProgressSaveLedger(old.LineageId, successor.GenerationId, successor.GenerationSequence, old.GenerationId,
                old.NextIntervalOrdinal, old.Checkpoint, successor.PriorGenerations, old.Intervals, old.Receipts);
            var normal = new ProgressSaveEnvelope(predecessor.Header, new ProgressSavePayload(previous.Provenance, previous.State, previous.Facts,
                previous.Time, previous.Observation, previous.Lifecycle, previous.Capture, ledger));
            Assert.That(validator.ValidateNormalWrite(normal, gameplay, live.Gameplay.State.Stamp.Evaluation,
                new ProgressSaveValidationWork(), predecessor).IsValid, Is.True);
            Assert.That(test.Session.Current, Is.SameAs(live));
        }

        internal static OfflineSettlementWriteCandidate Prepare(SessionOfflineProductionCalculationTests.Fixture test)
        {
            var settlement = Valid(test.Game.Save.PrepareOfflineSettlement(test.Game.Binding, test.Game.Session.Current.Gameplay.State.Stamp,
                test.Allocation, ExactValue.Zero, ExactValue.One));
            return Valid(test.Game.Save.PrepareOfflineSettlementWrite(test.Game.Binding, settlement));
        }
    }
}
