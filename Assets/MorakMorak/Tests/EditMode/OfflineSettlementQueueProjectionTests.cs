using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Contracts.ProgressSaveTime;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineSettlementQueueProjectionTests
    {
        [TestCase(1, false)]
        [TestCase(86400, true)]
        public void StagedOfflinePrecedesNewRunningAndKeepsTheOriginalSpan(int consumed, bool finished)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("0", "1", elapsed: 86405);
            var live = test.Game.Session.Current;
            test.Game.Clock.Counter += 3;
            Assert.That(test.Game.Session.Observe().IsSuccessful, Is.True);
            var generation = Guid.NewGuid();
            var settlement = Prepare(test, ExactValue.Create(consumed, 1));
            var first = Valid(test.Game.Save.PrepareOfflineSettlementQueue(test.Game.Binding, settlement, generation));
            var retry = Valid(test.Game.Save.PrepareOfflineSettlementQueue(test.Game.Binding, settlement, generation));
            var interval = first.Intervals.Single();
            Assert.That(interval.Consumed, Is.EqualTo(ExactValue.Create(consumed, 1)));
            Assert.That(interval.Spans.Select(row => row.Disposition), Is.EqualTo(new[] { DispositionKind.Approved, DispositionKind.Excluded }));
            Assert.That(interval.Spans[1].RawFrom, Is.EqualTo(N("86400")));
            Assert.That(interval.Spans[1].RawTo, Is.EqualTo(N("86405")));
            Assert.That(first.Time.LastCompletedReceipt, Is.EqualTo(finished ? 2 : 1));
            Assert.That(first.Time.HeadConsumed, Is.EqualTo(finished ? ExactValue.Zero : ExactValue.One));
            Assert.That(first.Time.Pending.Last().Route, Is.EqualTo(PendingRoute.Running));
            Assert.That(first.Time.Pending.Last().Receipt, Is.EqualTo(3));
            Assert.That(first.Time.Pending.Last().Duration, Is.EqualTo(ExactValue.One));
            Assert.That(first.Time.Pending.Count, Is.EqualTo(finished ? 1 : 2));
            if (!finished)
            {
                var offline = first.Time.Pending[0];
                Assert.That(offline.Receipt, Is.EqualTo(2));
                Assert.That(offline.Duration, Is.EqualTo(N("86400")));
                Assert.That(offline.OfflineSpan.From, Is.EqualTo(ExactValue.Zero));
                Assert.That(offline.OfflineSpan.To, Is.EqualTo(N("86400")));
            }
            Assert.That(retry.Time.Pending.Select(row => row.Receipt), Is.EqualTo(first.Time.Pending.Select(row => row.Receipt)));
            Assert.That(retry.Intervals.Single().Consumed, Is.EqualTo(interval.Consumed));
            Assert.That(first.Boundary.Basis.File.Original.Payload.Ledger.Intervals.Single().Spans, Is.Empty);
            test.AssertUnchanged(live);
        }

        [TestCase("3/2", "7/2", "5/2", false)]
        [TestCase("2", "4", "0", true)]
        public void NumberedHeadPreservesItsOffsetAndIgnoresAnAlreadyConsumedRequest(string duration, string expected,
            string offset, bool finished)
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
            var stamp = live.Gameplay.State.Stamp;
            Assert.That(test.Save.PrepareOfflineSettlement(test.Binding, stamp, allocation, ExactValue.One, ExactValue.One).Error.Code,
                Is.EqualTo("OutOfOrder"));
            var settlement = Valid(test.Save.PrepareOfflineSettlement(test.Binding, stamp, allocation, N("2"), N(duration)));
            var candidate = Valid(test.Save.PrepareOfflineSettlementQueue(test.Binding, settlement));
            var old = basis.File.Original.Payload.Ledger.Intervals.Single();
            Assert.That(candidate.Intervals.Single().Consumed, Is.EqualTo(N(expected)));
            Assert.That(candidate.Intervals.Single().Spans.Single(), Is.SameAs(old.Spans.Single()));
            Assert.That(candidate.Time.HeadConsumed, Is.EqualTo(N(offset)));
            Assert.That(candidate.Time.LastCompletedReceipt, Is.EqualTo(finished ? 1 : 0));
            if (finished)
            {
                Assert.That(candidate.Time.Pending, Is.Empty);
            }
            else
            {
                Assert.That(candidate.Time.Pending.Single().OfflineSpan.From, Is.EqualTo(ExactValue.One));
                Assert.That(candidate.Time.Pending.Single().Duration, Is.EqualTo(N("3")));
            }
            Assert.That(old.Consumed, Is.EqualTo(N("2")));
            Assert.That(test.Session.Current, Is.SameAs(live));
        }

        [Test]
        public void HeldPartitionRecordsTheOriginalRangeWithoutConsumingIt()
        {
            var source = Source();
            var test = new Scenario(source);
            test.Clock.UtcTicks = 4 * TimeSpan.TicksPerSecond;
            var basis = SessionOfflineQueueTests.Restore(test, source, test.Open(source));
            test.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup;
            var live = test.Session.Current;
            var boundary = Valid(test.Save.PrepareOfflineBoundaryPartition(test.Binding, basis, test.Session.Absence, test.Policy));
            var held = boundary.Interval.Spans.Single();
            Assert.That(held.Disposition, Is.EqualTo(DispositionKind.Held));
            Assert.That(held.RawFrom, Is.EqualTo(ExactValue.Zero));
            Assert.That(held.RawTo, Is.EqualTo(N("4")));
            Assert.That(held.ProductionIds, Is.Empty);
            Assert.That(boundary.Interval.Consumed, Is.EqualTo(ExactValue.Zero));
            Assert.That(basis.File.Original.Payload.Ledger.Intervals.Single().End, Is.Null);
            Assert.That(test.Session.Current, Is.SameAs(live));
        }

        [TestCase("excluded-tail", "OutOfOrder")]
        [TestCase("wrong-target", "OutOfOrder")]
        [TestCase("duplicate-receipt", "InvalidTimeSequence")]
        [TestCase("cursor-gap", "OutOfOrder")]
        public void PendingValidationRejectsContradictionsInTheDetachedQueue(string fault, string code)
        {
            var test = new SessionOfflineProductionCalculationTests.Fixture("0", "1", elapsed: 86405);
            test.Game.Clock.Counter += 3;
            Assert.That(test.Game.Session.Observe().IsSuccessful, Is.True);
            var candidate = Valid(test.Game.Save.PrepareOfflineSettlementQueue(test.Game.Binding, Prepare(test, ExactValue.One)));
            var time = candidate.Time;
            var rows = time.Pending.ToArray();
            var head = rows[0];
            if (fault == "excluded-tail")
            {
                var expanded = new OfflineSpan(head.OfflineSpan.IntervalOrdinal, head.OfflineSpan.From, N("86401"));
                rows[0] = new PendingSegment(head.Receipt, head.Route, N("86401"), head.ProductionIds, head.Context, expanded);
            }
            if (fault == "wrong-target")
            {
                rows[0] = new PendingSegment(head.Receipt, head.Route, head.Duration, new[] { "automation-0002" }, head.Context, head.OfflineSpan);
            }
            if (fault == "duplicate-receipt")
            {
                var running = rows[1];
                rows[1] = new PendingSegment(head.Receipt, running.Route, running.Duration, running.ProductionIds, running.Context, null);
            }
            var changed = new ProgressSaveTime(time.ActivePlay, time.Simulation, time.LastCompletedReceipt,
                fault == "cursor-gap" ? N("2") : time.HeadConsumed, rows);
            var result = new ProgressSaveRestoreValidator().ValidateQueueProjection(candidate.Boundary.Basis.File.Original.Payload,
                test.Game.Binding.Source.Definition.Policy, candidate.Intervals, changed,
                candidate.Settlement.Projection.GameplayRevision, new ProgressSaveValidationWork());
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Value, Is.Null);
        }

        [Test]
        public void NewOfflineReceiptCannotWrapTheNumberedQueue()
        {
            var source = Source();
            var test = new Scenario(source);
            test.Clock.UtcTicks = 4 * TimeSpan.TicksPerSecond;
            var envelope = test.Open(source);
            var p = envelope.Payload;
            var time = new ProgressSaveTime(p.Time.ActivePlay, p.Time.Simulation, long.MaxValue, ExactValue.Zero, Array.Empty<PendingSegment>());
            var basis = SessionOfflineQueueTests.Restore(test, source, new ProgressSaveEnvelope(envelope.Header,
                new ProgressSavePayload(p.Provenance, p.State, p.Facts, time, p.Observation, p.Lifecycle, p.Capture, p.Ledger)));
            var allocation = Valid(OfflineIntervalAllocation.Prepare(test.Session.Absence, test.Evaluate(basis)));
            var live = test.Session.Current;
            var stamp = live.Gameplay.State.Stamp;
            Valid(test.Save.QueueOfflineInterval(test.Binding, stamp, allocation));
            var settlement = Valid(test.Save.PrepareOfflineSettlement(test.Binding, stamp, allocation, ExactValue.Zero, N("4")));
            Assert.That(test.Save.PrepareOfflineSettlementQueue(test.Binding, settlement).Error.Code, Is.EqualTo("TimeSequenceExhausted"));
            Assert.That(test.Session.Current, Is.SameAs(live));
            Assert.That(allocation.Consumed, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void FullNumberedQueueHoldsApprovalWithoutDroppingRunningTime()
        {
            var source = Source();
            var test = new Scenario(source);
            test.Clock.UtcTicks = 4 * TimeSpan.TicksPerSecond;
            var envelope = test.Open(source);
            var p = envelope.Payload;
            var context = p.Time.Pending.Single().Context;
            var rows = Enumerable.Range(1, SessionTimeState.MaximumPendingSegments)
                .Select(sequence => new PendingSegment(sequence, PendingRoute.Running, ExactValue.One, Array.Empty<string>(), context, null));
            var time = new ProgressSaveTime(p.Time.ActivePlay, p.Time.Simulation, 0, ExactValue.Zero, rows);
            var basis = SessionOfflineQueueTests.Restore(test, source, new ProgressSaveEnvelope(envelope.Header,
                new ProgressSavePayload(p.Provenance, p.State, p.Facts, time, p.Observation, p.Lifecycle, p.Capture, p.Ledger)));
            var allocation = Valid(OfflineIntervalAllocation.Prepare(test.Session.Absence, test.Evaluate(basis)));
            var live = test.Session.Current;
            var bytes = test.Port.Stored(StorageFileId.Current).CopyBytes();
            Assert.That(test.Save.QueueOfflineInterval(test.Binding, live.Gameplay.State.Stamp, allocation).Error.Code,
                Is.EqualTo("PendingTimeCapacityExceeded"));
            Assert.That(test.Session.Current, Is.SameAs(live));
            Assert.That(basis.File.Original.Payload.Time.Pending.Count, Is.EqualTo(SessionTimeState.MaximumPendingSegments));
            CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        private static OfflineSettlementCandidate Prepare(SessionOfflineProductionCalculationTests.Fixture test, ExactValue duration) =>
            Valid(test.Game.Save.PrepareOfflineSettlement(test.Game.Binding, test.Game.Session.Current.Gameplay.State.Stamp,
                test.Allocation, ExactValue.Zero, duration));
    }
}
