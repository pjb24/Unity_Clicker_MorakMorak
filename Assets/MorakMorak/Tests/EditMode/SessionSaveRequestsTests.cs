using System.IO;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using AdmissionStatus = MorakMorak.Application.ProgressSaveAdmission.AdmissionStatus;
using EvaluationStatus = MorakMorak.Application.SessionSaveRequests.EvaluationStatus;
using PublicationStatus = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionSaveRequestsTests
    {
        [Test]
        public void ExactThirtySecondBoundaryIsIndependentOfManualSave()
        {
            var test = new Fixture();
            Assert.That(test.Evaluate(0).Status, Is.EqualTo(EvaluationStatus.Waiting));
            var manual = test.Requests.RequestManual("manual");
            Assert.That(manual.Status, Is.EqualTo(AdmissionStatus.Started));
            Assert.That(manual.Intent.IsAutomatic, Is.False);
            Assert.That(test.Evaluate(89).Status, Is.EqualTo(EvaluationStatus.Waiting));
            var due = test.Evaluate(90);
            Assert.That(due.Status, Is.EqualTo(EvaluationStatus.Requested));
            Assert.That(due.Request.Status, Is.EqualTo(AdmissionStatus.Pending));
            Assert.That(due.Request.Intent.IsAutomatic, Is.True);
        }

        [Test]
        public void LongGapProducesOneOpportunityAndPendingAutomaticIntentIsReused()
        {
            var test = new Fixture();
            test.Evaluate(0);
            var active = test.Evaluate(450).Request.Ticket;
            Assert.That(active.Intents.Count, Is.EqualTo(1));
            Assert.That(test.Evaluate(450).Status, Is.EqualTo(EvaluationStatus.Waiting));
            var first = test.Evaluate(540).Request.Intent;
            var second = test.Evaluate(630).Request.Intent;
            var manual = test.Requests.RequestManual("save button").Intent;

            Assert.That(second, Is.SameAs(first));
            Assert.That(test.Admission.Complete(active), Is.True);
            CollectionAssert.AreEqual(new[] { first, manual }, test.Requests.TakePending().Ticket.Intents);
        }

        [Test]
        public void SkipsConfirmedUnchangedStateButObservationsAtSameGameplayRevisionCanMakeItDirty()
        {
            var test = new Fixture();
            test.Evaluate(0);
            test.ConfirmManualSave();
            Assert.That(test.Evaluate(90).Status, Is.EqualTo(EvaluationStatus.Unchanged));
            var revision = test.Session.Current.Gameplay.State.Stamp.Revision;
            test.Clock.Counter = 150;
            Success(test.Session.Observe());

            Assert.That(test.Session.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(revision));
            Assert.That(test.Evaluate(180).Status, Is.EqualTo(EvaluationStatus.Requested));
            Assert.That(test.PublishCalls, Is.EqualTo(1));
        }

        [Test]
        public void CompletedSaveDropsUnchangedAutomaticPendingButPreservesManualCaller()
        {
            var test = new Fixture();
            test.Evaluate(0);
            var first = test.Requests.RequestManual("first").Ticket;
            var work = Valid(test.Seal(first));
            Assert.That(test.Evaluate(90).Request.Status, Is.EqualTo(AdmissionStatus.Pending));
            var manual = test.Requests.RequestManual("other caller").Intent;
            Assert.That(test.Save.TryAdopt(test.Save.Execute(work)), Is.True);

            var next = test.Requests.TakePending();

            Assert.That(next.Status, Is.EqualTo(AdmissionStatus.Started));
            Assert.That(next.Ticket.Intents.Single(), Is.SameAs(manual));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SuspendGapIsExcludedEvenWithoutAnEvaluationWhileSuspended(bool pollSuspended)
        {
            var test = new Fixture();
            test.Evaluate(0);
            Assert.That(test.Evaluate(60).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Success(test.Session.SetGameplayPaused(true));
            Success(test.Session.Suspend());
            if (pollSuspended)
            {
                int reads = test.Clock.Reads;
                Assert.That(test.Evaluate(150).Status, Is.EqualTo(EvaluationStatus.Inactive));
                Assert.That(test.Clock.Reads, Is.EqualTo(reads));
            }

            test.Clock.Counter = 300;
            Success(test.Session.Resume());
            Assert.That(test.Evaluate(300).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Evaluate(329).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Evaluate(330).Status, Is.EqualTo(EvaluationStatus.Requested));
            Assert.That(test.Session.Lifecycle.State, Is.EqualTo("Paused"));
        }

        [TestCase("frequency", "FrequencyChanged")]
        [TestCase("counter", "CounterRegression")]
        [TestCase("budget", "OperationBudgetExceeded")]
        public void InvalidClockOrBudgetDoesNotAdvanceAnchorOrConsumeOpportunity(string fault, string code)
        {
            var test = new Fixture();
            test.Evaluate(0);
            test.Evaluate(60);
            var budget = new NumericBudget();
            if (fault == "budget")
            {
                Exhaust(budget);
            }
            else if (fault == "frequency")
            {
                test.Clock.Frequency = 100;
            }

            var invalid = test.Evaluate(fault == "counter" ? 59 : 90, budget);

            Assert.That(invalid.Status, Is.EqualTo(EvaluationStatus.Deferred));
            Assert.That(invalid.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(invalid.Request, Is.Null);
            test.Clock.Frequency = 3;
            Assert.That(test.Evaluate(89).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Evaluate(90).Status, Is.EqualTo(EvaluationStatus.Requested));
        }

        [Test]
        public void ServiceRejectionIsReportedOncePerOpportunityAndManualCanRequestAfterReenable()
        {
            var test = new Fixture();
            int acquisitions = test.Port.Acquisitions;
            Assert.That(test.Admission.UpdateConditions(test.Binding, false, EvidenceState.Clear), Is.Null);
            test.Evaluate(0);
            var blocked = test.Evaluate(90);
            Assert.That(blocked.Status, Is.EqualTo(EvaluationStatus.Deferred));
            Assert.That(blocked.Diagnostic.Code, Is.EqualTo("MissingFeatureHandler"));
            Assert.That(test.Evaluate(90).Status, Is.EqualTo(EvaluationStatus.Waiting));
            Assert.That(test.Port.Acquisitions, Is.EqualTo(acquisitions));
            Assert.That(test.Admission.UpdateConditions(test.Binding, true, EvidenceState.Clear), Is.Null);
            Assert.That(test.Requests.RequestManual("manual").Status, Is.EqualTo(AdmissionStatus.Started));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScheduledWorkUsesCaptureAndIoBudgets(bool exhaustCapture)
        {
            var test = new Fixture();
            Success(test.Session.Observe());
            test.Evaluate(0);
            var ticket = test.Evaluate(90).Request.Ticket;
            var budget = new NumericBudget();
            if (exhaustCapture)
            {
                Exhaust(budget);
                var rejected = test.Seal(ticket, budget);
                Assert.That(rejected.Error.Code, Is.EqualTo("OperationBudgetExceeded"));
                Assert.That(test.Admission.IsActiveTicket(ticket.Operation), Is.False);
            }
            else
            {
                var work = Valid(test.Seal(ticket, budget));
                Assert.That(ticket.Operation.Budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes), Is.Null);
                var outcome = test.Save.Execute(work);
                Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.NotApplied));
                Assert.That(outcome.Diagnostic.Code, Is.EqualTo("SaveIoBudgetExceeded"));
            }

            Assert.That(test.PublishCalls, Is.Zero);
            Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
        }

        private static void Exhaust(NumericBudget budget)
        {
            while (budget.Operations < NumericBudget.MaximumOperations) { budget.Consume(); }
        }

        internal sealed class Fixture
        {
            private readonly ProgressSaveSource _source = ProgressSaveGameplayValidationTests.Source();
            private readonly IProgressSaveDocumentCodec _codec = new ProgressSaveDocumentWriter();
            internal readonly FixedClock Clock = new FixedClock();
            internal readonly ProgressSaveAdmission Admission = new ProgressSaveAdmission();
            internal readonly ProgressSaveAdmission.Binding Binding;
            internal readonly SessionProgressSave Save;
            internal readonly SessionSaveRequests Requests;
            internal readonly PortDouble Port;
            internal int PublishCalls;
            internal GameSession Session => Binding.Session;

            internal Fixture(bool approveNewGame = true)
            {
                var owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
                var supply = new PrototypeSupplyTestData();
                var session = Valid(GameSession.Create(_source.Definition, supply.Configuration.Catalog, supply.Configuration.Graph,
                    new ConfigurationJsonCodec(), Clock));
                Binding = Valid(Admission.Bind(owner, session, _source, true, out _));
                Port = new PortDouble(new StorageOperation(owner, System.Guid.NewGuid()));
                Port.Capabilities |= StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
                Port.StageTemporary = (lease, bytes) =>
                {
                    Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Port.PublishOverride = (lease, request) =>
                {
                    PublishCalls++;
                    if (request.Mode == StoragePublishMode.Rotate)
                    {
                        Port.Put(StorageFileId.PreviousNormal, Port.Stored(StorageFileId.Current).CopyBytes());
                    }

                    var file = StorageFileId.Temporary(lease.Operation.OperationId);
                    Port.Put(StorageFileId.Current, Port.Stored(file).CopyBytes());
                    Port.Remove(file);
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
                Save = new SessionProgressSave(Admission, Port, _codec);
                if (approveNewGame)
                {
                    SessionProgressRestoreTests.ApproveForSaveTests(Admission, Binding, Port, _codec);
                }

                var path = Path.Combine(PrototypeSupplyTestData.Project, "AI", "00_Project", "SAVE_POLICY.json");
                var policy = Valid(new SavePolicyJsonReader().Parse(File.ReadAllText(path)));
                Requests = new SessionSaveRequests(Binding, Save, Clock, policy);
            }

            internal SessionSaveRequests.Evaluation Evaluate(long counter, NumericBudget budget = null)
            {
                Clock.Counter = counter;
                return Requests.EvaluateForeground(budget);
            }

            internal FeatureValidationResult<SessionProgressSave.Work> Seal(ProgressSaveAdmission.Ticket ticket, NumericBudget budget = null)
            {
                return Requests.Seal(ticket, StoragePublishMode.Create, Observe(ticket.Operation), budget);
            }

            internal ProgressSaveRecovery.Result Observe(StorageOperation operation)
            {
                Port.UseOperation(operation);
                var observed = new ProgressSaveStorageObserver(Port, _codec).Observe(operation, _source, true, null);
                return new ProgressSaveRecovery().Decide(observed, _source, true, EvidenceState.Clear);
            }

            internal void ConfirmManualSave()
            {
                var request = Requests.RequestManual("manual");
                var result = Save.Execute(Valid(Seal(request.Ticket)));
                Assert.That(result.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(Save.TryAdopt(result), Is.True);
            }
        }

        internal sealed class FixedClock : IClockSource
        {
            internal long Counter;
            internal long Frequency = 3;
            internal int Reads;
            internal long UtcTicks;
            internal FeatureDiagnostic UtcFailure;

            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                Reads++;
                return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("save-schedule", Counter, Frequency));
            }

            public FeatureValidationResult<UtcBoundarySample> ReadUtcBoundary() =>
                UtcFailure == null ? FeatureValidationResult<UtcBoundarySample>.Success(new UtcBoundarySample(UtcTicks))
                    : FeatureValidationResult<UtcBoundarySample>.Failure(UtcFailure);
        }
    }
}
