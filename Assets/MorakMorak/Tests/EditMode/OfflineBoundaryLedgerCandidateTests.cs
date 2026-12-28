using System;
using System.IO;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineBoundaryLedgerCandidateTests
    {
        [TestCase(false, BoundaryRole.Observation)]
        [TestCase(true, BoundaryRole.Suspend)]
        public void CapturedOpeningKeepsItsIdentityAcrossAttempts(bool suspend, BoundaryRole role)
        {
            var source = Source();
            var test = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(test, source, Running(source));
            var original = test.Port.Stored(StorageFileId.Current).CopyBytes();
            test.Clock.UtcTicks = 2 * TimeSpan.TicksPerSecond;
            Assert.That((suspend ? test.Session.Suspend() : test.Session.Observe()).IsSuccessful, Is.True);
            var live = test.Session.Current;
            var first = Valid(test.Save.PrepareOfflineBoundaryOpen(test.Binding, basis, test.Policy));
            var second = Valid(test.Save.PrepareOfflineBoundaryOpen(test.Binding, basis, test.Policy));
            var interval = first.Interval;

            Assert.That(first.Owner.CheckOwner(test.Binding.Owner), Is.Null);
            Assert.That(first.LineageId, Is.EqualTo(basis.File.Original.Payload.Ledger.LineageId));
            Assert.That(first.Successor.ParentGenerationId, Is.EqualTo(basis.File.Original.Payload.Ledger.GenerationId));
            Assert.That(first.Successor.Sequence, Is.EqualTo(2));
            Assert.That(first.PriorGenerations.Single().GenerationId, Is.EqualTo(first.Successor.ParentGenerationId));
            Assert.That(interval.Start.GenerationId, Is.EqualTo(first.Successor.GenerationId));
            Assert.That(interval.Start.ObservationRevision, Is.EqualTo(first.OpeningCapture.Capture.ObservationRevision));
            Assert.That(interval.Start.Role, Is.EqualTo(role));
            Assert.That(interval.Start.UtcTicks, Is.EqualTo(suspend ? (long?)test.Clock.UtcTicks : null));
            Assert.That(interval.Start.Diagnostic, Is.EqualTo(suspend ? null : "UnpairedObservationUtc"));
            Assert.That(interval.PolicySource.OfflinePolicyVersion, Is.EqualTo(test.Policy.Version));
            Assert.That(interval.End, Is.Null);
            Assert.That(interval.RawDuration, Is.Null);
            Assert.That(interval.Ordinal, Is.EqualTo(1));
            Assert.That(first.NextIntervalOrdinal, Is.EqualTo(2));
            Assert.That(second.Interval.Start.BoundaryId, Is.EqualTo(interval.Start.BoundaryId));
            Assert.That(second.Interval.Ordinal, Is.EqualTo(interval.Ordinal));
            Assert.That(test.Session.Current, Is.SameAs(live));
            Assert.That(basis.File.Original.Payload.Ledger.Intervals, Is.Empty);
            CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase("forward", 0L, 3 * TimeSpan.TicksPerSecond, null)]
        [TestCase("equal", 0L, 0L, null)]
        [TestCase("rollback", 1L, 0L, "ClockRollback")]
        [TestCase("unmeasured", 0L, 0L, "RestartUtcUnavailable")]
        public void RestartClosesTheOriginalRegistrationAndPreservesMeasurementSemantics(
            string mode, long startUtcTicks, long endUtcTicks, string expectedDiagnostic)
        {
            var source = Source();
            var test = new Scenario(source);
            test.Clock.UtcTicks = endUtcTicks;
            if (mode == "unmeasured")
            {
                test.Clock.UtcFailure = new FeatureDiagnostic(expectedDiagnostic, "clock");
            }
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Open(source, startUtcTicks));
            var original = test.Port.Stored(StorageFileId.Current).CopyBytes();
            var old = basis.File.Original.Payload.Ledger.Intervals.Single();
            var absence = test.Session.Absence;
            var live = test.Session.Current;
            var closed = Valid(test.Save.PrepareOfflineBoundaryClose(test.Binding, basis, absence, test.Policy));
            var retry = Valid(test.Save.PrepareOfflineBoundaryClose(test.Binding, basis, absence, test.Policy));

            Assert.That(closed.Interval.Start, Is.SameAs(old.Start));
            Assert.That(closed.Interval.Ordinal, Is.EqualTo(old.Ordinal));
            Assert.That(closed.Interval.PolicySource, Is.SameAs(old.PolicySource));
            Assert.That(closed.NextIntervalOrdinal, Is.EqualTo(2));
            Assert.That(closed.Interval.End.Role, Is.EqualTo(BoundaryRole.Restart));
            Assert.That(closed.Interval.End.GenerationId, Is.EqualTo(closed.Successor.GenerationId));
            Assert.That(closed.Interval.End.BoundaryId, Is.EqualTo(retry.Interval.End.BoundaryId));
            Assert.That(closed.Interval.End.ObservationRevision, Is.Zero);
            Assert.That(old.Start.ObservationRevision, Is.EqualTo(2));
            Assert.That(closed.Interval.Start.UtcTicks, Is.EqualTo(startUtcTicks));
            Assert.That(closed.Interval.End.UtcTicks, Is.EqualTo(mode == "unmeasured" ? (long?)null : endUtcTicks));
            Assert.That(closed.Interval.Diagnostic, Is.EqualTo(expectedDiagnostic));
            Assert.That(closed.Interval.RawDuration, Is.EqualTo(mode == "unmeasured" ? null : N(mode == "forward" ? "3" : "0")));
            Assert.That(closed.RequiresAllocation, Is.EqualTo(mode == "forward"));
            Assert.That(closed.Interval.Consumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(closed.Interval.Spans, Is.Empty);
            Assert.That(old.End, Is.Null);
            Assert.That(test.Session.Current, Is.SameAs(live));
            CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Current).CopyBytes());

            if (!closed.RequiresAllocation)
            {
                var prior = basis.File.Original;
                var ledger = prior.Payload.Ledger;
                var archived = WithLedger(prior, new ProgressSaveLedger(closed.LineageId, closed.Successor.GenerationId, closed.Successor.Sequence,
                    closed.Successor.ParentGenerationId, closed.NextIntervalOrdinal, ledger.Checkpoint, closed.PriorGenerations, closed.Intervals, ledger.Receipts));
                var read = new Scenario(source).Observe(source, archived);
                var restoredLedger = read.File.Original.Payload.Ledger;
                Assert.That(restoredLedger.Intervals.Single().End.ObservationRevision, Is.Zero);
                Assert.That(restoredLedger.Receipts, Is.Empty);
            }
        }

        [Test]
        public void VerifiedSettlementSuppliesTheSameOriginalBoundaryProposal()
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("1", "1");
            var live = test.Game.Session.Current;
            var settlement = Valid(test.Game.Save.PrepareOfflineSettlement(test.Game.Binding, live.Gameplay.State.Stamp,
                test.Allocation, ExactValue.Zero, ExactValue.One));
            var candidate = Valid(test.Game.Save.PrepareOfflineSettlementBoundary(test.Game.Binding, settlement));
            var recorded = test.Allocation.Evidence.Interval;
            Assert.That(candidate.Interval.Start, Is.SameAs(recorded.Start));
            Assert.That(candidate.Interval.Ordinal, Is.EqualTo(recorded.Ordinal));
            Assert.That(candidate.Interval.Consumed, Is.EqualTo(recorded.Consumed));
            Assert.That(candidate.RequiresAllocation, Is.True);
            Assert.That(candidate.Basis, Is.SameAs(settlement.Basis));
            test.AssertUnchanged(live);
        }

        [TestCase("missing-policy", "OfflinePolicySourceUnavailable")]
        [TestCase("changed-policy", "OfflinePolicySourceMismatch")]
        [TestCase("foreign", "SaveOwnerMismatch")]
        [TestCase("lineage", "OfflineProgressEvidenceMismatch")]
        [TestCase("changed-file", "StorageObservationChanged")]
        public void InvalidClosePreservesTheCandidateSource(string fault, string code)
        {
            var source = Source();
            var test = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Open(source));
            var policy = test.Policy;
            var binding = test.Binding;
            var saving = test.Save;
            if (fault == "missing-policy") { policy = null; }
            if (fault == "changed-policy")
            {
                string path = Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "OFFLINE_POLICY.json");
                policy = Valid(OfflinePolicySource.Read(Encoding.UTF8.GetBytes(File.ReadAllText(path) + "\n"), new OfflinePolicyJsonReader()));
            }
            if (fault == "foreign")
            {
                var foreign = new Scenario(source, otherSlot: true);
                saving = foreign.Save;
                binding = foreign.Binding;
            }
            if (fault == "lineage")
            {
                var envelope = test.Open(source);
                var ledger = envelope.Payload.Ledger;
                var fork = new ProgressSaveLedger(Guid.NewGuid().ToString("N"), ledger.GenerationId, ledger.GenerationSequence,
                    ledger.ParentGenerationId, ledger.NextIntervalOrdinal, ledger.Checkpoint, ledger.PriorGenerations, ledger.Intervals, ledger.Receipts);
                basis = test.Observe(source, WithLedger(envelope, fork));
            }
            if (fault == "changed-file") { test.Port.Put(StorageFileId.Current, new byte[] { 42 }); }
            var original = test.Port.Stored(StorageFileId.Current).CopyBytes();
            var live = test.Session.Current;
            var rejected = saving.PrepareOfflineBoundaryClose(binding, basis, test.Session.Absence, policy);
            Assert.That(rejected.Error.Code, Is.EqualTo(code));
            Assert.That(rejected.Value, Is.Null);
            Assert.That(basis.File.Original.Payload.Ledger.Intervals.Single().End, Is.Null);
            Assert.That(test.Session.Current, Is.SameAs(live));
            CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase(true, "OfflineIntervalSequenceExhausted")]
        [TestCase(false, "SaveGenerationIdCollision")]
        public void OpeningCannotReuseAGenerationOrWrapTheIntervalOrdinal(bool exhausted, string code)
        {
            var source = Source();
            var test = new Scenario(source);
            var envelope = Running(source);
            var ledger = envelope.Payload.Ledger;
            if (exhausted)
            {
                ledger = new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId,
                    long.MaxValue, ledger.Checkpoint, ledger.PriorGenerations, ledger.Intervals, ledger.Receipts);
                envelope = WithLedger(envelope, ledger);
            }
            var basis = SessionOfflineQueueTests.Restore(test, source, envelope);
            var id = exhausted ? Guid.NewGuid() : Guid.ParseExact(ledger.GenerationId, "N");
            Assert.That(test.Save.PrepareOfflineBoundaryOpen(test.Binding, basis, test.Policy, id).Error.Code, Is.EqualTo(code));
            Assert.That(basis.File.Original.Payload.Ledger.Intervals, Is.Empty);
        }

        [Test]
        public void ANewObservationCannotReplaceAnUnclosedOriginalBoundary()
        {
            var source = Source();
            var test = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Open(source));
            Assert.That(test.Session.Observe().IsSuccessful, Is.True);
            var rejected = test.Save.PrepareOfflineBoundaryOpen(test.Binding, basis, test.Policy);
            Assert.That(rejected.Error.Code, Is.EqualTo("OfflineBoundaryAlreadyOpen"));
            Assert.That(basis.File.Original.Payload.Ledger.Intervals.Single().End, Is.Null);
        }

        [Test]
        public void ReadHoldsPreviouslyRecordedIntervalsWithACollidingBoundaryId()
        {
            var source = Source();
            var test = new Scenario(source);
            var original = Running(source);
            var ledger = original.Payload.Ledger;
            var firstStart = new Boundary(new string('a', 32), ledger.GenerationId, 0, BoundaryRole.Suspend,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var secondStart = new Boundary(new string('c', 32), ledger.GenerationId, 0, BoundaryRole.Suspend,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var sharedEnd = new Boundary(new string('b', 32), ledger.GenerationId, 1, BoundaryRole.Resume,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var spans = Array.Empty<DispositionSpan>();
            var rows = new[]
            {
                new Interval(1, firstStart, sharedEnd, null, ExactValue.Zero, test.Recorded(source), spans, ExactValue.Zero),
                new Interval(2, secondStart, sharedEnd, null, ExactValue.Zero, test.Recorded(source), spans, ExactValue.Zero)
            };
            var envelope = WithLedger(original, new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence,
                ledger.ParentGenerationId, 3, ledger.Checkpoint, ledger.PriorGenerations, rows, ledger.Receipts));
            var codec = new ProgressSaveDocumentWriter();
            var bytes = Valid(codec.Encode(envelope));
            test.Port.Put(StorageFileId.Current, bytes);
            var restore = new SessionProgressRestore(test.Admission, test.Port, codec);
            var preparation = Valid(restore.Begin(test.Binding, test.Binding.Owner, "boundary collision test"));
            test.Port.UseOperation(preparation.Operation);
            var rejected = restore.Read(preparation, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(source, envelope)));
            Assert.That(rejected.Error.Code, Is.EqualTo("InconsistentSaveHistory"));
            Assert.That(rejected.Error.Field, Is.EqualTo("#/payload/ledger/intervals/1/end/boundaryId"));
            CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        private static ProgressSaveEnvelope WithLedger(ProgressSaveEnvelope envelope, ProgressSaveLedger ledger)
        {
            var p = envelope.Payload;
            return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts, p.Time,
                p.Observation, p.Lifecycle, p.Capture, ledger));
        }
    }
}
