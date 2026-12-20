using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Contracts.ProgressSaveObservation;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using EndEvidence = MorakMorak.Application.OfflineUtcInterval.EndEvidence;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineUtcIntervalTests
    {
        [TestCase(10L, 25L, OfflineUtcStatus.Forward, 3L, 2000000L)]
        [TestCase(0L, 0L, OfflineUtcStatus.Equal, 0L, 1L)]
        [TestCase(100L, 99L, OfflineUtcStatus.Rollback, 0L, 1L)]
        [TestCase(0L, 3155378975999999999L, OfflineUtcStatus.Forward, 3155378975999999999L, 10000000L)]
        public void MeasuredEndpointsProduceTheExactRawDuration(long from, long to, OfflineUtcStatus status, long numerator, long denominator)
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: from, startTicks: from);
            var end = Exit(source, to);
            var result = OfflineUtcInterval.Measure(source, end);

            Assert.That(result.Status, Is.EqualTo(status));
            Assert.That(result.RawDuration, Is.EqualTo(ExactValue.Create(numerator, denominator)));
            Assert.That(result.End, Is.SameAs(end));
            Assert.That(result.Source, Is.SameAs(source));
            Assert.That(result.Source.Interval.Start.UtcTicks, Is.EqualTo(from));
            Assert.That(result.End.Observation.UtcTicks, Is.EqualTo(to));
            if (status == OfflineUtcStatus.Rollback) { Assert.That(result.Diagnostic.Code, Is.EqualTo("ClockRollback")); }
            else { Assert.That(result.Diagnostic, Is.Null); }
        }

        [TestCase("start", "ObservationUtcUnavailable")]
        [TestCase("end", "ResumeUtcUnavailable")]
        [TestCase("pending", "OfflineEndEvidenceUnavailable")]
        public void MissingEvidenceIsUnmeasuredAndNeverFabricatesZero(string missing, string code)
        {
            var test = new Scenario(Source());
            long? from = missing == "start" ? (long?)null : 0;
            var source = Open(test, observationTicks: from, startTicks: from);
            var end = missing == "pending" ? null : Exit(source, missing == "end" ? (long?)null : 10);
            var result = OfflineUtcInterval.Measure(source, end);

            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Unmeasured));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.RawDuration, Is.Null);
            Assert.That(result.End, Is.SameAs(end));
        }

        [TestCase(BoundaryRole.Resume)]
        [TestCase(BoundaryRole.Restart)]
        public void SuspendedStartUsesItsWallBoundary(BoundaryRole role)
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: 100, startTicks: 200, suspended: true);
            var result = OfflineUtcInterval.Measure(source, Exit(source, 400, role));

            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Forward));
            Assert.That(result.RawDuration, Is.EqualTo(ExactValue.Create(1, 50000)));
            Assert.That(source.Start.File.Original.Payload.Observation.UtcTicks, Is.EqualTo(100));
            Assert.That(source.Start.File.Original.Payload.Lifecycle.WallStartUtcTicks, Is.EqualTo(200));
        }

        [Test]
        public void UnmeasuredWallStartCannotFallBackToMeasuredForegroundObservation()
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: 100, startTicks: null, suspended: true);
            var result = OfflineUtcInterval.Measure(source, Exit(source, 400, BoundaryRole.Resume));

            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Unmeasured));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("SuspendUtcUnavailable"));
            Assert.That(result.RawDuration, Is.Null);
            Assert.That(source.Start.File.Original.Payload.Observation.UtcTicks, Is.EqualTo(100));
        }

        [Test]
        public void AStartFromALaterObservationCannotReplaceTheCapturedUtc()
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: 100, startTicks: 200);
            var result = OfflineUtcInterval.Measure(source, Exit(source, 300));

            Assert.That(source.HasVerifiedStart, Is.True);
            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("OfflineStartSampleMismatch"));
            Assert.That(result.RawDuration, Is.Null);
            Assert.That(source.Start.File.Original.Payload.Observation.UtcTicks, Is.EqualTo(100));
        }

        [TestCase("slot", "SaveOwnerMismatch")]
        [TestCase("ticket", "OfflineEndEvidenceMismatch")]
        [TestCase("start", "OfflineEndEvidenceMismatch")]
        [TestCase("duplicate-boundary", "OfflineEndEvidenceMismatch")]
        [TestCase("resume-from-observation", "OfflineEndRoleMismatch")]
        [TestCase("older-resume", "OfflineEndEvidenceMismatch")]
        [TestCase("observation", "OfflineEndRoleMismatch")]
        public void EndEvidenceMustBelongToTheOriginalOperationAndHaveAValidRole(string mismatch, string code)
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: 10, startTicks: 10, suspended: mismatch == "older-resume");
            var operation = source.History.Observation.Operation;
            var startId = source.Interval.Start.BoundaryId;
            string endId = "entry";
            var role = BoundaryRole.Restart;
            switch (mismatch)
            {
                case "slot": operation = new StorageOperation(Valid(ProgressSaveKey.Create("game-0003", "slot-0002")), Guid.NewGuid()); break;
                case "ticket": operation = new StorageOperation(operation.Owner, Guid.NewGuid()); break;
                case "start": startId = "another-start"; break;
                case "duplicate-boundary": endId = startId; break;
                case "resume-from-observation": role = BoundaryRole.Resume; break;
                case "older-resume": role = BoundaryRole.Resume; break;
                case "observation": role = BoundaryRole.Observation; break;
            }

            var end = new EndEvidence(operation, startId, endId, role, new ProgressSaveObservation(0, Measurement.Measured, 9, null));
            var result = OfflineUtcInterval.Measure(source, end);
            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.RawDuration, Is.Null);
        }

        [TestCase(-1L, Measurement.Measured, null, "TimestampOutOfRange")]
        [TestCase(3155378976000000000L, Measurement.Measured, null, "TimestampOutOfRange")]
        [TestCase(null, Measurement.Measured, null, "InvalidUtcBoundarySample")]
        [TestCase(0L, Measurement.Unmeasured, "BadSample", "InvalidUtcBoundarySample")]
        [TestCase(null, Measurement.Unmeasured, null, "InvalidUtcBoundarySample")]
        public void InvalidEndSamplesAreRejectedBeforeUtcArithmetic(long? ticks, Measurement mode, string diagnostic, string code)
        {
            var test = new Scenario(Source());
            var source = Open(test, observationTicks: 10, startTicks: 10);
            var end = new EndEvidence(source.History.Observation.Operation, source.Interval.Start.BoundaryId, "entry",
                BoundaryRole.Restart, new ProgressSaveObservation(0, mode, ticks, diagnostic));
            var result = OfflineUtcInterval.Measure(source, end);

            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.RawDuration, Is.Null);
        }

        [Test]
        public void ClosedIntervalUsesItsRecordedEndAndPreservesConsumedTimeOnAnyAttemptToReplaceIt()
        {
            var definition = Source();
            var test = new Scenario(definition);
            var envelope = Running(definition);
            var payload = envelope.Payload;
            var start = test.Observe(definition, new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance,
                payload.State, payload.Facts, payload.Time, new ProgressSaveObservation(0, Measurement.Measured, 0, null),
                new ProgressSaveLifecycle(false, true, false, false, 0, null, null),
                new ProgressSaveCapture(payload.Capture.GameplayRevision, 0), payload.Ledger)));
            var history = test.Observe(definition, test.Closed(definition));
            var source = test.Evaluate(history, start);
            var before = test.Session.Current;
            int reads = test.Port.Reads;
            var original = OfflineUtcInterval.Measure(source);
            var replacement = OfflineUtcInterval.Measure(source, Exit(source, 100 * TimeSpan.TicksPerSecond));

            Assert.That(original.Status, Is.EqualTo(OfflineUtcStatus.Forward));
            Assert.That(original.RawDuration, Is.EqualTo(ExactValue.Create(4, 1)));
            Assert.That(replacement.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(replacement.Diagnostic.Code, Is.EqualTo("OfflineEndAlreadyRecorded"));
            Assert.That(replacement.End.BoundaryId, Is.EqualTo(original.End.BoundaryId));
            Assert.That(replacement.End.Observation.UtcTicks, Is.EqualTo(original.End.Observation.UtcTicks));
            Assert.That(source.Interval.Consumed, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(test.Port.Reads, Is.EqualTo(reads));
            Assert.That(test.Session.Current, Is.SameAs(before));
            CollectionAssert.AreEqual(history.File.Read.CopyBytes(), test.Port.Stored(StorageFileId.Current).CopyBytes());
        }

        [Test]
        public void ValidRawTimeIsIndependentOfHistoricalExclusionButRespectsItsOwnBudget()
        {
            var test = new Scenario(Source(offline: false));
            var source = Open(test, observationTicks: 0, startTicks: 0, offline: false);
            var end = Exit(source, TimeSpan.TicksPerSecond);
            Assert.That(source.Status, Is.EqualTo(OfflineEligibilityStatus.Excluded));
            Assert.That(OfflineUtcInterval.Measure(source, end).RawDuration, Is.EqualTo(ExactValue.One));
            var budget = new NumericBudget();
            while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); }
            var bounded = OfflineUtcInterval.Measure(source, end, budget);
            Assert.That(bounded.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(bounded.Diagnostic.Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(bounded.RawDuration, Is.Null);
        }

        [Test]
        public void MissingStartProvenanceCannotProduceRawTime()
        {
            var definition = Source();
            var test = new Scenario(definition);
            var source = test.Evaluate(test.Observe(definition, test.Closed(definition), backup: true));
            var result = OfflineUtcInterval.Measure(source);

            Assert.That(source.HasVerifiedStart, Is.False);
            Assert.That(result.Status, Is.EqualTo(OfflineUtcStatus.Rejected));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("OfflineBackupLineageUnresolved"));
            Assert.That(result.RawDuration, Is.Null);
            Assert.That(source.History.File.Original.Payload.Ledger.Intervals[0].Consumed, Is.EqualTo(ExactValue.Create(2, 1)));
        }

        private static EndEvidence Exit(OfflineIntervalEligibility source, long? ticks, BoundaryRole role = BoundaryRole.Restart)
        {
            long revision = role == BoundaryRole.Resume ? source.Interval.Start.ObservationRevision : 0;
            var observation = new ProgressSaveObservation(revision, ticks.HasValue ? Measurement.Measured : Measurement.Unmeasured,
                ticks, ticks.HasValue ? null : "ResumeUtcUnavailable");
            return new EndEvidence(source.History.Observation.Operation, source.Interval.Start.BoundaryId, "entry", role, observation);
        }

        private static OfflineIntervalEligibility Open(Scenario test, long? observationTicks, long? startTicks,
            bool suspended = false, bool offline = true)
        {
            var definition = Source(offline: offline);
            var envelope = Running(definition);
            var payload = envelope.Payload;
            var revision = payload.Capture.ObservationRevision;
            var observation = new ProgressSaveObservation(revision, observationTicks.HasValue ? Measurement.Measured : Measurement.Unmeasured,
                observationTicks, observationTicks.HasValue ? null : "ObservationUtcUnavailable");
            var lifecycle = suspended ? new ProgressSaveLifecycle(false, true, false, !startTicks.HasValue, startTicks,
                startTicks.HasValue ? "Suspended" : "SuspendBoundaryFault", null) : payload.Lifecycle;
            var capture = new ProgressSaveEnvelope(envelope.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts,
                payload.Time, observation, lifecycle, payload.Capture, payload.Ledger));
            var start = new Boundary(new string('a', 32), payload.Ledger.GenerationId, revision,
                suspended ? BoundaryRole.Suspend : BoundaryRole.Observation, startTicks.HasValue ? Measurement.Measured : Measurement.Unmeasured,
                startTicks, startTicks.HasValue ? null : suspended ? "SuspendUtcUnavailable" : observation.Diagnostic, false);
            var interval = new Interval(1, start, null, null, null, test.Recorded(definition), Array.Empty<DispositionSpan>(), ExactValue.Zero);
            return test.Evaluate(test.Observe(definition, Scenario.ReplaceInterval(capture, interval)));
        }
    }
}
