using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.ProgressSaveGameplayValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveRestoreValidationTests
    {
        private const string First = "automation-0001";
        private const string Second = "automation-0002";
        private const string LedgerPath = "#/payload/ledger";
        private const string PendingPath = "#/payload/time/pending";
        private static readonly string GenerationOne = new string('2', 32);
        private static readonly string GenerationTwo = new string('3', 32);
        private static readonly ExactValue Two = ExactValue.Create(2, 1);
        private static readonly ExactValue Four = ExactValue.Create(4, 1);
        private static readonly ExactValue Quarter = ExactValue.Create(1, 4);
        private static readonly ExactValue Half = ExactValue.Create(1, 2);
        private static readonly ExactValue MixedProduction = ExactValue.Create(3, 4);

        [Test]
        public void ValidateRestore_RunningGenesisPreservesSourceBytesAndLiveSession()
        {
            var source = Source();
            var candidate = Running(source);
            var live = new GameSessionTestData().Session;
            var published = live.Current;
            var progress = GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(candidate));
            var originalBytes = (byte[])progress.Clone();
            var work = new ProgressSaveValidationWork();
            var owner = candidate.Header.Owner;
            var read = new ProgressSaveDocumentReader().ReadEnvelope(progress, owner, owner, work);
            var gate = new ProgressSaveCompatibility();
            var result = gate.ValidateRestore(gate.Evaluate(read, owner, source, source, true, work));

            Assert.That(result.Value, Is.SameAs(read.Value));
            Assert.That(result.Value.Payload.Time.Pending[0].Context.Revision, Is.Zero);
            Assert.That(result.Value.Payload.Capture.GameplayRevision, Is.EqualTo(4));
            Assert.That(result.Value.Payload.Observation.UtcTicks, Is.Zero);
            CollectionAssert.AreEqual(originalBytes, progress);
            Assert.That(live.Current, Is.SameAs(published));
        }

        [TestCase("observation-revision", "InconsistentSaveCapture", "#/payload/capture/observationRevision")]
        [TestCase("future-context", "InconsistentSaveCapture", PendingPath + "/0/context/revision")]
        [TestCase("foreign-context", "InconsistentSaveCapture", PendingPath + "/0/context/definitionIdentity")]
        [TestCase("utc-null", "InvalidSaveProvenance", "#/payload/observation/utcTicks")]
        [TestCase("foreground-wall", "InvalidSaveProvenance", "#/payload/lifecycle/wallStartUtcTicks")]
        [TestCase("receipt-skip", "InvalidTimeSequence", PendingPath + "/0/receipt")]
        [TestCase("head-at-end", "InvalidProgress", "#/payload/time/headConsumed")]
        [TestCase("axes", "InconsistentGameTime", "#/payload/time/simulation")]
        public void ValidateRestore_BlocksInvalidCapturedTime(string fault, string code, string field)
        {
            var source = Source();
            var candidate = Running(source, fault);
            var live = new GameSessionTestData().Session;
            var published = live.Current;

            AssertFailure(Validate(candidate, source), code, field);
            Assert.That(candidate.Payload.Time.Pending.Count, Is.EqualTo(1));
            Assert.That(live.Current, Is.SameAs(published));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ValidateRestore_UsesVerifiedHistoryToReconcileMixedPayoutAndConsumedTime(bool compacted)
        {
            var source = Source();
            var candidate = Offline(source, compacted ? "compacted" : null);
            var confirmed = Offline(source, compacted ? "compacted" : null);
            var compatibility = new ProgressSaveCompatibility();
            var accepted = compatibility.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(candidate), candidate.Header.Owner,
                source, source, true);
            var result = compatibility.ValidateRestore(accepted, confirmed);

            Assert.That(result.Value, Is.SameAs(candidate));
            Assert.That(result.Value.Payload.Facts.ProductionAcquired, Is.EqualTo(MixedProduction));
            Assert.That(result.Value.Payload.Time.Simulation, Is.EqualTo(ExactValue.Create(6, 1)));
            if (!compacted)
            {
                Assert.That(result.Value.Payload.Time.HeadConsumed, Is.EqualTo(ExactValue.One));
                Assert.That(accepted.PendingHeadBlock.Code, Is.EqualTo("FeatureUnavailable"));
            }
        }

        [Test]
        public void ValidateRestore_HoldsHistoryWithoutIndependentEvidence()
        {
            var source = Source();
            var candidate = Offline(source);
            AssertFailure(Validate(candidate, source), "CompatibilityReviewRequired", LedgerPath);
            AssertFailure(Validate(candidate, source, candidate), "CompatibilityReviewRequired", LedgerPath);
        }

        [Test]
        public void ValidateRestore_ClockRollbackClosesAtZeroAndDoesNotAdvanceSimulation()
        {
            var source = Source();
            var envelope = Running(source);
            var original = envelope.Payload;
            var start = new ProgressSaveLedger.Boundary(new string('4', 32), GenerationOne, 0, ProgressSaveLedger.BoundaryRole.Suspend,
                ProgressSaveObservation.Measurement.Measured, TimeSpan.TicksPerSecond, null, false);
            var end = new ProgressSaveLedger.Boundary(new string('5', 32), GenerationOne, 1, ProgressSaveLedger.BoundaryRole.Resume,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var interval = new ProgressSaveLedger.Interval(1, start, end, "ClockRollback", ExactValue.Zero, null,
                Array.Empty<ProgressSaveLedger.DispositionSpan>(), ExactValue.Zero);
            var ledger = new ProgressSaveLedger(original.Ledger.LineageId, GenerationOne, 1, null, 2, original.Ledger.Checkpoint,
                Array.Empty<ProgressSaveLedger.GenerationLink>(), new[] { interval }, Array.Empty<ProgressSaveLedger.SettlementReceipt>());
            var payload = new ProgressSavePayload(original.Provenance, original.State, original.Facts, original.Time, original.Observation,
                original.Lifecycle, original.Capture, ledger);
            var candidate = new ProgressSaveEnvelope(envelope.Header, payload);
            var confirmed = new ProgressSaveEnvelope(envelope.Header, payload);

            Assert.That(Validate(candidate, source, confirmed).Value, Is.SameAs(candidate));
            Assert.That(candidate.Payload.Time.Simulation, Is.EqualTo(Four));
        }

        [TestCase("predecessor", "InconsistentSaveHistory", LedgerPath + "/generationId")]
        [TestCase("foreign-receipt", "InconsistentSaveHistory", LedgerPath + "/receipts/0/generationId")]
        [TestCase("receipt-revision", "InconsistentSaveHistory", LedgerPath + "/receipts/0/gameplayRevision")]
        [TestCase("receipt-overlap", "InvalidOfflineAllocation", LedgerPath + "/receipts/1/span/from")]
        [TestCase("receipt-gap", "InvalidOfflineAllocation", LedgerPath + "/receipts/0/span/from")]
        [TestCase("receipt-target", "InvalidOfflineAllocation", LedgerPath + "/receipts/0/automationDeltas/0/contentId")]
        [TestCase("cursor", "InvalidOfflineAllocation", LedgerPath + "/intervals/0/consumed")]
        [TestCase("raw-duration", "InvalidOfflineAllocation", LedgerPath + "/intervals/0/rawDuration")]
        [TestCase("partition-gap", "InvalidOfflineAllocation", LedgerPath + "/intervals/0/spans/0")]
        [TestCase("wrong-policy", "CompatibilityReviewRequired", LedgerPath + "/intervals/0/policySource")]
        [TestCase("queue-overlap", "OutOfOrder", PendingPath + "/0/offlineSpan/from")]
        [TestCase("queue-short", "OutOfOrder", PendingPath)]
        [TestCase("queue-target", "OutOfOrder", PendingPath + "/0/productionIds")]
        [TestCase("retired-overlap", "InconsistentSaveHistory", LedgerPath + "/intervals/0/ordinal")]
        [TestCase("cycles", "InconsistentGameState", "#/payload/facts/automations/2/completedUnitCycles")]
        [TestCase("payout", "InconsistentGameState", "#/payload/facts/automations/2/produced")]
        [TestCase("confirmed-payout", "InconsistentSaveHistory", LedgerPath + "/receipts/0/automationDeltas/0")]
        public void ValidateRestore_RejectsContradictoryLedgerEvenWhenGameplayTotalsBalance(string fault, string code, string field)
        {
            var source = Source();
            var candidate = Offline(source, fault);
            var confirmed = Offline(source);
            var ledger = candidate.Payload.Ledger;
            var facts = candidate.Payload.Facts;

            AssertFailure(Validate(candidate, source, confirmed), code, field);
            Assert.That(candidate.Payload.Ledger, Is.SameAs(ledger));
            Assert.That(candidate.Payload.Facts, Is.SameAs(facts));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ValidateRestore_UsesBudgetAlreadySpentByReadCompatibilityAndGameplay(bool numeric)
        {
            var source = Source();
            var envelope = Running(source);
            var owner = envelope.Header.Owner;
            var progress = GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));
            var gate = new ProgressSaveCompatibility();
            var baseline = new ProgressSaveValidationWork();
            var reader = new ProgressSaveDocumentReader();
            var warm = gate.Evaluate(reader.ReadEnvelope(progress, owner, owner, baseline), owner, source, source, true, baseline);
            Assert.That(gate.ValidateGameplay(warm).IsValid, Is.True);
            int gameplayVisits = baseline.Visits;
            int gameplayOperations = baseline.NumericOperations;

            var work = new ProgressSaveValidationWork();
            if (numeric)
            {
                for (int index = 0; index < ProgressSaveValidationWork.MaximumNumericOperations - gameplayOperations; index++)
                {
                    work.TakeNumericBatch("#").Consume();
                }
            }
            else
            {
                work.Visit("#", ProgressSaveValidationWork.MaximumVisits - gameplayVisits);
            }

            var accepted = gate.Evaluate(reader.ReadEnvelope(progress, owner, owner, work), owner, source, source, true, work);
            var result = gate.ValidateRestore(accepted);
            AssertFailure(result, "SaveValidationBudgetExceeded", numeric ? PendingPath : "#/payload/capture");
            Assert.That(result.Error.Details, Is.EqualTo(numeric ? "maxNumericPrimitiveOperationsAcrossBatches" : "maxStructuralAndReferenceVisits"));
        }

        internal static ProgressSaveEnvelope Running(ProgressSaveSource source, string fault = null)
        {
            var baseEnvelope = Candidate(source);
            var original = baseEnvelope.Payload;
            var context = new ProgressSaveTime.PendingContext(fault == "foreign-context" ? new string('a', 64)
                : source.Provenance.DefinitionIdentity, fault == "future-context" ? 5 : 0);
            var running = new ProgressSaveTime.PendingSegment(fault == "receipt-skip" ? 2 : 1, ProgressSaveTime.PendingRoute.Running,
                Two, new[] { First }, context, null);
            var time = new ProgressSaveTime(Four, fault == "axes" ? Two : Four, 0,
                fault == "head-at-end" ? Two : ExactValue.Zero, new[] { running });
            var observation = new ProgressSaveObservation(2, ProgressSaveObservation.Measurement.Measured, fault == "utc-null" ? (long?)null : 0, null);
            var lifecycle = new ProgressSaveLifecycle(false, false, false, false, fault == "foreground-wall" ? (long?)0 : null, null, null);
            var capture = new ProgressSaveCapture(4, fault == "observation-revision" ? 1 : 2);
            return new ProgressSaveEnvelope(baseEnvelope.Header, new ProgressSavePayload(original.Provenance, original.State, original.Facts,
                time, observation, lifecycle, capture, original.Ledger));
        }

        internal static ProgressSaveEnvelope Offline(ProgressSaveSource source, string fault = null)
        {
            var baseEnvelope = Running(source);
            var original = baseEnvelope.Payload;
            var observation = original.Observation;
            var capture = original.Capture;
            bool compacted = fault == "compacted";
            var start = new ProgressSaveLedger.Boundary(new string('4', 32), GenerationOne, 0, ProgressSaveLedger.BoundaryRole.Suspend,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var end = new ProgressSaveLedger.Boundary(new string('5', 32), GenerationTwo, 1, ProgressSaveLedger.BoundaryRole.Resume,
                ProgressSaveObservation.Measurement.Measured, 4 * TimeSpan.TicksPerSecond, null, false);
            var policy = new ProgressSaveLedger.PolicySource(source.Provenance.DefinitionIdentity,
                fault == "wrong-policy" ? "other" : source.Provenance.SupportIdentity, 1, source.Provenance.PolicySourceVersion);
            var approved = new ProgressSaveLedger.DispositionSpan(fault == "partition-gap" ? ExactValue.One : ExactValue.Zero,
                Four, ProgressSaveLedger.DispositionKind.Approved, null, new[] { First });
            var interval = new ProgressSaveLedger.Interval(1, start, end, null, fault == "raw-duration" ? Two : Four,
                policy, new[] { approved }, fault == "cursor" ? ExactValue.One : Two);

            var actualPayout = fault == "confirmed-payout" ? Half : Quarter;
            var delta = new ProgressSaveLedger.ProductionDelta(fault == "receipt-target" ? Second : First,
                fault == "cycles" ? 3 : 1, actualPayout);
            var receipt = new ProgressSaveLedger.SettlementReceipt(new ProgressSaveTime.OfflineSpan(1,
                fault == "receipt-gap" ? ExactValue.One : ExactValue.Zero, Two),
                fault == "foreign-receipt" ? new string('9', 32) : GenerationTwo, fault == "receipt-revision" ? 5 : 3, new[] { delta });
            var checkpoint = compacted || fault == "retired-overlap"
                ? new ProgressSaveLedger.HistoryCheckpoint(1, Two, new[] { delta }, null)
                : original.Ledger.Checkpoint;
            var ledger = new ProgressSaveLedger(original.Ledger.LineageId, GenerationTwo, 2, fault == "predecessor" ? new string('9', 32) : GenerationOne,
                2, checkpoint, new[] { new ProgressSaveLedger.GenerationLink(GenerationOne, 1, null) },
                compacted ? Array.Empty<ProgressSaveLedger.Interval>() : new[] { interval },
                compacted ? Array.Empty<ProgressSaveLedger.SettlementReceipt>() : fault == "receipt-overlap" ? new[] { receipt, receipt } : new[] { receipt });
            var context = new ProgressSaveTime.PendingContext(original.Provenance.DefinitionIdentity, 2);
            // Match the queue to the changed cursor so the receipt coverage check can reject it.
            int fromSeconds = fault == "queue-overlap" || fault == "cursor" ? 0 : 1;
            int toSeconds = fault == "queue-short" ? 3 : 4;
            var span = new ProgressSaveTime.OfflineSpan(1, ExactValue.Create(fromSeconds, 1), ExactValue.Create(toSeconds, 1));
            var duration = ExactValue.Create(toSeconds - fromSeconds, 1);
            var pending = new ProgressSaveTime.PendingSegment(1, ProgressSaveTime.PendingRoute.OfflineAccepted, duration,
                new[] { fault == "queue-target" ? Second : First }, context, span);
            var time = new ProgressSaveTime(Four, ExactValue.Create(6, 1), compacted ? 1 : 0,
                compacted ? ExactValue.Zero : ExactValue.One, compacted ? Array.Empty<ProgressSaveTime.PendingSegment>() : new[] { pending });
            var produced = fault == "payout" ? Quarter
                : fault == "confirmed-payout" || fault == "receipt-target" ? ExactValue.One : MixedProduction;
            var records = original.Facts.Automations.Select(row => row.ContentId == First
                ? new AutomationFacts(First, row.Purchases, row.Spent, produced, 2) : row);
            var state = new ProgressSaveState(original.State.ResourceId, produced, original.State.Automations);
            var facts = new ProgressSaveFacts(original.Facts.ResourceId, 10, ExactValue.Create(10, 1), produced,
                ExactValue.Create(10 * produced.Denominator + produced.Numerator, produced.Denominator), original.Facts.PurchaseSpent, records);
            return new ProgressSaveEnvelope(baseEnvelope.Header, new ProgressSavePayload(original.Provenance, state, facts,
                time, observation, original.Lifecycle, capture, ledger));
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> Validate(ProgressSaveEnvelope envelope, ProgressSaveSource source,
            ProgressSaveEnvelope verifiedHistory = null)
        {
            var gate = new ProgressSaveCompatibility();
            var compatible = gate.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope), envelope.Header.Owner, source, source, true);
            return gate.ValidateRestore(compatible, verifiedHistory);
        }

        private static void AssertFailure(FeatureValidationResult<ProgressSaveEnvelope> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
