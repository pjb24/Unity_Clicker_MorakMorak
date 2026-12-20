using System;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using SaveBasis = MorakMorak.Application.ProgressSaveRecovery.Result;

namespace MorakMorak.Application
{
    // Admission, capture and delivery stay on the session owner thread.
    // Dispatched work owns its sealed capture even after this binding closes.
    internal sealed partial class SessionSavePump
    {
        private readonly SessionSaveRequests _requests;
        private readonly Action<Action> _dispatch;
        private readonly Action<Action> _returnToOwner;
        private SaveBasis _basis;
        private bool _drainPending;
        private bool _drainSuspend;

        internal SessionSavePump(SessionSaveRequests requests, SessionProgressRestore.Applied startup,
            Action<Action> dispatch, Action<Action> returnToOwner)
        {
            _requests = requests;
            _dispatch = dispatch;
            _returnToOwner = returnToOwner;
            LastDiagnostic = startup.Basis.WriteBlock;
            if (LastDiagnostic == null)
            {
                SetBasis(startup.Basis);
                _drainPending = startup.InitialSave != null;
                _requests.EvaluateForeground();
            }
        }

        internal SessionProgressSave.Outcome LastOutcome { get; private set; }
        internal FeatureDiagnostic LastDiagnostic { get; private set; }
        private StoragePublishMode Mode => _basis.Status == Decision.NoData ? StoragePublishMode.Create : StoragePublishMode.Rotate;

        internal void Tick()
        {
            if (_basis == null) { return; }
            var evaluation = _requests.EvaluateForeground();
            if (evaluation.Diagnostic != null && evaluation.Diagnostic.Code != "StorageAdmissionBusy")
            {
                LastDiagnostic = evaluation.Diagnostic;
            }
            if (evaluation.Request != null && evaluation.Request.Ticket != null)
            {
                SealAndDispatch(evaluation.Request.Ticket);
                return;
            }
            if (!_drainPending || _requests.HostWritePending || evaluation.Status == SessionSaveRequests.EvaluationStatus.Inactive) { return; }

            DrainPending(inline: false);
        }

        internal void AfterBoundary(bool closing = false, bool suspend = false)
        {
            var boundary = _requests.LastBoundary;
            if (boundary == null || _basis == null) { return; }
            _drainSuspend = false;
            var work = _requests.TakeBoundaryWork();
            if (work != null)
            {
                Dispatch(work, inline: closing || suspend);
                return;
            }
            if (boundary.Request != null && boundary.Request.Status == ProgressSaveAdmission.AdmissionStatus.Pending)
            {
                _drainPending = true;
                if (suspend)
                {
                    if (_requests.HostWritePending) { _drainSuspend = true; }
                    else { DrainPending(inline: true); }
                }
            }
            if (boundary.Request != null && boundary.Request.Ticket != null)
            {
                _requests.ReportSealFailure(boundary.Request.Ticket);
            }
            if (boundary.Diagnostic != null) { LastDiagnostic = boundary.Diagnostic; }
        }

        private void DrainPending(bool inline)
        {
            _drainPending = false;
            _drainSuspend = false;
            var pending = _requests.TakePending();
            if (pending.Ticket != null) { SealAndDispatch(pending.Ticket, inline); }
        }

        private void SealAndDispatch(ProgressSaveAdmission.Ticket ticket, bool inline = false)
        {
            var sealedWork = _requests.Seal(ticket, Mode, _basis);
            if (sealedWork.IsValid) { Dispatch(sealedWork.Value, inline); }
            else
            {
                LastDiagnostic = sealedWork.Error;
                _requests.ReportSealFailure(ticket);
                _drainPending = true;
            }
        }

        private void Dispatch(SessionProgressSave.Work work, bool inline)
        {
            _requests.HostWritePending = true;
            if (inline || _dispatch == null || _returnToOwner == null)
            {
                Run(work, completion => completion());
                return;
            }
            _dispatch(() => Run(work, _returnToOwner));
        }

        private void Run(SessionProgressSave.Work work, Action<Action> post)
        {
            var outcome = _requests.Save.Execute(work);
            FeatureValidationResult<SaveBasis> next = null;
            if (outcome.Status == PublicationStatus.WriteConfirmed && outcome.Evidence == EvidenceState.Clear)
            {
                try { next = _requests.Save.ReadConfirmedBasis(outcome); }
                catch (Exception error)
                {
                    next = FeatureValidationResult<SaveBasis>.Failure(new FeatureDiagnostic("StorageSaveBasisUnavailable", "storage.schedule",
                        details: error.GetType().Name));
                }
            }
            post(() => Deliver(outcome, next));
        }

        private void Deliver(SessionProgressSave.Outcome outcome, FeatureValidationResult<SaveBasis> next)
        {
            _requests.HostWritePending = false;
            var delivery = _requests.ReportCompletion(outcome);
            LastOutcome = outcome;
            LastDiagnostic = delivery.Error ?? outcome.Diagnostic ?? outcome.ReleaseDiagnostic ?? (next == null ? null : next.Error);
            if (!delivery.IsValid || !delivery.Value.CurrentResult) { return; }

            if (next != null && next.IsValid) { SetBasis(next.Value); }
            else if (outcome.Status == PublicationStatus.WriteConfirmed || outcome.Evidence != EvidenceState.Clear)
            {
                _basis = null;
                _requests.ClearLifecycleBasis();
            }
            _drainPending = _basis != null;
            if (_drainPending && _drainSuspend && !_offlineScheduled) { DrainPending(inline: true); }
        }

        private void SetBasis(SaveBasis basis)
        {
            _basis = basis;
            var error = _requests.SetLifecycleBasis(Mode, basis);
            if (error == null) { return; }
            LastDiagnostic = error;
            _basis = null;
            _requests.ClearLifecycleBasis();
        }
    }
}
