using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        public SessionAbsence Absence => _holder.Absence;
        public IReadOnlyList<SessionAbsence> PendingAbsences => _holder.PendingAbsences;

        private FeatureDiagnostic CloseSuspension(Request request, bool recovering)
        {
            var source = _holder;
            var absence = source.Absence;
            if (absence == null || absence.IsClosed)
            {
                return Diagnostic("OfflineStartEvidenceUnavailable", "time.wallStart");
            }

            // Keep the first valid exit sample even when obtaining the new monotonic anchor fails.
            if (absence.End == null)
            {
                var utc = ReadUtc();
                if (!utc.IsValid) { return utc.Error; }

                absence = absence.WithEnd(ToSaveObservation(source.ObservationRevision, utc));
                source = source.With(absence: absence);
                _holder = source;
            }

            var sample = ReadFreshAnchor();
            if (!sample.IsValid) { return sample.Error; }

            var timing = OfflineUtcInterval.MeasureSamples(absence.Start, absence.End, request.Budget);
            if (timing.Status == OfflineUtcStatus.Rejected || (!recovering && timing.Status == OfflineUtcStatus.Unmeasured))
            {
                return timing.Diagnostic;
            }

            bool excluded = timing.RawDuration != null && (absence.WasPaused || HasOfflineFeatureBlock(source.Root.Applied));
            var closed = absence.Close(timing, excluded);
            var pending = RetainAbsence(source.PendingAbsences, closed, out bool capacityReached);
            var transition = _configuration.Transition(ConfigurationLifetime.Running);
            if (!transition.IsValid) { return transition.Error; }

            bool rollback = timing.Status == OfflineUtcStatus.Rollback;
            string reason = rollback ? "ClockRollback" : capacityReached ? "OfflineAbsenceCapacityExceeded"
                : timing.Status == OfflineUtcStatus.Unmeasured ? "ClockRecoveryExcludedUnmeasuredInterval"
                : closed.WasPaused ? "GameplayPauseExcluded" : excluded ? "OfflineProductionDisabled"
                : timing.Status == OfflineUtcStatus.Equal ? "OfflineNoElapsedTime" : "OfflineIntervalAwaitingAllocation";
            _holder = source.With(suspended: false, faulted: false, anchor: sample.Value, observationRevision: source.ObservationRevision + 1,
                inputGeneration: source.InputGeneration + 1, clearWall: true, boundaryDiagnostic: reason,
                excludedWallDuration: excluded ? timing.RawDuration : null, clearExcluded: !excluded, absence: closed, pendingAbsences: pending);
            SaveForegroundEpoch = new object();
            NotifyInputCancellation(request);
            return rollback ? Diagnostic("ClockRollback", "time.wall") : null;
        }

        private static bool HasOfflineFeatureBlock(AppliedFeatureConfiguration applied)
        {
            var features = OfflineProductionFeatures.FromEvaluation(applied.Candidate.Catalog, applied.Availability);
            return features.IsValid && !features.Value.AreAvailable;
        }

        private static IReadOnlyList<SessionAbsence> RetainAbsence(IReadOnlyList<SessionAbsence> pending, SessionAbsence closed, out bool capacityReached)
        {
            capacityReached = false;
            if (closed.IsExcluded || closed.Timing.Status == OfflineUtcStatus.Equal || closed.Timing.Status == OfflineUtcStatus.Rollback)
            {
                return pending;
            }

            if (pending.Count == ProgressSaveLedger.MaximumDetailedIntervals)
            {
                capacityReached = true;
                return pending;
            }

            var retained = new List<SessionAbsence>(pending) { closed };
            return retained.AsReadOnly();
        }

        internal ProgressSaveObservation CaptureRestartUtc()
        {
            _busy = true;
            try { return ToSaveObservation(0, ReadUtc()); }
            finally { _busy = false; }
        }

        private static SessionAbsence PrepareRestartAbsence(Result basis, ProgressSaveObservation entry, NumericBudget budget)
        {
            var payload = basis.File.Original.Payload;
            var start = RestartStart(basis, payload, out string startBoundaryId);
            var timing = OfflineUtcInterval.MeasureSamples(start, entry, budget);
            var time = payload.Time;
            long tail = time.Pending.Count == 0 ? time.LastCompletedReceipt : time.Pending[time.Pending.Count - 1].Receipt;
            return new SessionAbsence(start, payload.Lifecycle.Paused, tail, basis, startBoundaryId).WithEnd(entry)
                .Close(timing, timing.RawDuration != null && payload.Lifecycle.Paused);
        }

        private static ProgressSaveObservation RestartStart(Result basis, ProgressSavePayload payload, out string startBoundaryId)
        {
            startBoundaryId = null;
            var observation = payload.Observation;
            if (basis.Status == Decision.BackupReady || basis.Status == Decision.SuccessorReady)
            {
                return UnmeasuredObservation(observation.Revision, "OfflineBackupLineageUnresolved");
            }

            if (basis.WriteBlock != null)
            {
                return UnmeasuredObservation(observation.Revision, basis.WriteBlock.Code);
            }

            if (payload.Lifecycle.TimeFaulted)
            {
                return UnmeasuredObservation(observation.Revision, "OfflineRestartClockFaulted");
            }

            var ledger = payload.Ledger;
            var latest = ledger.Intervals.Count == 0 ? null : ledger.Intervals[ledger.Intervals.Count - 1];
            if (latest != null && latest.End == null)
            {
                var start = latest.Start;
                bool matches = MatchesRestartCaptureGeneration(basis, payload, latest, start)
                    && start.ObservationRevision == observation.Revision
                    && start.Paused == payload.Lifecycle.Paused;
                if (matches && payload.Lifecycle.Suspended && start.Role == BoundaryRole.Suspend
                    && start.UtcTicks == payload.Lifecycle.WallStartUtcTicks)
                {
                    startBoundaryId = start.BoundaryId;
                    return new ProgressSaveObservation(observation.Revision, start.UtcStatus, start.UtcTicks, start.Diagnostic);
                }

                if (matches && !payload.Lifecycle.Suspended && start.Role == BoundaryRole.Observation
                    && start.UtcStatus == observation.UtcStatus && start.UtcTicks == observation.UtcTicks && start.Diagnostic == observation.Diagnostic)
                {
                    startBoundaryId = start.BoundaryId;
                    return observation;
                }

                return UnmeasuredObservation(observation.Revision, "OfflineRestartStartUnverified");
            }

            if (payload.Lifecycle.Suspended || (latest != null && MatchesRestartCaptureGeneration(basis, payload, latest, latest.End)
                && latest.End.ObservationRevision >= observation.Revision))
            {
                return UnmeasuredObservation(observation.Revision, "OfflineRestartStartUnverified");
            }

            return observation;
        }

        private static bool MatchesRestartCaptureGeneration(Result basis, ProgressSavePayload current, Interval interval, Boundary boundary)
        {
            string generationId = boundary.GenerationId;
            if (generationId == current.Ledger.GenerationId) { return true; }
            if (generationId != current.Ledger.ParentGenerationId) { return false; }

            foreach (var file in basis.Observation.Files)
            {
                if (file.File.Role != StorageFileRole.PreviousNormal || file.VerifiedRestore == null) { continue; }
                var previous = file.Original.Payload;
                if (previous.Ledger.GenerationId != generationId || previous.Ledger.LineageId != current.Ledger.LineageId) { return false; }
                var oldCheckpoint = previous.Ledger.Checkpoint;
                var newCheckpoint = current.Ledger.Checkpoint;
                var oldAnchor = oldCheckpoint.GenerationAnchor;
                var newAnchor = newCheckpoint.GenerationAnchor;
                bool summarized = oldCheckpoint.RetiredThroughIntervalOrdinal < newCheckpoint.RetiredThroughIntervalOrdinal
                    || (newAnchor != null && (oldAnchor == null || oldAnchor.Sequence < newAnchor.Sequence));
                var oldIntervals = previous.Ledger.Intervals;
                var oldInterval = oldIntervals.Count == 0 ? null : oldIntervals[oldIntervals.Count - 1];
                if (oldInterval == null || oldInterval.Ordinal != interval.Ordinal) { return false; }
                var oldBoundary = interval.End == null ? (oldInterval.End == null ? oldInterval.Start : null) : oldInterval.End;
                return summarized && oldBoundary != null && oldBoundary.BoundaryId == boundary.BoundaryId
                    && oldBoundary.GenerationId == generationId && oldBoundary.ObservationRevision == boundary.ObservationRevision
                    && oldBoundary.Role == boundary.Role && oldBoundary.UtcStatus == boundary.UtcStatus
                    && oldBoundary.UtcTicks == boundary.UtcTicks && oldBoundary.Diagnostic == boundary.Diagnostic
                    && oldBoundary.Paused == boundary.Paused && previous.Capture.GameplayRevision == current.Capture.GameplayRevision
                    && previous.Observation.Revision == current.Observation.Revision
                    && previous.Observation.UtcStatus == current.Observation.UtcStatus
                    && previous.Observation.UtcTicks == current.Observation.UtcTicks
                    && previous.Observation.Diagnostic == current.Observation.Diagnostic
                    && previous.Lifecycle.Suspended == current.Lifecycle.Suspended
                    && previous.Lifecycle.Paused == current.Lifecycle.Paused
                    && previous.Lifecycle.WallStartUtcTicks == current.Lifecycle.WallStartUtcTicks;
            }
            return false;
        }
    }
}
