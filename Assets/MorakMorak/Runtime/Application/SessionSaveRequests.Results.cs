using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Application
{
    public sealed partial class SessionSaveRequests
    {
        private bool _delivering;
        public SaveIssue CurrentIssue { get; private set; }

        public sealed class CallerOutcome
        {
            internal CallerOutcome(ProgressSaveAdmission.Ticket ticket, ProgressSaveAdmission.Intent intent, SessionProgressSave.Outcome outcome,
                FeatureDiagnostic diagnostic, SaveFollowUp followUp)
            {
                Ticket = ticket;
                Intent = intent;
                Outcome = outcome;
                Diagnostic = diagnostic;
                FollowUp = followUp;
            }

            public ProgressSaveAdmission.Ticket Ticket { get; }
            public ProgressSaveAdmission.Intent Intent { get; }
            public SessionProgressSave.Outcome Outcome { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public SaveFollowUp FollowUp { get; }
        }

        public sealed class SaveIssue
        {
            internal SaveIssue(ProgressSaveAdmission.Ticket ticket, SaveFollowUp followUp, FeatureDiagnostic diagnostic)
            {
                Ticket = ticket;
                FollowUp = followUp;
                Diagnostic = diagnostic;
            }

            public ProgressSaveAdmission.Ticket Ticket { get; }
            public SaveFollowUp FollowUp { get; }
            public FeatureDiagnostic Diagnostic { get; }
        }

        public sealed class Delivery
        {
            internal Delivery(IReadOnlyList<CallerOutcome> callers, bool currentResult, IReadOnlyList<FeatureDiagnostic> notificationErrors)
            {
                Callers = callers;
                CurrentResult = currentResult;
                NotificationErrors = notificationErrors;
            }

            public IReadOnlyList<CallerOutcome> Callers { get; }
            public bool CurrentResult { get; }
            public IReadOnlyList<FeatureDiagnostic> NotificationErrors { get; }
        }

        // Report on the owner thread before taking pending work so the latest result can be adopted.
        // A retired binding can still return its original receipts, without sending notifications.
        public FeatureValidationResult<Delivery> ReportCompletion(SessionProgressSave.Outcome outcome,
            Action<CallerOutcome> onCaller = null, Action<SaveIssue, bool> onIssueChanged = null)
        {
            if (!_save.OwnsOutcome(outcome))
            {
                return FeatureValidationResult<Delivery>.Failure(new FeatureDiagnostic("StorageSaveOutcomeUnavailable", Field));
            }

            return Report(outcome.Work.Ticket, outcome, outcome.Diagnostic, outcome.FollowUp, onCaller, onIssueChanged);
        }

        public FeatureValidationResult<Delivery> ReportSealFailure(ProgressSaveAdmission.Ticket ticket,
            Action<CallerOutcome> onCaller = null, Action<SaveIssue, bool> onIssueChanged = null)
        {
            if (ticket == null || ticket.SealFailure == null)
            {
                return FeatureValidationResult<Delivery>.Failure(new FeatureDiagnostic("StorageSaveOutcomeUnavailable", Field));
            }

            return Report(ticket, null, ticket.SealFailure, SaveResultPolicy.ClassifyFailure(ticket.SealFailure), onCaller, onIssueChanged);
        }

        private FeatureValidationResult<Delivery> Report(ProgressSaveAdmission.Ticket ticket, SessionProgressSave.Outcome outcome,
            FeatureDiagnostic diagnostic, SaveFollowUp followUp, Action<CallerOutcome> onCaller, Action<SaveIssue, bool> onIssueChanged)
        {
            if (_delivering)
            {
                return FeatureValidationResult<Delivery>.Failure(DeliveryBusy());
            }

            if (!ReferenceEquals(ticket.Binding, _binding))
            {
                return FeatureValidationResult<Delivery>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
            }

            var context = _binding.Check();
            if (context != null && context.Code != "SessionClosed")
            {
                return FeatureValidationResult<Delivery>.Failure(context);
            }

            if (!ticket.TryDeliverResult())
            {
                return FeatureValidationResult<Delivery>.Failure(new FeatureDiagnostic("StorageSaveResultAlreadyDelivered", Field));
            }

            _delivering = true;
            try
            {
                var errors = new List<FeatureDiagnostic>();
                var callers = new List<CallerOutcome>();
                bool current = outcome == null ? _save.Admission.TryAdoptCompletion(ticket) : _save.TryAdopt(outcome);
                if (current)
                {
                    FeatureDiagnostic issue = diagnostic;
                    if (outcome != null && issue == null)
                    {
                        issue = outcome.ReleaseDiagnostic ?? (outcome.Finalization == null || outcome.Finalization.Cleanup == null
                            ? null : outcome.Finalization.Cleanup.Diagnostic);
                    }

                    UpdateIssue(ticket, outcome, followUp, issue, onIssueChanged, errors);
                }

                foreach (var intent in ticket.Intents)
                {
                    var caller = new CallerOutcome(ticket, intent, outcome, diagnostic, followUp);
                    callers.Add(caller);
                    if (onCaller != null && !intent.IsAutomatic && !intent.IsLifecycle && CanNotify())
                    {
                        Notify(() => onCaller(caller), errors, intent.Id.ToString("N"));
                    }
                }

                return FeatureValidationResult<Delivery>.Success(new Delivery(callers.AsReadOnly(), current, errors.AsReadOnly()));
            }
            finally
            {
                _delivering = false;
            }
        }

        private void UpdateIssue(ProgressSaveAdmission.Ticket ticket, SessionProgressSave.Outcome outcome, SaveFollowUp followUp,
            FeatureDiagnostic diagnostic, Action<SaveIssue, bool> notify, List<FeatureDiagnostic> errors)
        {
            var prior = CurrentIssue;
            if (diagnostic != null && followUp != SaveFollowUp.None)
            {
                var issue = new SaveIssue(ticket, followUp, diagnostic);
                CurrentIssue = issue;
                bool changed = prior == null || prior.FollowUp != followUp || prior.Diagnostic.Code != diagnostic.Code
                    || prior.Diagnostic.Field != diagnostic.Field;
                if (changed && notify != null && CanNotify())
                {
                    Notify(() => notify(issue, false), errors, ticket.Operation.OperationId.ToString("N"));
                }
            }
            else if (prior != null && outcome != null && outcome.Status == PublicationStatus.WriteConfirmed && followUp == SaveFollowUp.None)
            {
                CurrentIssue = null;
                if (notify != null && CanNotify())
                {
                    Notify(() => notify(prior, true), errors, ticket.Operation.OperationId.ToString("N"));
                }
            }
        }

        private bool CanNotify() => _binding.Check() == null && _save.Admission.IsCurrentBinding(_binding);

        private static void Notify(Action callback, List<FeatureDiagnostic> errors, string id)
        {
            try { callback(); }
            catch (Exception error)
            {
                errors.Add(new FeatureDiagnostic("StorageSaveNotificationFailed", Field, id, details: error.GetType().Name));
            }
        }

        private static FeatureDiagnostic DeliveryBusy() => new FeatureDiagnostic("StorageSaveReportingInProgress", Field);

        private static ProgressSaveAdmission.Result DeliveryBusyAdmission() =>
            new ProgressSaveAdmission.Result(ProgressSaveAdmission.AdmissionStatus.Deferred, diagnostic: DeliveryBusy());
    }
}
