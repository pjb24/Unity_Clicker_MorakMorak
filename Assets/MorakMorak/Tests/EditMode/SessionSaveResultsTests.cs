using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.SessionSaveRequestsTests;
using AdmissionStatus = MorakMorak.Application.ProgressSaveAdmission.AdmissionStatus;
using EvaluationStatus = MorakMorak.Application.SessionSaveRequests.EvaluationStatus;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionSaveResultsTests
    {
        [Test]
        public void TransientFailureUsesNormalCadenceAndUpdatesIssueWithoutRepeatedNotification()
        {
            var test = new Fixture();
            var notices = new List<bool>();
            test.Evaluate(0);
            var first = test.Evaluate(90).Request.Ticket;
            var failed = FailLease(test, first, "ActiveLease");
            Valid(test.Requests.ReportCompletion(failed, onIssueChanged: (_, resolved) => notices.Add(resolved)));
            Assert.That(failed.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(failed.FollowUp, Is.EqualTo(SaveFollowUp.NextForegroundOpportunity));
            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(test.Evaluate(90).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Evaluate(179).Status, Is.EqualTo(EvaluationStatus.Waiting));

            var next = test.Evaluate(180).Request.Ticket;
            var again = FailLease(test, next, "ActiveLease");
            Valid(test.Requests.ReportCompletion(again, onIssueChanged: (_, resolved) => notices.Add(resolved)));
            Assert.That(next, Is.Not.SameAs(first));
            Assert.That(test.Requests.CurrentIssue.Ticket, Is.SameAs(next));
            Assert.That(notices, Is.EqualTo(new[] { false }));
            Assert.That(test.Evaluate(269).Status, Is.EqualTo(EvaluationStatus.Waiting));

            var retry = test.Evaluate(270).Request.Ticket;
            var confirmed = test.Save.Execute(Valid(test.Seal(retry)));
            Valid(test.Requests.ReportCompletion(confirmed, onIssueChanged: (_, resolved) => notices.Add(resolved)));
            Assert.That(confirmed.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(test.Requests.CurrentIssue, Is.Null);
            Assert.That(notices, Is.EqualTo(new[] { false, true }));
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void MergedCallersReceiveOnlyTheirTicketAndCallbackFailureLeavesConfirmationIntact()
        {
            var test = new Fixture();
            var first = test.Requests.RequestManual("first");
            var second = test.Requests.RequestManual("second");
            var third = test.Requests.RequestManual("third");
            var seen = new List<ProgressSaveAdmission.Intent>();
            var failed = FailLease(test, first.Ticket, "ActiveLease");
            Valid(test.Requests.ReportCompletion(failed, caller => seen.Add(caller.Intent)));
            Assert.That(seen, Is.EqualTo(new[] { first.Intent }));

            var pending = test.Requests.TakePending();
            var confirmed = test.Save.Execute(Valid(test.Seal(pending.Ticket)));
            var delivered = Valid(test.Requests.ReportCompletion(confirmed, caller =>
            {
                seen.Add(caller.Intent);
                if (ReferenceEquals(caller.Intent, second.Intent))
                {
                    Assert.That(test.Requests.RequestManual("reentrant").Diagnostic.Code, Is.EqualTo("StorageSaveReportingInProgress"));
                    throw new InvalidOperationException("notification");
                }
            }));
            Assert.That(seen, Is.EqualTo(new[] { first.Intent, second.Intent, third.Intent }));
            Assert.That(delivered.Callers.Select(caller => caller.Ticket), Is.All.SameAs(pending.Ticket));
            var error = delivered.NotificationErrors.Single();
            Assert.That(error.Code, Is.EqualTo("StorageSaveNotificationFailed"));
            Assert.That(error.Details, Is.EqualTo(nameof(InvalidOperationException)));
            Assert.That(confirmed.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(test.Save.HasUnsavedProgress(test.Binding), Is.False);
            Assert.That(test.Requests.ReportCompletion(confirmed).Error.Code, Is.EqualTo("StorageSaveResultAlreadyDelivered"));
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void PersistentFailureWaitsForIndependentVerifiedReassessment()
        {
            var test = new Fixture();
            test.Evaluate(0);
            var ticket = test.Requests.RequestManual("save").Ticket;
            var failed = FailLease(test, ticket, "UnauthorizedAccessException");
            Valid(test.Requests.ReportCompletion(failed));
            Assert.That(failed.FollowUp, Is.EqualTo(SaveFollowUp.ActionRequired));
            Assert.That(test.Evaluate(90).Status, Is.EqualTo(EvaluationStatus.Deferred));
            Assert.That(test.Requests.RequestManual("again").Status, Is.EqualTo(AdmissionStatus.Deferred));
            Assert.That(test.Save.ReassessAction(test.Binding, ticket, test.Observe(ticket.Operation)).Code,
                Is.EqualTo("StorageActionEvidenceMismatch"));

            var fresh = new StorageOperation(test.Binding.Owner, Guid.NewGuid());
            Assert.That(test.Save.ReassessAction(test.Binding, ticket, test.Observe(fresh)), Is.Null);
            Assert.That(test.Requests.RequestManual("after resolution").Status, Is.EqualTo(AdmissionStatus.Started));
            Assert.That(test.PublishCalls, Is.Zero);
        }

        [Test]
        public void UnknownPublicationBlocksFutureWritesAndAllowsReadAdmission()
        {
            var test = new Fixture();
            test.Evaluate(0);
            var ticket = test.Requests.RequestManual("save").Ticket;
            var work = Valid(test.Seal(ticket));
            test.Port.PublishOverride = (_, _) => StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("OutcomeUnknown", "storage.publish"));
            var result = test.Save.Execute(work);
            Valid(test.Requests.ReportCompletion(result));
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(result.FollowUp, Is.EqualTo(SaveFollowUp.RecoveryRequired));
            Assert.That(test.Evaluate(90).Request.Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Requests.RequestManual("again").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Admission.Request(test.Binding, ProgressSaveAdmission.OperationKind.Read, "reconcile").Status,
                Is.EqualTo(AdmissionStatus.Started));
        }

        [Test]
        public void ReleaseFailureReportsAnIssueAndPreservesConfirmedWrite()
        {
            var test = new Fixture();
            var work = Valid(test.Seal(test.Requests.RequestManual("save").Ticket));
            test.Port.Fault = "release";
            var result = test.Save.Execute(work);
            var delivered = Valid(test.Requests.ReportCompletion(result));
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(result.FollowUp, Is.EqualTo(SaveFollowUp.RecoveryRequired));
            Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            Assert.That(test.Requests.CurrentIssue.Diagnostic, Is.SameAs(result.ReleaseDiagnostic));
            Assert.That(delivered.Callers.Single().Outcome, Is.SameAs(result));
            Assert.That(test.Save.HasUnsavedProgress(test.Binding), Is.False);
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void LateCompletionOnlyReturnsOriginalReceiptAndCannotClearNewerIssue()
        {
            var test = new Fixture();
            var first = test.Requests.RequestManual("first");
            var older = test.Save.Execute(Valid(test.Seal(first.Ticket)));
            Assert.That(older.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            var next = test.Requests.RequestManual("next");
            Assert.That(test.Seal(next.Ticket).IsValid, Is.False);
            Valid(test.Requests.ReportSealFailure(next.Ticket));

            var delivered = Valid(test.Requests.ReportCompletion(older, onIssueChanged: (_, _) => Assert.Fail("stale issue")));
            Assert.That(delivered.CurrentResult, Is.False);
            Assert.That(delivered.Callers.Single().Intent, Is.SameAs(first.Intent));
            Assert.That(delivered.Callers.Single().Outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(delivered.NotificationErrors, Is.Empty);
            Assert.That(test.Requests.CurrentIssue.Ticket, Is.SameAs(next.Ticket));
        }

        [Test]
        public void SealFailureAndCanceledPendingHaveDistinctOriginalResults()
        {
            var test = new Fixture();
            var first = test.Requests.RequestManual("first");
            var pending = test.Requests.RequestManual("pending");
            Assert.That(test.Admission.CancelPending(test.Binding, pending.Intent), Is.True);
            var seal = test.Requests.Seal(first.Ticket, StoragePublishMode.Rotate, test.Observe(first.Ticket.Operation));
            Assert.That(seal.IsValid, Is.False);
            var delivered = Valid(test.Requests.ReportSealFailure(first.Ticket));
            var caller = delivered.Callers.Single();
            Assert.That(caller.Intent, Is.SameAs(first.Intent));
            Assert.That(caller.Diagnostic, Is.SameAs(seal.Error));
            Assert.That(caller.Outcome, Is.Null);
            Assert.That(pending.Intent.Resolution, Is.EqualTo(ProgressSaveAdmission.PendingResolution.Canceled));
            Assert.That(test.Requests.ReportSealFailure(first.Ticket).Error.Code, Is.EqualTo("StorageSaveResultAlreadyDelivered"));
            Assert.That(test.PublishCalls, Is.Zero);
        }

        private static SessionProgressSave.Outcome FailLease(Fixture test, ProgressSaveAdmission.Ticket ticket, string reason)
        {
            var work = Valid(test.Seal(ticket));
            test.Port.LeaseFailure = new FeatureDiagnostic("StorageLeaseUnavailable", "storage.lease", details: reason);
            try { return test.Save.Execute(work); }
            finally { test.Port.LeaseFailure = null; }
        }
    }
}
