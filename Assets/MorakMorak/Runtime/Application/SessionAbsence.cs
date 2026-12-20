using System;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    // One original boundary. Immutable copies keep the same identity as the exit
    // sample and the closing result are acquired.
    public sealed class SessionAbsence
    {
        internal SessionAbsence(ProgressSaveObservation start, bool paused, long lastForegroundReceipt, Result restoreBasis = null,
            string startBoundaryId = null)
            : this(new object(), startBoundaryId ?? Guid.NewGuid().ToString("N"), null, start, paused, lastForegroundReceipt,
                restoreBasis, null, null, false)
        {
        }

        private SessionAbsence(object identity, string startBoundaryId, string endBoundaryId, ProgressSaveObservation start,
            bool paused, long lastForegroundReceipt, Result restoreBasis, ProgressSaveObservation end,
            OfflineUtcInterval timing, bool excluded)
        {
            Identity = identity;
            StartBoundaryId = startBoundaryId;
            EndBoundaryId = endBoundaryId;
            Start = start;
            WasPaused = paused;
            LastForegroundReceipt = lastForegroundReceipt;
            RestoreBasis = restoreBasis;
            End = end;
            Timing = timing;
            IsExcluded = excluded;
        }

        public object Identity { get; }
        internal string StartBoundaryId { get; }
        internal string EndBoundaryId { get; }
        public ProgressSaveObservation Start { get; }
        public ProgressSaveObservation End { get; }
        public bool WasPaused { get; }
        internal long LastForegroundReceipt { get; }
        public Result RestoreBasis { get; }
        public OfflineUtcInterval Timing { get; }
        public bool IsClosed => Timing != null;
        public bool IsExcluded { get; }

        internal SessionAbsence WithEnd(ProgressSaveObservation end) =>
            End != null ? this : new SessionAbsence(Identity, StartBoundaryId, Guid.NewGuid().ToString("N"), Start, WasPaused,
                LastForegroundReceipt, RestoreBasis, end, Timing, IsExcluded);

        internal SessionAbsence Close(OfflineUtcInterval timing, bool excluded) =>
            new SessionAbsence(Identity, StartBoundaryId, EndBoundaryId, Start, WasPaused, LastForegroundReceipt, RestoreBasis, End, timing, excluded);

        internal SessionAbsence RebaseRestore(Result previous, Result current) => ReferenceEquals(RestoreBasis, previous)
            ? new SessionAbsence(Identity, StartBoundaryId, EndBoundaryId, Start, WasPaused, LastForegroundReceipt, current, End, Timing, IsExcluded)
            : this;
    }
}
