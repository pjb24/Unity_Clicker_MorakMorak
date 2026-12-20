using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MorakMorak.Contracts;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        private readonly ConditionalWeakTable<ProgressSaveObservation, string> _observationBoundaryIds =
            new ConditionalWeakTable<ProgressSaveObservation, string>();

        internal sealed class OfflineOpening
        {
            internal OfflineOpening(SessionProgressCapture capture, ProgressSaveObservation observation, string id, BoundaryRole role)
            {
                Capture = capture;
                Observation = observation;
                Id = id;
                Role = role;
            }

            internal SessionProgressCapture Capture { get; }
            internal ProgressSaveObservation Observation { get; }
            internal string Id { get; }
            internal BoundaryRole Role { get; }
        }

        internal FeatureValidationResult<OfflineOpening> CaptureOfflineBoundary(ProgressSaveAdmission.Binding binding, NumericBudget budget)
        {
            if (_restoreTicket != null)
            {
                return Failure<OfflineOpening>(Diagnostic("SessionRestoreInProgress", "restore"));
            }
            var source = _holder;
            var captured = CaptureProgress(binding.Owner, binding.Source, budget);
            if (!captured.IsValid) { return Failure<OfflineOpening>(captured.Error); }
            var capture = captured.Value;
            var sample = capture.Observation;
            if (capture.Lifecycle.Suspended)
            {
                var absence = source.Absence;
                if (absence == null || absence.IsClosed || absence.Start.Revision != capture.Capture.ObservationRevision
                    || absence.Start.UtcTicks != capture.Lifecycle.WallStartUtcTicks || absence.WasPaused != capture.Lifecycle.Paused)
                {
                    return Failure<OfflineOpening>(Diagnostic("OfflineStartEvidenceMismatch", "offline.utc.start"));
                }
                return FeatureValidationResult<OfflineOpening>.Success(new OfflineOpening(capture, absence.Start, absence.StartBoundaryId, BoundaryRole.Suspend));
            }

            string id = _observationBoundaryIds.GetValue(sample, _ => Guid.NewGuid().ToString("N"));
            return FeatureValidationResult<OfflineOpening>.Success(new OfflineOpening(capture, sample, id, BoundaryRole.Observation));
        }

        internal bool OwnsClosedOfflineAbsence(SessionAbsence absence)
        {
            if (_restoreTicket != null || absence == null || !absence.IsClosed || absence.End == null) { return false; }
            if (ReferenceEquals(_holder.Absence, absence)) { return true; }
            foreach (var pending in _holder.PendingAbsences)
            {
                if (ReferenceEquals(pending, absence)) { return true; }
            }
            return false;
        }

        internal FeatureDiagnostic ConfirmOfflineBoundary(Func<FeatureDiagnostic> confirm)
        {
            if (_restoreTicket != null) { return Diagnostic("SessionRestoreInProgress", "restore"); }
            _busy = true;
            try { return confirm(); }
            finally { _busy = false; }
        }

        internal object CaptureOfflineHistoryReferences(ProgressSaveLedger ledger, HashSet<long> pinned)
        {
            var source = _holder;
            foreach (var segment in source.Pending.Pending)
            {
                if (segment.OfflineSpan != null) { pinned.Add(segment.OfflineSpan.IntervalOrdinal); }
            }
            if (source.Queue != null)
            {
                foreach (var range in source.Queue.Staged) { pinned.Add(range.ApprovedSpan.IntervalOrdinal); }
                foreach (var ordinal in source.Queue.Awaiting) { pinned.Add(ordinal); }
            }
            var starts = new HashSet<string>(StringComparer.Ordinal);
            foreach (var absence in source.PendingAbsences) { starts.Add(absence.StartBoundaryId); }
            foreach (var interval in ledger.Intervals)
            {
                if (starts.Contains(interval.Start.BoundaryId)) { pinned.Add(interval.Ordinal); }
            }
            return source;
        }

        internal bool MatchesOfflineHistoryReferences(object source) => ReferenceEquals(_holder, source);
    }
}
