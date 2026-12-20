using System;
using System.Collections.Generic;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class SessionSaveRequests
    {
        private ProgressSaveRecovery.Result _lifecycleBasis;
        private StoragePublishMode _lifecycleMode;
        private SessionProgressSave.Work _boundaryWork;

        public sealed class BoundaryResult
        {
            internal BoundaryResult(string reason, ProgressSaveAdmission.Result request, SessionProgressSave.Work work,
                FeatureDiagnostic diagnostic, FeatureDiagnostic observationDiagnostic = null)
            {
                Reason = reason;
                Request = request;
                Work = work;
                Diagnostic = diagnostic;
                ObservationDiagnostic = observationDiagnostic;
            }

            public string Reason { get; }
            public ProgressSaveAdmission.Result Request { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ObservationDiagnostic { get; }
            internal SessionProgressSave.Work Work { get; }
        }

        public BoundaryResult LastBoundary { get; private set; }
        public IReadOnlyList<ProgressSaveAdmission.Intent> RetiredIntents { get; private set; } = Array.Empty<ProgressSaveAdmission.Intent>();

        // The owner supplies the most recent verified file basis. Closing only seals work from
        // this basis, without waiting for a new disk observation or draining an active operation.
        public FeatureDiagnostic SetLifecycleBasis(StoragePublishMode mode, ProgressSaveRecovery.Result basis)
        {
            if (basis == null)
            {
                throw new ArgumentNullException(nameof(basis));
            }

            if (mode != StoragePublishMode.Create && mode != StoragePublishMode.Rotate)
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            var diagnostic = _binding.Check();
            if (diagnostic != null)
            {
                return diagnostic;
            }

            if (!_save.Admission.IsCurrentBinding(_binding))
            {
                return new FeatureDiagnostic("StorageAdmissionStale", Field);
            }

            _lifecycleMode = mode;
            _lifecycleBasis = basis;
            return null;
        }

        public SessionProgressSave.Work TakeBoundaryWork() => Interlocked.Exchange(ref _boundaryWork, null);

        internal void ClearLifecycleBasis() { _lifecycleBasis = null; }

        internal bool Targets(GameSession session) => ReferenceEquals(_binding.Session, session);

        internal void RequestBoundary(string reason) => RecordBoundary(PrepareBoundary(reason, closing: false));

        internal BoundaryResult PrepareClose() => PrepareBoundary("Close", closing: true);

        internal void FinishClose(BoundaryResult result, bool closed)
        {
            if (closed)
            {
                RetiredIntents = _save.Admission.DetachClosedSession(_binding);
                RecordBoundary(result);
                return;
            }

            if (result.Work != null)
            {
                var ticket = result.Work.Ticket;
                _save.Admission.Cancel(ticket);
                _save.Admission.Complete(ticket);
            }

            LastBoundary = new BoundaryResult(result.Reason, result.Request, null,
                result.Diagnostic ?? new FeatureDiagnostic("StorageCloseNotCompleted", Field), result.ObservationDiagnostic);
        }

        private BoundaryResult PrepareBoundary(string reason, bool closing)
        {
            if (_delivering)
            {
                return new BoundaryResult(reason, null, null, DeliveryBusy());
            }

            var basis = _lifecycleBasis;
            if (basis == null)
            {
                return new BoundaryResult(reason, null, null, new FeatureDiagnostic("StorageSaveBasisUnavailable", Field));
            }

            var mode = _lifecycleMode;
            if (closing && OfflinePolicy != null && !_save.HasUnsavedProgress(_binding) && _binding.Session.Lifecycle.State.StartsWith("Suspended", StringComparison.Ordinal))
            {
                return new BoundaryResult(reason, null, null, null);
            }
            var request = _save.Admission.RequestLifecycleSave(_binding, reason, closing, HostWritePending);
            if (request.Status != ProgressSaveAdmission.AdmissionStatus.Started)
            {
                return new BoundaryResult(reason, request, null, request.Diagnostic);
            }

            var budget = new NumericBudget();
            FeatureDiagnostic observation = null;
            var session = _binding.Session;
            if (closing && session.HasSaveForeground && !session.Lifecycle.TimeFaulted)
            {
                observation = session.Observe(budget).Error;
            }

            var sealedWork = _save.Seal(request.Ticket, mode, basis, budget, observeForeground: false, openingPolicy: OfflinePolicy,
                openObservation: closing);
            return new BoundaryResult(reason, request, sealedWork.Value, sealedWork.Error, observation);
        }

        private void RecordBoundary(BoundaryResult result)
        {
            LastBoundary = result;
            if (result.Work != null)
            {
                Interlocked.Exchange(ref _boundaryWork, result.Work);
            }
        }
    }
}
