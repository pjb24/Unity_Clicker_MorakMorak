using System;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    internal sealed partial class SessionSavePump
    {
        private Func<string, OfflinePolicySource> _findPolicy;
        private Action<SessionProgressSave.OfflineAdoptionOutcome> _notifyOffline;
        private bool _offlineScheduled;
        private bool _offlineHeld;
        private bool _offlineInputHeld;
        private bool _offlineRecoveryRequired;
        internal FeatureDiagnostic OfflineDiagnostic { get; private set; }
        internal SessionProgressSave.OfflineAdoptionOutcome LastOfflineSettlement { get; private set; }
        internal bool IsOfflineInputBlocked => _offlineScheduled && (!_offlineHeld || _offlineInputHeld);
        internal bool HasOfflineWork => _offlineScheduled;

        internal void EnableOffline(OfflinePolicySource policy, Func<string, OfflinePolicySource> findPolicy,
            Action<SessionProgressSave.OfflineAdoptionOutcome> notify)
        {
            if (policy == null) { return; }
            _requests.OfflinePolicy = policy;
            _findPolicy = findPolicy;
            _notifyOffline = notify;
            var session = _requests.Binding.Session;
            if (_basis != null && (session.HasQueuedOfflineTime || FindLiveInterval(session) != null))
            {
                _offlineScheduled = true;
            }
        }

        internal bool OnResume()
        {
            if (_requests.OfflinePolicy == null) { return false; }
            var session = _requests.Binding.Session;
            if (FindLiveInterval(session) == null && !session.HasQueuedOfflineTime && !_requests.HostWritePending
                && !_offlineScheduled)
            {
                if (session.Absence != null && session.Absence.Timing.Status == OfflineUtcStatus.Forward && !session.Absence.IsExcluded)
                {
                    OfflineDiagnostic = new FeatureDiagnostic("OfflineStartEvidenceUnavailable", "offline.resume");
                }
                return false;
            }
            if (_offlineHeld && !_offlineRecoveryRequired && OfflineDiagnostic != null && OfflineDiagnostic.Code == "StorageCapabilityUnavailable")
            {
                _offlineHeld = false;
                OfflineDiagnostic = null;
            }
            _offlineScheduled = true;
            return true;
        }

        internal bool ProcessOffline()
        {
            if (!_offlineScheduled || _offlineHeld || _requests.HostWritePending) { return false; }
            var binding = _requests.Binding;
            var session = binding.Session;
            if (session.Lifecycle.State == "Paused" || session.Lifecycle.State.StartsWith("Suspended", StringComparison.Ordinal)) { return false; }
            if (_basis == null || _basis.Candidate == null || _basis.WriteBlock != null)
            {
                return HoldOffline(LastDiagnostic ?? new FeatureDiagnostic("OfflineProgressEvidenceUnavailable", "offline.resume"), session.HasQueuedOfflineTime);
            }

            try { return ProcessOffline(binding, session); }
            catch (Exception error)
            {
                return HoldOffline(new FeatureDiagnostic("OfflineResumeFailed", "offline.resume", details: error.GetType().Name),
                    session.HasQueuedOfflineTime);
            }
        }

        private bool ProcessOffline(ProgressSaveAdmission.Binding binding, GameSession session)
        {
            var save = _requests.Save;
            var stamp = session.Current.Gameplay.State.Stamp;
            var staged = session.StagedOfflineRanges.FirstOrDefault();
            var live = FindLiveInterval(session);
            var absence = live == null ? null : FindAbsence(session, live);
            var numbers = new NumericPolicy(new NumericBudget());
            var recorded = _basis.Candidate.Payload.Ledger.Intervals.FirstOrDefault(row => row.End != null && HasRemaining(row, numbers));
            OfflineIntervalAllocation allocation;
            if (staged != null)
            {
                allocation = staged.Allocation;
            }
            else if (recorded != null)
            {
                var recovered = save.PrepareRecoveredOfflineAllocation(binding, stamp, _basis, recorded.Ordinal, _requests.OfflinePolicy, _findPolicy);
                if (!recovered.IsValid) { return HoldOffline(recovered.Error, true); }
                allocation = recovered.Value;
            }
            else if (live != null)
            {
                if (absence.IsExcluded || absence.Timing.Status != OfflineUtcStatus.Forward)
                {
                    return CloseWithoutAward(binding, absence);
                }
                var prepared = save.PrepareLiveOfflineAllocation(binding, stamp, _basis, absence, live, _requests.OfflinePolicy, _findPolicy);
                if (!prepared.IsValid) { return HoldOffline(prepared.Error, true); }
                allocation = prepared.Value;
                if (allocation.Held.Numerator.Sign != 0) { return HoldOffline(allocation.Diagnostic, session.HasQueuedOfflineTime); }
                if (allocation.RemainingApproved.Numerator.IsZero) { return CloseWithoutAward(binding, absence); }
            }
            else
            {
                var latest = session.Absence;
                if (latest != null && latest.IsClosed && !latest.IsExcluded && latest.Timing.Status == OfflineUtcStatus.Forward
                    && !_basis.Candidate.Payload.Ledger.Intervals.Any(row => row.Start.BoundaryId == latest.StartBoundaryId))
                {
                    OfflineDiagnostic = new FeatureDiagnostic("OfflineStartEvidenceUnavailable", "offline.resume");
                }
                _offlineScheduled = false;
                _offlineInputHeld = false;
                return false;
            }

            var pending = session.UnsettledTime;
            if (staged == null && !pending.Pending.Any(row => row.OfflineSpan != null
                && row.OfflineSpan.IntervalOrdinal == allocation.Evidence.Interval.Ordinal))
            {
                var queued = save.QueueOfflineInterval(binding, stamp, allocation);
                if (!queued.IsValid) { return HoldOffline(queued.Error, session.HasQueuedOfflineTime); }
                staged = queued.Value.FirstOrDefault();
            }

            var first = pending.Pending.FirstOrDefault();
            ExactValue from;
            ExactValue to;
            if (session.HasStagedOfflineHead && staged != null)
            {
                from = staged.ResumeFrom;
                to = staged.ApprovedSpan.To;
            }
            else if (first != null && first.OfflineSpan != null)
            {
                from = numbers.Add(first.OfflineSpan.From, pending.HeadConsumed);
                to = first.OfflineSpan.To;
            }
            else
            {
                // Drain foreground time in the same bounded batches as the gameplay tick.
                var advanced = session.Advance(segmentCount: 1);
                return advanced.IsSuccessful || HoldOffline(advanced.Error, session.HasQueuedOfflineTime);
            }

            return ApplySettlement(binding, stamp, allocation, from, numbers.Subtract(to, from));
        }

        private bool ApplySettlement(ProgressSaveAdmission.Binding binding, GameplayStamp stamp, OfflineIntervalAllocation allocation,
            ExactValue from, ExactValue duration)
        {
            var save = _requests.Save;
            var candidate = save.PrepareOfflineSettlement(binding, stamp, allocation, from, duration);
            if (!candidate.IsValid) { return HoldOffline(candidate.Error, true); }
            var write = save.PrepareOfflineSettlementWrite(binding, candidate.Value);
            if (!write.IsValid) { return HoldOffline(write.Error, true); }
            var staged = save.StageOfflineSettlement(write.Value);
            if (!staged.IsReady) { return HoldOffline(staged.Diagnostic, true); }
            var publication = save.PublishOfflineWrite(staged);
            if (!publication.AwaitingAdoption)
            {
                _offlineRecoveryRequired = publication.Status == PublicationStatus.OutcomeUnknown || publication.Evidence != ProgressSaveRecovery.EvidenceState.Clear;
                return HoldOffline(publication.Diagnostic, true);
            }
#if UNITY_ANDROID && !UNITY_EDITOR && DEVELOPMENT_BUILD && MORAKMORAK_SAVE_VERIFICATION
            var request = staged.Prepublication.Ready.Publication;
            if (AndroidSaveVerification.IsSelected(request, AndroidSaveVerification.AfterW6))
            {
                var receipt = publication.ConfirmedReceipt;
                var ledger = publication.ConfirmedEnvelope.Payload.Ledger;
                var guarantees = publication.Finalization.Verification.Publication.PortResult.ObservedGuarantees;
                AndroidSaveVerification.StopAt(request, AndroidSaveVerification.AfterW6,
                    $"verified=write-confirmed observedGuarantees={guarantees} release={publication.ReleaseDiagnostic?.Code ?? "none"}"
                    + $" generation={ledger.GenerationId} sequence={ledger.GenerationSequence} interval={receipt.Span.IntervalOrdinal}"
                    + $" from={receipt.Span.From} to={receipt.Span.To} gameplayRevision={receipt.GameplayRevision}");
            }
#endif
            var applied = save.AdoptOfflineWrite(publication);
            if (!applied.IsValid)
            {
                _offlineRecoveryRequired = true;
                return HoldOffline(applied.Error, true);
            }
            LastOfflineSettlement = applied.Value;
            var delivery = save.ReportOfflineSettlement(applied.Value, _notifyOffline);
            OfflineDiagnostic = delivery.IsValid ? delivery.Value.NotificationError : delivery.Error;
            if (applied.Value.ReleaseDiagnostic != null)
            {
                _offlineRecoveryRequired = true;
                return HoldOffline(applied.Value.ReleaseDiagnostic, true);
            }
            SetBasis(applied.Value.Basis);
            _drainPending = true;
            return true;
        }

        private bool CloseWithoutAward(ProgressSaveAdmission.Binding binding, SessionAbsence absence)
        {
            var closure = _requests.Save.PrepareOfflineBoundaryPartition(binding, _basis, absence, _requests.OfflinePolicy,
                findHistoricalPolicy: _findPolicy);
            if (!closure.IsValid) { return HoldOffline(closure.Error, binding.Session.HasQueuedOfflineTime); }
            var request = _requests.TakePending();
            if (request.Ticket == null) { request = _requests.RequestManual("OfflineBoundary"); }
            if (request.Ticket == null)
            {
                return HoldOffline(request.Diagnostic, binding.Session.HasQueuedOfflineTime);
            }
            var work = _requests.Save.Seal(request.Ticket, StoragePublishMode.Rotate, _basis, null,
                observeForeground: false, closingBoundary: closure.Value);
            if (!work.IsValid)
            {
                _requests.ReportSealFailure(request.Ticket);
                return HoldOffline(work.Error, binding.Session.HasQueuedOfflineTime);
            }
            Dispatch(work.Value, inline: true);
            if (LastOutcome.Status != PublicationStatus.WriteConfirmed || _basis == null || ReferenceEquals(_basis, closure.Value.Basis))
            {
                return HoldOffline(LastDiagnostic, binding.Session.HasQueuedOfflineTime);
            }
            binding.Session.AdoptExcludedAbsence(_basis, absence, closure.Value.Interval.Ordinal);
            return true;
        }

        private bool HoldOffline(FeatureDiagnostic error, bool blockInput)
        {
            OfflineDiagnostic = error ?? new FeatureDiagnostic("OfflineSettlementUnavailable", "offline.resume");
            _offlineHeld = true;
            _offlineInputHeld = blockInput;
            return true;
        }

        private Interval FindLiveInterval(GameSession session) =>
            _basis == null || _basis.Candidate == null ? null : _basis.Candidate.Payload.Ledger.Intervals
                .FirstOrDefault(row => row.End == null && FindAbsence(session, row) != null);

        private static SessionAbsence FindAbsence(GameSession session, Interval row)
        {
            var absence = session.Absence;
            if (absence != null && absence.IsClosed && absence.StartBoundaryId == row.Start.BoundaryId) { return absence; }
            return session.PendingAbsences.FirstOrDefault(value => value.StartBoundaryId == row.Start.BoundaryId);
        }

        private static bool HasRemaining(Interval interval, NumericPolicy numbers)
        {
            var approved = ExactValue.Zero;
            foreach (var span in interval.Spans)
            {
                if (span.Disposition == DispositionKind.Approved) { approved = numbers.Add(approved, numbers.Subtract(span.RawTo, span.RawFrom)); }
            }
            return numbers.Compare(approved, interval.Consumed) > 0;
        }
    }
}
