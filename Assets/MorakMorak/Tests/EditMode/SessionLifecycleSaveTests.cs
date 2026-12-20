using System;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using AdmissionStatus = MorakMorak.Application.ProgressSaveAdmission.AdmissionStatus;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionLifecycleSaveTests
    {
        [Test]
        public void SuspendAndResumeRequestOnceWithoutRepeatingTheirObservation()
        {
            var test = new Fixture();
            Success(test.Host.ApplicationPause(false));
            Assert.That(test.Requests.LastBoundary, Is.Null);
            test.Clock.Counter = 20;
            Success(test.Host.ApplicationPause(true));
            var suspend = test.Requests.LastBoundary;
            var suspended = test.Requests.TakeBoundaryWork();
            Assert.That(suspend.Reason, Is.EqualTo("Suspend"));
            Assert.That(suspended.Capture.Lifecycle.Suspended, Is.True);
            Assert.That(suspended.Capture.Lifecycle.WallStartUtcTicks, Is.EqualTo(test.Clock.UtcTicks));
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(1));
            Success(test.Host.ApplicationPause(true));
            Assert.That(test.Requests.LastBoundary, Is.SameAs(suspend));
            Assert.That(test.Requests.TakeBoundaryWork(), Is.Null);

            test.Clock.Counter = 40;
            test.Clock.UtcTicks++;
            Success(test.Host.ApplicationPause(false));
            var resume = test.Requests.LastBoundary;
            Assert.That(resume.Reason, Is.EqualTo("Resume"));
            Assert.That(resume.Request.Status, Is.EqualTo(AdmissionStatus.Pending));
            Success(test.Host.ApplicationPause(false));
            Assert.That(test.Requests.LastBoundary, Is.SameAs(resume));

            var first = test.Execute(suspended);
            Assert.That(first.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(test.Save.TryAdopt(first), Is.True);
            var next = test.Requests.TakePending().Ticket;
            var basis = test.Observe(next.Operation, first.Finalization.Verification.VerifiedCurrent);
            var resumed = Valid(test.Requests.Seal(next, StoragePublishMode.Rotate, basis));
            Assert.That(resumed.Capture.Lifecycle.Suspended, Is.False);
            Assert.That(resumed.Capture.Capture.ObservationRevision, Is.EqualTo(suspended.Capture.Capture.ObservationRevision + 1));
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(2));
            Assert.That(test.Execute(resumed).Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
        }

        [Test]
        public void GameplayPauseRequestsOnceAndFocusDoesNotRequest()
        {
            var test = new Fixture();
            Success(test.Host.ApplicationFocus(false));
            Assert.That(test.Requests.LastBoundary, Is.Null);
            Success(test.Host.GameplayPause(true));
            var boundary = test.Requests.LastBoundary;
            var work = test.Requests.TakeBoundaryWork();
            Assert.That(boundary.Reason, Is.EqualTo("GameplayPause"));
            Assert.That(work.Capture.Lifecycle.Paused, Is.True);
            Success(test.Host.GameplayPause(true));
            Success(test.Host.ApplicationFocus(true));
            Assert.That(test.Requests.LastBoundary, Is.SameAs(boundary));
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(1));
        }

        [Test]
        public void ActualSuspendWithUtcFailureStillOffersKnownProgress()
        {
            var test = new Fixture();
            test.Clock.UtcFailure = true;
            var result = test.Host.ApplicationPause(true);

            Assert.That(result.Error.Code, Is.EqualTo("InjectedUtcFailure"));
            var work = test.Requests.TakeBoundaryWork();
            Assert.That(work.Capture.Lifecycle.Suspended, Is.True);
            Assert.That(work.Capture.Lifecycle.TimeFaulted, Is.True);
            Assert.That(work.Capture.Lifecycle.WallStartUtcTicks, Is.Null);
            Assert.That(work.Capture.Observation.UtcTicks, Is.Null);
            var suspended = test.Requests.LastBoundary;
            Assert.That(test.Host.ApplicationPause(false).Error.Code, Is.EqualTo("TimeSourceFaulted"));
            Assert.That(test.Requests.LastBoundary, Is.SameAs(suspended));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CloseSealsKnownProgressBeforeReleaseAndPreservesOriginalTicket(bool lastObservationFails)
        {
            var test = new Fixture();
            test.Clock.MonotonicFailure = lastObservationFails;
            Success(test.Host.Close());
            var final = test.Requests.TakeBoundaryWork();
            var boundary = test.Requests.LastBoundary;
            Assert.That(boundary.Reason, Is.EqualTo("Close"));
            Assert.That(test.Session.Lifecycle.State, Is.EqualTo("Closed"));
            Assert.That(final.Capture.Lifecycle.Closed, Is.False);
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(1));
            Assert.That(boundary.ObservationDiagnostic == null, Is.EqualTo(!lastObservationFails));
            Success(test.Host.Close());
            Assert.That(test.Requests.TakeBoundaryWork(), Is.Null);

            var result = test.Execute(final);

            Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(result.Work.Ticket, Is.SameAs(final.Ticket));
            Assert.That(test.Save.TryAdopt(result), Is.False);
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(1));
        }

        [Test]
        public void CloseFromSuspendedPreservesWallStartWithoutNewObservation()
        {
            var test = new Fixture();
            Success(test.Session.Suspend());
            int reads = test.Clock.MonotonicReads;

            Success(test.Host.Close());

            var capture = test.Requests.TakeBoundaryWork().Capture;
            Assert.That(capture.Lifecycle.Suspended, Is.True);
            Assert.That(capture.Lifecycle.WallStartUtcTicks, Is.EqualTo(test.Clock.UtcTicks));
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(reads));
        }

        [Test]
        public void BusyCloseKeepsSealedIoAndRetiresUnadmittedIntents()
        {
            var test = new Fixture();
            Success(test.Host.ApplicationPause(true));
            var active = test.Requests.TakeBoundaryWork();
            var pending = test.Requests.RequestManual("pending").Intent;
            int reads = test.Clock.MonotonicReads;

            Success(test.Host.Close());

            Assert.That(test.Requests.LastBoundary.Diagnostic.Code, Is.EqualTo("StorageAdmissionBusy"));
            Assert.That(test.Requests.TakeBoundaryWork(), Is.Null);
            CollectionAssert.AreEqual(new[] { pending }, test.Requests.RetiredIntents);
            Assert.That(test.Clock.MonotonicReads, Is.EqualTo(reads));
            var result = test.Execute(active);
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(test.Save.TryAdopt(result), Is.False);
        }

        [Test]
        public void NewSameSlotBindingRevokesFinalWorkButWaitsForOriginalAcknowledgment()
        {
            var test = new Fixture();
            Success(test.Host.Close());
            var final = test.Requests.TakeBoundaryWork();
            var next = Valid(test.Admission.BindExclusive(test.Owner, test.NewSession(), test.Source));
            Assert.That(test.Admission.ConfirmExclusive(next), Is.True);
            var early = test.Admission.Request(next, ProgressSaveAdmission.OperationKind.Save, "replacement");
            Assert.That(early.Diagnostic.Code, Is.EqualTo("StorageAdmissionBusy"));

            var result = test.Execute(final);

            Assert.That(result.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageWriteTicketInactive"));
            Assert.That(test.Save.TryAdopt(result), Is.False);
            Assert.That(test.Admission.Request(next, ProgressSaveAdmission.OperationKind.Save, "replacement").Status, Is.EqualTo(AdmissionStatus.Started));
        }

        [Test]
        public void FailedExclusiveReplacementLeavesTheOriginalClosingWorkEligible()
        {
            var test = new Fixture();
            Success(test.Host.Close());
            var final = test.Requests.TakeBoundaryWork();
            using (var candidate = test.NewSession())
            {
                var replacement = Valid(test.Admission.BindExclusive(test.Owner, candidate, test.Source));
                test.Admission.Detach(replacement);
            }

            var result = test.Execute(final);
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            int notifications = 0;
            var delivered = Valid(test.Requests.ReportCompletion(result, _ => notifications++));
            Assert.That(delivered.CurrentResult, Is.False);
            Assert.That(delivered.Callers[0].Ticket, Is.SameAs(final.Ticket));
            Assert.That(notifications, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CloseReleasesAnUnusedSaveOrIdleRestoreBeforeReopeningTheSlot(bool restore)
        {
            var test = new Fixture(supplyBasis: false);
            var pendingSave = restore ? null : test.Requests.RequestManual("unused save").Ticket;
            var idleRestore = restore ? Valid(test.Restore.Begin(test.Binding, test.Owner, "idle restore")) : null;
            Success(test.Host.Close());

            using (var replacement = test.NewSession())
            {
                var next = Valid(test.Admission.BindExclusive(test.Owner, replacement, test.Source));
                Assert.That(test.Admission.ConfirmExclusive(next), Is.True);
                var fresh = Valid(test.Restore.Begin(next, test.Owner, "fresh restore"));
                if (restore)
                {
                    ConfigurationTestData.Error(test.Restore.Read(idleRestore), "SessionClosed");
                }
                else
                {
                    var delivered = Valid(test.Requests.ReportSealFailure(pendingSave));
                    Assert.That(delivered.CurrentResult, Is.False);
                    Assert.That(delivered.Callers[0].Ticket, Is.SameAs(pendingSave));
                }
                Assert.That(test.Admission.IsActiveTicket(fresh.Operation), Is.True);
                Assert.That(test.Restore.Cancel(fresh), Is.Null);
                test.Admission.Detach(next);
            }
        }

        [Test]
        public void CloseWithoutBasisAndNonOwnerDetachDoNotOfferAClosingSave()
        {
            var test = new Fixture(supplyBasis: false);
            var view = new SessionLifecycleBinding(test.Session, ownsSession: false, saveRequests: test.Requests);
            Success(view.Close());
            Assert.That(test.Session.Lifecycle.State, Is.EqualTo("Running"));
            Assert.That(test.Requests.LastBoundary, Is.Null);

            Success(test.Host.Close());

            Assert.That(test.Requests.LastBoundary.Diagnostic.Code, Is.EqualTo("StorageSaveBasisUnavailable"));
            Assert.That(test.Requests.TakeBoundaryWork(), Is.Null);
            Assert.That(test.Session.Lifecycle.State, Is.EqualTo("Closed"));
        }

        private sealed class Fixture
        {
            private readonly PrototypeSupplyTestData _supply = new PrototypeSupplyTestData();
            private readonly IProgressSaveDocumentCodec _codec = new ProgressSaveDocumentWriter();
            private readonly PortDouble _port;
            internal readonly ProgressSaveSource Source = ProgressSaveGameplayValidationTests.Source();
            internal readonly ProgressSaveKey Owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly ClockSource Clock = new ClockSource();
            internal readonly SessionProgressSave Save;
            internal readonly SessionProgressRestore Restore;
            internal readonly ProgressSaveAdmission.Binding Binding;
            internal readonly SessionSaveRequests Requests;
            internal readonly GameSession Session;
            internal readonly SessionLifecycleBinding Host;

            internal Fixture(bool supplyBasis = true)
            {
                Session = NewSession();
                Binding = Valid(Admission.Bind(Owner, Session, Source, true, out _));
                var operation = new StorageOperation(Owner, Guid.NewGuid());
                _port = new PortDouble(operation);
                _port.Capabilities |= StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
                _port.StageTemporary = (lease, bytes) =>
                {
                    _port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                _port.PublishOverride = (lease, request) =>
                {
                    if (request.Mode == StoragePublishMode.Rotate)
                    {
                        _port.Put(StorageFileId.PreviousNormal, _port.Stored(StorageFileId.Current).CopyBytes());
                    }

                    var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                    _port.Put(StorageFileId.Current, _port.Stored(temporary).CopyBytes());
                    _port.Remove(temporary);
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
                Save = new SessionProgressSave(Admission, _port, _codec);
                Restore = new SessionProgressRestore(Admission, _port, _codec);
                var policy = Valid(new SavePolicyJsonReader().Parse(File.ReadAllText(
                    Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "SAVE_POLICY.json"))));
                Requests = new SessionSaveRequests(Binding, Save, Clock, policy);
                Host = new SessionLifecycleBinding(Session, saveRequests: Requests);
                if (supplyBasis)
                {
                    var basis = SessionProgressRestoreTests.ApproveForSaveTests(Admission, Binding, _port, _codec);
                    Clock.MonotonicReads = 0;
                    Assert.That(Requests.SetLifecycleBasis(StoragePublishMode.Create, basis), Is.Null);
                }
            }

            internal GameSession NewSession() => Valid(GameSession.Create(Source.Definition, _supply.Configuration.Catalog,
                _supply.Configuration.Graph, new ConfigurationJsonCodec(), Clock));

            internal ProgressSaveRecovery.Result Observe(StorageOperation operation, ProgressSaveEnvelope history = null)
            {
                _port.UseOperation(operation);
                var observer = new ProgressSaveStorageObserver(_port, _codec);
                var observation = observer.Observe(operation, Source, true, (_, _, _) =>
                    FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(new ProgressSaveStorageObserver.Evidence(Source, history)));
                return new ProgressSaveRecovery().Decide(observation, Source, true, EvidenceState.Clear);
            }

            internal SessionProgressSave.Outcome Execute(SessionProgressSave.Work work)
            {
                _port.UseOperation(work.Ticket.Operation);
                return Save.Execute(work);
            }
        }

        private sealed class ClockSource : IClockSource
        {
            internal long Counter;
            internal long UtcTicks = 100;
            internal int MonotonicReads;
            internal bool UtcFailure;
            internal bool MonotonicFailure;

            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                MonotonicReads++;
                return MonotonicFailure ? FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic("InjectedClockFailure", "clock"))
                    : FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("lifecycle-save", Counter, 1000));
            }

            public FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary() =>
                UtcFailure ? FeatureValidationResult<UtcBoundarySample>.Failure(new FeatureDiagnostic("InjectedUtcFailure", "clock"))
                    : FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(UtcTicks));
        }
    }
}
