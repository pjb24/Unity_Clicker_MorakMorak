using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        internal IReadOnlyList<OfflineQueueRange> StagedOfflineRanges =>
            _holder.Queue == null ? Array.Empty<OfflineQueueRange>() : _holder.Queue.Staged;

        internal FeatureDiagnostic CommitOfflineAdoption(ProgressSaveAdmission.Binding binding, Result confirmed,
            OfflineSettlementWriteCandidate settlement, OfflineHistoryWriteCandidate history, NumericBudget budget,
            out SessionProgressCapture capture)
        {
            capture = null;
            var source = _holder;
            var expected = settlement == null ? history.Basis : settlement.Queue.Boundary.Basis;
            var diagnostic = binding.Check();
            if (diagnostic != null) { return diagnostic; }
            if (_restoreTicket != null || (settlement == null ? !MatchesOfflineHistoryReferences(history.Session)
                : !MatchesOfflineHead(settlement.Queue.Settlement.Head)))
            {
                return Diagnostic("StaleOfflineSettlement", "offline.settlement");
            }
            if (settlement != null)
            {
                var features = _configuration.CheckOfflineProduction(source.Root.Applied);
                if (!features.IsValid) { return features.Error; }
                if (!features.Value.AreAvailable) { return Diagnostic("OfflineCurrentFeatureBlocked", "offline.settlement"); }
            }

            var intervals = confirmed.Candidate.Payload.Ledger.Intervals.ToDictionary(interval => interval.Ordinal);
            var closed = new HashSet<string>(StringComparer.Ordinal);
            if (settlement != null)
            {
                foreach (var interval in intervals.Values.Where(interval => interval.End != null)) { closed.Add(interval.Start.BoundaryId); }
            }
            var rebased = new Dictionary<SessionAbsence, SessionAbsence>();
            SessionAbsence Rebase(SessionAbsence absence)
            {
                if (absence == null || closed.Contains(absence.StartBoundaryId)) { return absence; }
                if (!rebased.TryGetValue(absence, out var next))
                {
                    next = absence.RebaseRestore(expected, confirmed);
                    rebased.Add(absence, next);
                }
                return next;
            }
            var pendingAbsences = Array.AsReadOnly(source.PendingAbsences.Where(absence => !closed.Contains(absence.StartBoundaryId))
                .Select(Rebase).ToArray());
            var currentAbsence = Rebase(source.Absence);

            Holder nextHolder;
            if (settlement == null)
            {
                var queue = source.Queue;
                if (queue != null)
                {
                    if (queue.HasBarrier && queue.Basis.ReadVersion != expected.ReadVersion)
                    {
                        return Diagnostic("OfflineProgressEvidenceMismatch", OfflineQueueField);
                    }
                    var allocations = new Dictionary<OfflineIntervalAllocation, OfflineIntervalAllocation>();
                    var ranges = new List<OfflineQueueRange>(queue.Staged.Count);
                    foreach (var range in queue.Staged)
                    {
                        var allocation = range.Allocation;
                        if (!allocations.TryGetValue(allocation, out var updated))
                        {
                            if (!intervals.TryGetValue(range.ApprovedSpan.IntervalOrdinal, out var interval))
                            {
                                return Diagnostic("InconsistentSaveHistory", OfflineQueueField);
                            }
                            updated = allocation.RebaseCompaction(allocation.Evidence.RebaseCompaction(confirmed, interval), Rebase(allocation.Absence));
                            allocations.Add(allocation, updated);
                        }
                        int index = 0;
                        while (index < allocation.Spans.Count && !ReferenceEquals(allocation.Spans[index], range.RawRange)) { index++; }
                        if (index >= updated.Spans.Count) { return Diagnostic("InconsistentSaveHistory", OfflineQueueField); }
                        ranges.Add(new OfflineQueueRange(updated, updated.Spans[index], range.ApprovedSpan.From, range.ApprovedSpan.To, range.ResumeFrom));
                    }
                    queue = queue.AfterCompaction(confirmed, ranges.AsReadOnly());
                }
                nextHolder = source.With(queue: queue, absence: currentAbsence, pendingAbsences: pendingAbsences);
            }
            else
            {
                var envelope = confirmed.Candidate;
                var bound = confirmed.File.VerifiedRestore.BindSettlement(envelope, source.Root.Gameplay.State.Stamp);
                if (!bound.IsValid) { return bound.Error; }
                var payload = envelope.Payload;
                var time = bound.Value.Time;
                var state = new GameStateSnapshot(time.Stamp, payload.State.ResourceId, payload.State.Balance, payload.State.Automations);
                var gameplay = _states.Validate(state, bound.Value.Facts, budget);
                if (!gameplay.IsValid) { return gameplay.Error; }
                var checkedTime = _time.Validate(time, budget);
                if (!checkedTime.IsValid) { return checkedTime.Error; }

                var root = new SessionSnapshot(source.Root.Applied, source.Root.Definition, gameplay.Value, time);
                nextHolder = source.With(root: root, pending: time, queue: source.Queue.AfterSettlement(confirmed, time),
                    absence: currentAbsence, pendingAbsences: pendingAbsences);
                capture = CreateProgressCapture(binding.Owner, binding.Source, nextHolder);
            }
            _busy = true;
            _holder = nextHolder;
            return null;
        }

        internal IReadOnlyList<FeatureDiagnostic> NotifyOfflineAdoption(bool settled)
        {
            try
            {
                if (!settled) { return Array.Empty<FeatureDiagnostic>(); }
                var request = new Request(new NumericBudget(), _holder.Root.Gameplay.State.Stamp.Revision);
                NotifyPublished(_holder.Root, request);
                return request.Notifications.AsReadOnly();
            }
            finally { _busy = false; }
        }
    }
}
