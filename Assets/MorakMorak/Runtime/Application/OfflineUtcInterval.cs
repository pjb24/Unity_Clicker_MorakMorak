using System;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Contracts.ProgressSaveObservation;

namespace MorakMorak.Application
{
    public enum OfflineUtcStatus { Forward, Equal, Rollback, Unmeasured, Rejected }

    // A timing result only. The caller owns closing the lifecycle boundary and allocating the elapsed time.
    public sealed class OfflineUtcInterval
    {
        private const string Field = "offline.utc";
        private const string StartField = Field + ".start";
        private const string EndField = Field + ".end";

        private OfflineUtcInterval(OfflineIntervalEligibility source, EndEvidence end, OfflineUtcStatus status,
            ExactValue rawDuration, FeatureDiagnostic diagnostic)
        {
            Source = source;
            End = end;
            Status = status;
            RawDuration = rawDuration;
            Diagnostic = diagnostic;
        }

        public OfflineIntervalEligibility Source { get; }
        public EndEvidence End { get; }
        public OfflineUtcStatus Status { get; }
        public ExactValue RawDuration { get; }
        public FeatureDiagnostic Diagnostic { get; }

        // Supplied by the owner of the resume or restart boundary. It carries the
        // original read operation and start identity for which the sample was obtained.
        public sealed class EndEvidence
        {
            public EndEvidence(StorageOperation intervalOperation, string startBoundaryId, string boundaryId, BoundaryRole role,
                ProgressSaveObservation observation)
            {
                IntervalOperation = intervalOperation ?? throw new ArgumentNullException(nameof(intervalOperation));
                StartBoundaryId = startBoundaryId;
                BoundaryId = boundaryId;
                Role = role;
                Observation = observation ?? throw new ArgumentNullException(nameof(observation));
            }

            public StorageOperation IntervalOperation { get; }
            public string StartBoundaryId { get; }
            public string BoundaryId { get; }
            public BoundaryRole Role { get; }
            public ProgressSaveObservation Observation { get; }
        }

        public static OfflineUtcInterval Measure(OfflineIntervalEligibility source, EndEvidence capturedEnd = null, NumericBudget budget = null)
        {
            if (source == null) { throw new ArgumentNullException(nameof(source)); }
            if (!source.HasVerifiedStart)
            {
                return MissingDuration(source, capturedEnd, OfflineUtcStatus.Rejected,
                    source.Diagnostic ?? new FeatureDiagnostic("OfflineStartEvidenceUnavailable", StartField));
            }

            var interval = source.Interval;
            var start = interval.Start;
            var operation = source.History.Observation.Operation;
            var recordedEnd = ReadRecordedEnd(interval, operation);
            if (recordedEnd != null && capturedEnd != null)
            {
                return MissingDuration(source, recordedEnd, OfflineUtcStatus.Rejected, new FeatureDiagnostic("OfflineEndAlreadyRecorded", EndField));
            }

            var end = recordedEnd ?? capturedEnd;
            var diagnostic = (source.UsesRecordedPartition ? null : CheckStart(start, source.StartCapture)) ?? CheckEnd(start, end, operation);
            if (diagnostic != null)
            {
                return MissingDuration(source, end, OfflineUtcStatus.Rejected, diagnostic);
            }

            return MeasureSamples(new ProgressSaveObservation(start.ObservationRevision, start.UtcStatus, start.UtcTicks, start.Diagnostic),
                end == null ? null : end.Observation, budget, source, end);
        }

        // Lifecycle admission pins both samples before using the shared arithmetic.
        internal static OfflineUtcInterval MeasureSamples(ProgressSaveObservation start, ProgressSaveObservation end, NumericBudget budget,
            OfflineIntervalEligibility source = null, EndEvidence endEvidence = null)
        {
            var invalid = CheckMeasurement(start.UtcStatus, start.UtcTicks, start.Diagnostic, StartField);
            if (invalid == null && end != null)
            {
                invalid = CheckMeasurement(end.UtcStatus, end.UtcTicks, end.Diagnostic, EndField);
            }

            if (invalid != null)
            {
                return MissingDuration(source, endEvidence, OfflineUtcStatus.Rejected, invalid);
            }

            if (start.UtcStatus == Measurement.Unmeasured)
            {
                return MissingDuration(source, endEvidence, OfflineUtcStatus.Unmeasured, new FeatureDiagnostic(start.Diagnostic, StartField));
            }

            if (end == null)
            {
                return MissingDuration(source, null, OfflineUtcStatus.Unmeasured, new FeatureDiagnostic("OfflineEndEvidenceUnavailable", EndField));
            }

            if (end.UtcStatus == Measurement.Unmeasured)
            {
                return MissingDuration(source, endEvidence, OfflineUtcStatus.Unmeasured, new FeatureDiagnostic(end.Diagnostic, EndField));
            }

            try
            {
                var work = budget ?? new NumericBudget();
                work.Consume();
                var gap = new TimePolicy(new NumericPolicy(work)).UtcGap(start.UtcTicks.Value, end.UtcTicks.Value);
                if (gap.Diagnostic == "ClockRollback")
                {
                    return new OfflineUtcInterval(source, endEvidence, OfflineUtcStatus.Rollback, gap.Duration, new FeatureDiagnostic(gap.Diagnostic, Field));
                }

                var status = gap.Duration.Equals(ExactValue.Zero) ? OfflineUtcStatus.Equal : OfflineUtcStatus.Forward;
                return new OfflineUtcInterval(source, endEvidence, status, gap.Duration, null);
            }
            catch (PolicyException error)
            {
                return MissingDuration(source, endEvidence, OfflineUtcStatus.Rejected, new FeatureDiagnostic(error.Code, Field));
            }
        }

        private static EndEvidence ReadRecordedEnd(Interval interval, StorageOperation operation)
        {
            var recorded = interval.End;
            return recorded == null ? null : new EndEvidence(operation, interval.Start.BoundaryId, recorded.BoundaryId, recorded.Role,
                new ProgressSaveObservation(recorded.ObservationRevision, recorded.UtcStatus, recorded.UtcTicks, recorded.Diagnostic));
        }

        private static FeatureDiagnostic CheckStart(Boundary start, ProgressSavePayload capture)
        {
            // An observation uses the captured paired observation. A suspension uses
            // its own wall boundary and cannot fall back to the prior observation.
            var observed = capture.Observation;
            bool matches = start.Role == BoundaryRole.Suspend
                ? start.UtcTicks == capture.Lifecycle.WallStartUtcTicks
                : start.Role == BoundaryRole.Observation && start.UtcStatus == observed.UtcStatus
                    && start.UtcTicks == observed.UtcTicks && start.Diagnostic == observed.Diagnostic;
            return matches ? null : new FeatureDiagnostic("OfflineStartSampleMismatch", StartField);
        }

        private static FeatureDiagnostic CheckEnd(Boundary start, EndEvidence end, StorageOperation operation)
        {
            if (end == null) { return null; }

            var ownerError = end.IntervalOperation.Owner.CheckOwner(operation.Owner);
            if (ownerError != null) { return ownerError; }

            if (!ReferenceEquals(end.IntervalOperation, operation) || end.StartBoundaryId != start.BoundaryId
                || string.IsNullOrWhiteSpace(end.BoundaryId) || end.BoundaryId == start.BoundaryId || end.Observation.Revision < 0)
            {
                return new FeatureDiagnostic("OfflineEndEvidenceMismatch", EndField);
            }

            if (end.Role != BoundaryRole.Restart && (start.Role != BoundaryRole.Suspend || end.Role != BoundaryRole.Resume))
            {
                return new FeatureDiagnostic("OfflineEndRoleMismatch", EndField);
            }

            if (end.Role == BoundaryRole.Resume && end.Observation.Revision < start.ObservationRevision)
            {
                return new FeatureDiagnostic("OfflineEndEvidenceMismatch", EndField);
            }

            return null;
        }

        private static FeatureDiagnostic CheckMeasurement(Measurement measurement, long? ticks, string diagnostic, string field)
        {
            if (ticks.HasValue && (ticks.Value < 0 || ticks.Value > DateTime.MaxValue.Ticks))
            {
                return new FeatureDiagnostic("TimestampOutOfRange", field);
            }

            bool valid = (measurement == Measurement.Measured && ticks.HasValue && diagnostic == null)
                || (measurement == Measurement.Unmeasured && !ticks.HasValue && !string.IsNullOrWhiteSpace(diagnostic));
            return valid ? null : new FeatureDiagnostic("InvalidUtcBoundarySample", field);
        }

        private static OfflineUtcInterval MissingDuration(OfflineIntervalEligibility source, EndEvidence end, OfflineUtcStatus status,
            FeatureDiagnostic diagnostic) => new OfflineUtcInterval(source, end, status, null, diagnostic);
    }
}
