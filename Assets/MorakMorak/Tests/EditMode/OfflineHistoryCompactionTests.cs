using System;
using System.Linq;
using System.Numerics;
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
    public sealed class OfflineHistoryCompactionTests
    {
        [Test]
        public void CompletedPrefixKeepsExactPayoutAndIsRejectedAsRetiredAfterRestore()
        {
            var source = Source();
            var test = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(test, source, Completed(test, source));
            var original = basis.File.Original;
            var initialBytes = test.Port.Stored(StorageFileId.Current).CopyBytes();
            var live = test.Session.Current;
            var exhaustedWork = new ProgressSaveValidationWork();
            exhaustedWork.Visit("ledger", ProgressSaveValidationWork.MaximumVisits);
            var held = test.Save.PrepareOfflineHistoryCompaction(test.Binding, basis, work: exhaustedWork);
            Assert.That(held.Error.Code, Is.EqualTo("SaveHistoryBudgetExceeded"));
            var write = Valid(test.Save.PrepareOfflineHistoryCompaction(test.Binding, basis));
            var actual = Valid(test.Save.ValidateOfflineHistoryWrite(write, write.CopyBytes()));
            var ledger = actual.Payload.Ledger;
            var checkpoint = ledger.Checkpoint;
            Assert.That(ledger.GenerationSequence, Is.EqualTo(original.Payload.Ledger.GenerationSequence + 1));
            Assert.That(ledger.ParentGenerationId, Is.EqualTo(original.Payload.Ledger.GenerationId));
            Assert.That(checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(1));
            Assert.That(checkpoint.ConsumedOfflineSeconds, Is.EqualTo(N("2")));
            Assert.That(checkpoint.AutomationTotals.Single().CompletedUnitCycles, Is.EqualTo(BigInteger.One));
            Assert.That(checkpoint.AutomationTotals.Single().Produced, Is.EqualTo(N("1/4")));
            Assert.That(checkpoint.GenerationAnchor.GenerationId, Is.EqualTo(original.Payload.Ledger.PriorGenerations.Single().GenerationId));
            Assert.That(ledger.PriorGenerations.Single().GenerationId, Is.EqualTo(original.Payload.Ledger.GenerationId));
            Assert.That(ledger.Intervals, Is.Empty);
            Assert.That(ledger.Receipts, Is.Empty);
            Assert.That(actual.Payload.State.Balance, Is.EqualTo(original.Payload.State.Balance));
            Assert.That(actual.Payload.Facts.ProductionAcquired, Is.EqualTo(original.Payload.Facts.ProductionAcquired));
            Assert.That(actual.Payload.Time.ActivePlay, Is.EqualTo(original.Payload.Time.ActivePlay));
            Assert.That(actual.Payload.Time.Simulation, Is.EqualTo(original.Payload.Time.Simulation));
            Assert.That(actual.Payload.Time.Pending.Single().Receipt, Is.EqualTo(original.Payload.Time.Pending.Single().Receipt));
            Assert.That(test.Session.Current, Is.SameAs(live));
            CollectionAssert.AreEqual(initialBytes, test.Port.Stored(StorageFileId.Current).CopyBytes());

            var next = new Scenario(source);
            var accepted = SessionOfflineQueueTests.Restore(next, source, actual);
            Assert.That(next.Evaluate(accepted).Diagnostic.Code, Is.EqualTo("RetiredInterval"));
            Assert.That(next.Session.Current.Gameplay.State.Balance, Is.EqualTo(live.Gameplay.State.Balance));
            Assert.That(next.Session.Current.Simulation, Is.EqualTo(live.Simulation));
        }

        [TestCase("held")]
        [TestCase("partial")]
        [TestCase("open")]
        [TestCase("unmeasured")]
        public void UnsafeFirstIntervalPreventsRetiringALaterCompletedInterval(string kind)
        {
            var source = Source();
            var test = new Scenario(source);
            var envelope = kind == "open" || kind == "unmeasured" ? test.Open(source) : test.Closed(source);
            var p = envelope.Payload;
            var ledger = p.Ledger;
            var first = ledger.Intervals.Single();
            if (kind == "held")
            {
                var spans = new[]
                {
                    new DispositionSpan(ExactValue.Zero, N("2"), DispositionKind.Approved, null, first.Spans[0].ProductionIds),
                    new DispositionSpan(N("2"), N("4"), DispositionKind.Held, "CompatibilityReviewRequired", Array.Empty<string>())
                };
                first = new Interval(1, first.Start, first.End, null, first.RawDuration, first.PolicySource, spans, N("2"));
                p = WithTime(p, new ProgressSaveTime(p.Time.ActivePlay, p.Time.Simulation, 1, ExactValue.Zero, Array.Empty<ProgressSaveTime.PendingSegment>()));
            }
            if (kind == "unmeasured")
            {
                var end = new Boundary(Id(41), ledger.GenerationId, 2, BoundaryRole.Restart,
                    ProgressSaveObservation.Measurement.Unmeasured, null, "RestartUtcUnavailable", false);
                first = new Interval(1, first.Start, end, end.Diagnostic, null, first.PolicySource, Array.Empty<DispositionSpan>(), ExactValue.Zero);
            }
            var laterStart = new Boundary(Id(42), ledger.GenerationId, 2, BoundaryRole.Suspend, ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var laterEnd = new Boundary(Id(43), ledger.GenerationId, 2, BoundaryRole.Resume, ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var later = new Interval(2, laterStart, laterEnd, null, ExactValue.Zero, test.Recorded(source), Array.Empty<DispositionSpan>(), ExactValue.Zero);
            ledger = new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId, 3,
                ledger.Checkpoint, ledger.PriorGenerations, new[] { first, later }, ledger.Receipts);
            var basis = SessionOfflineQueueTests.Restore(test, source, WithLedger(envelope.Header, p, ledger));
            var live = test.Session.Current;
            var original = test.Port.Stored(StorageFileId.Current).CopyBytes();
            Assert.That(test.Save.PrepareOfflineHistoryCompaction(test.Binding, basis).Error.Code, Is.EqualTo("OfflineHistoryCompactionNotNeeded"));
            Assert.That(test.Session.Current, Is.SameAs(live));
            CollectionAssert.AreEqual(original, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GenerationCapacityOnlyTrimsUnreferencedLinks(bool pinsFirstGeneration)
        {
            var source = Source();
            var test = new Scenario(source);
            var envelope = test.Open(source);
            var p = envelope.Payload;
            int current = MaximumPriorGenerations + 1;
            var links = Enumerable.Range(1, MaximumPriorGenerations).Select(i => new GenerationLink(Id(i), i, i == 1 ? null : Id(i - 1)));
            var start = new Boundary(Id(400), Id(pinsFirstGeneration ? 1 : current), p.Capture.ObservationRevision, BoundaryRole.Observation,
                p.Observation.UtcStatus, p.Observation.UtcTicks, null, false);
            var open = new Interval(1, start, null, null, null, test.Recorded(source), Array.Empty<DispositionSpan>(), ExactValue.Zero);
            var ledger = new ProgressSaveLedger(Id(500), Id(current), current, Id(current - 1), 2, p.Ledger.Checkpoint, links,
                new[] { open }, Array.Empty<SettlementReceipt>());
            var basis = SessionOfflineQueueTests.Restore(test, source, WithLedger(envelope.Header, p, ledger));
            var result = test.Save.PrepareOfflineHistoryCompaction(test.Binding, basis);
            if (pinsFirstGeneration)
            {
                Assert.That(result.Error.Code, Is.EqualTo("SaveHistoryBudgetExceeded"));
                Assert.That(result.Error.Field, Is.EqualTo("#/payload/ledger/priorGenerations"));
            }
            else
            {
                var successor = Valid(result).Envelope.Payload.Ledger;
                Assert.That(successor.PriorGenerations.Single().GenerationId, Is.EqualTo(Id(current)));
                Assert.That(successor.Checkpoint.GenerationAnchor.GenerationId, Is.EqualTo(Id(current - 1)));
                Assert.That(successor.Intervals.Single().Start.GenerationId, Is.EqualTo(Id(current)));
                Assert.That(successor.Checkpoint.RetiredThroughIntervalOrdinal, Is.Zero);
            }
        }

        [Test]
        public void UnverifiedChangedCurrentCannotSupplyASummary()
        {
            var source = Source();
            var test = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(test, source, Completed(test, source));
            var bytes = new byte[] { 42 };
            test.Port.Put(StorageFileId.Current, bytes);
            var result = test.Save.PrepareOfflineHistoryCompaction(test.Binding, basis);
            Assert.That(result.Error.Code, Is.EqualTo("StorageObservationChanged"));
            CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [Test]
        public void ConfirmedBackupKeepsItsGenerationWhileCompletedHistoryIsSummarized()
        {
            var source = Source();
            var game = new Scenario(source);
            var current = Completed(game, source);
            var previous = Running(source);
            var codec = new ProgressSaveDocumentWriter();
            var currentBytes = Valid(codec.Encode(current));
            var previousBytes = Valid(codec.Encode(previous));
            var basis = RestoreWithBackup(game, source, current, previous);
            var write = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis));
            var ledger = write.Envelope.Payload.Ledger;
            Assert.That(ledger.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(1));
            Assert.That(ledger.Checkpoint.GenerationAnchor, Is.Null);
            Assert.That(ledger.PriorGenerations.Select(link => link.GenerationId), Is.EqualTo(new[]
            {
                previous.Payload.Ledger.GenerationId, current.Payload.Ledger.GenerationId
            }));
            CollectionAssert.AreEqual(currentBytes, game.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(previousBytes, game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [Test]
        public void CompletedPrefixStopsAtAnOpenSuffix()
        {
            var source = Source();
            var game = new Scenario(source);
            var envelope = Completed(game, source);
            var p = envelope.Payload;
            var old = p.Ledger;
            var start = new Boundary(Id(74), old.GenerationId, p.Observation.Revision, BoundaryRole.Observation,
                p.Observation.UtcStatus, p.Observation.UtcTicks, p.Observation.Diagnostic, false);
            var open = new Interval(2, start, null, null, null, game.Recorded(source), Array.Empty<DispositionSpan>(), ExactValue.Zero);
            var ledger = new ProgressSaveLedger(old.LineageId, old.GenerationId, old.GenerationSequence, old.ParentGenerationId, 3,
                old.Checkpoint, old.PriorGenerations, old.Intervals.Append(open), old.Receipts);
            var original = WithLedger(envelope.Header, p, ledger);
            var basis = SessionOfflineQueueTests.Restore(game, source, original);
            var compacted = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis)).Envelope;
            var result = compacted.Payload.Ledger;
            Assert.That(result.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(1));
            Assert.That(result.Intervals.Single().Ordinal, Is.EqualTo(2));
            Assert.That(result.Intervals.Single().Start.BoundaryId, Is.EqualTo(start.BoundaryId));
            Assert.That(result.Intervals.Single().End, Is.Null);

            var restarted = new Scenario(source);
            restarted.Clock.UtcTicks = 12 * TimeSpan.TicksPerSecond;
            var restored = RestoreWithBackup(restarted, source, compacted, original);
            var closed = Valid(restarted.Save.PrepareOfflineBoundaryClose(restarted.Binding, restored, restarted.Session.Absence, restarted.Policy));
            Assert.That(closed.Interval.Start.BoundaryId, Is.EqualTo(start.BoundaryId));
            Assert.That(closed.Interval.RawDuration, Is.EqualTo(N("2")));
        }

        private static ProgressSaveRecovery.Result RestoreWithBackup(Scenario game, ProgressSaveSource source,
            ProgressSaveEnvelope current, ProgressSaveEnvelope previous)
        {
            var codec = new ProgressSaveDocumentWriter();
            game.Port.Put(StorageFileId.Current, Valid(codec.Encode(current)));
            game.Port.Put(StorageFileId.PreviousNormal, Valid(codec.Encode(previous)));
            var restore = new SessionProgressRestore(game.Admission, game.Port, codec);
            var preparation = Valid(restore.Begin(game.Binding, game.Binding.Owner, "history backup"));
            game.Port.UseOperation(preparation.Operation);
            var basis = Valid(restore.Read(preparation, (file, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                new ProgressSaveStorageObserver.Evidence(source, file.Role == StorageFileRole.Current ? current : previous))));
            Valid(restore.Apply(preparation));
            game.Port.AcceptFreshOperation = true;
            return basis;
        }

        internal static ProgressSaveEnvelope Completed(Scenario test, ProgressSaveSource source)
        {
            var envelope = test.Closed(source);
            var p = envelope.Payload;
            var old = p.Ledger;
            var interval = old.Intervals.Single();
            var spans = new[]
            {
                new DispositionSpan(ExactValue.Zero, N("2"), DispositionKind.Approved, null, interval.Spans[0].ProductionIds),
                new DispositionSpan(N("2"), N("4"), DispositionKind.Excluded, "CapExceeded", Array.Empty<string>())
            };
            var completed = new Interval(1, interval.Start, interval.End, null, interval.RawDuration, interval.PolicySource, spans, N("2"));
            var ledger = new ProgressSaveLedger(old.LineageId, old.GenerationId, old.GenerationSequence, old.ParentGenerationId,
                old.NextIntervalOrdinal, old.Checkpoint, old.PriorGenerations, new[] { completed }, old.Receipts);
            var context = p.Time.Pending.Single().Context;
            var running = new ProgressSaveTime.PendingSegment(2, ProgressSaveTime.PendingRoute.Running, ExactValue.One,
                Array.Empty<string>(), context, null);
            var time = new ProgressSaveTime(p.Time.ActivePlay, p.Time.Simulation, 1, ExactValue.Zero, new[] { running });
            var observation = new ProgressSaveObservation(p.Capture.ObservationRevision, ProgressSaveObservation.Measurement.Measured,
                10 * TimeSpan.TicksPerSecond, null);
            return new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts, time,
                observation, p.Lifecycle, p.Capture, ledger));
        }

        private static ProgressSavePayload WithTime(ProgressSavePayload p, ProgressSaveTime time) =>
            new ProgressSavePayload(p.Provenance, p.State, p.Facts, time, p.Observation, p.Lifecycle, p.Capture, p.Ledger);

        private static ProgressSaveEnvelope WithLedger(ProgressSaveEnvelopeHeader header, ProgressSavePayload p, ProgressSaveLedger ledger) =>
            new ProgressSaveEnvelope(header, new ProgressSavePayload(p.Provenance, p.State, p.Facts, p.Time, p.Observation, p.Lifecycle, p.Capture, ledger));

        private static string Id(int value) => value.ToString("x32", System.Globalization.CultureInfo.InvariantCulture);
    }
}
