using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductLifecycleSaveTests
    {
        [Test]
        public void FirstSaveAndConsecutiveForegroundRotationsUseConfirmedReadback()
        {
            using (var test = new Fixture())
            {
                var binding = test.Start();
                Success(binding.Tick());
                Assert.That(test.Workers.Count, Is.EqualTo(1));
                test.CompleteOne();
                var first = binding.LastSaveOutcome;
                Assert.That(first.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(first.Finalization.Verification.VerifiedCurrent.Payload.Ledger.GenerationSequence, Is.EqualTo(1));
                var firstBytes = test.Port.Stored(StorageFileId.Current).CopyBytes();

                Success(ProductCompositionTestData.Tap(test.Data.Controller.Current, 0));
                test.Data.Clock.Counter = 29999;
                Success(binding.Tick());
                Assert.That(test.Workers.Count, Is.Zero);
                test.Data.Clock.Counter = 30000;
                Success(binding.Tick());
                Success(binding.Tick());
                Assert.That(test.Workers.Count, Is.EqualTo(1));
                test.CompleteOne();
                Assert.That(binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload.Ledger.GenerationSequence, Is.EqualTo(2));
                CollectionAssert.AreEqual(firstBytes, test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
                var second = test.Port.Stored(StorageFileId.Current);

                test.Data.Clock.Counter = 60000;
                Success(binding.Tick());
                test.CompleteOne();
                Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload.Ledger.GenerationSequence, Is.EqualTo(3));
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal).State.Version, Is.EqualTo(second.State.Version));
            }
        }

        [Test]
        public void SuspendMergesTheInitialIntentAndDuplicatePauseOrCloseDoesNotWriteAgain()
        {
            using (var test = new Fixture())
            {
                var binding = test.Start();
                Success(binding.ApplicationPause(true));
                Assert.That(test.Publishes, Is.EqualTo(1));
                Assert.That(binding.LastSaveOutcome.Work.Capture.Lifecycle.Suspended, Is.True);
                Assert.That(binding.LastSaveOutcome.Work.Ticket.Intents.Count, Is.EqualTo(2));
                Success(binding.ApplicationPause(true));
                test.Data.Clock.Counter = 90000;
                Success(binding.Tick());
                Assert.That(test.Workers.Count, Is.Zero);
                Assert.That(test.Publishes, Is.EqualTo(1));

                Success(binding.Close());
                Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(binding.LastSaveOutcome.Work.Capture.Lifecycle.Suspended, Is.True);
                Success(binding.Close());
                Assert.That(test.Publishes, Is.EqualTo(1));
            }
        }

        [Test]
        public void CompletedWorkerStillFencesSuspendUntilTheOwnerAdoptsItsResult()
        {
            using (var test = new Fixture())
            {
                var binding = test.Start();
                Success(binding.Tick());
                test.Workers.Dequeue()();
                Assert.That(test.Deliveries.Count, Is.EqualTo(1));
                Success(binding.ApplicationPause(true));
                Assert.That(test.Publishes, Is.EqualTo(1));
                Assert.That(binding.LastSaveOutcome, Is.Null);

                test.Deliveries.Dequeue()();
                Assert.That(test.Publishes, Is.EqualTo(2));
                Assert.That(binding.LastSaveOutcome.Work.Capture.Lifecycle.Suspended, Is.True);
                Assert.That(binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent.Payload.Ledger.GenerationSequence, Is.EqualTo(2));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClosingDuringAnOutstandingSaveNeverStartsASecondWriter(bool fileAlreadyFinished)
        {
            using (var test = new Fixture())
            {
                var binding = test.Start();
                Success(binding.Tick());
                if (fileAlreadyFinished) { test.Workers.Dequeue()(); }
                Success(binding.ApplicationPause(true));
                Success(binding.Close());
                if (!fileAlreadyFinished) { test.Workers.Dequeue()(); }
                test.Deliveries.Dequeue()();

                Assert.That(test.Publishes, Is.EqualTo(1));
                Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(binding.LastSaveOutcome.Work.Ticket.Binding.Session.Lifecycle.State, Is.EqualTo("Closed"));
                Assert.That(test.Workers.Count, Is.Zero);
            }
        }

        [Test]
        public void LateCompletionDoesNotChangeTheReplacementSessionsResultOrSlot()
        {
            using (var test = new Fixture())
            {
                var previous = test.Start();
                Success(previous.Tick());
                test.Workers.Dequeue()();
                Success(previous.Close());
                var bytes = test.Port.Stored(StorageFileId.Current).CopyBytes();
                var replacement = Valid(test.Inspect()).Binding;
                var before = replacement.Current;

                test.Deliveries.Dequeue()();

                Assert.That(previous.LastSaveOutcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(replacement.LastSaveOutcome, Is.Null);
                Assert.That(replacement.Current, Is.SameAs(before));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedOrUnknownRotationPreservesThePreviousSaveAndLiveProgress(bool unknown)
        {
            using (var test = new Fixture())
            {
                var binding = test.Start();
                Success(binding.Tick());
                test.CompleteOne();
                var bytes = test.Port.Stored(StorageFileId.Current).CopyBytes();
                test.PublicationFailure = unknown ? "unknown" : "rejected";
                Success(ProductCompositionTestData.Tap(test.Data.Controller.Current, 0));
                test.Data.Clock.Counter = 30000;
                Success(binding.Tick());
                var unchanged = binding.Current;
                test.CompleteOne();

                Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(unknown ? PublicationStatus.OutcomeUnknown : PublicationStatus.NotApplied));
                Assert.That(binding.Current, Is.SameAs(unchanged));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
                test.Data.Clock.Counter = 60000;
                Success(binding.Tick());
                Assert.That(test.Workers.Count, Is.Zero);
                Assert.That(test.Publishes, Is.EqualTo(2));
            }
        }

        internal sealed class Fixture : IDisposable
        {
            internal readonly Queue<Action> Workers = new Queue<Action>();
            internal readonly Queue<Action> Deliveries = new Queue<Action>();
            internal readonly ProductCompositionTestData Data;
            internal readonly ProgressSaveStorageObservationTests.PortDouble Port;
            internal int Publishes;
            internal string PublicationFailure;

            internal Fixture(ISessionBindingHost host = null)
            {
                Data = new ProductCompositionTestData(dispatchSave: Workers.Enqueue, deliverSave: Deliveries.Enqueue, bindingHost: host);
                var owner = Valid(ProgressSaveKey.Create("game-0003", Data.SlotId));
                Port = new ProgressSaveStorageObservationTests.PortDouble(new StorageOperation(owner, Guid.NewGuid()))
                {
                    AcceptFreshOperation = true,
                    Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
                        | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup
                };
                Data.ProgressStorage = Port;
                Port.StageTemporary = (lease, bytes) =>
                {
                    Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
                Port.PublishOverride = (lease, request) =>
                {
                    Publishes++;
                    if (PublicationFailure == "unknown") { throw new TimeoutException(); }
                    if (PublicationFailure == "rejected")
                    {
                        return StorageMutationResult.NotApplied(new FeatureDiagnostic("InjectedPublicationRejection", "storage.publish"));
                    }
                    if (request.Mode == StoragePublishMode.Rotate)
                    {
                        Port.Put(StorageFileId.PreviousNormal, Port.Stored(StorageFileId.Current).CopyBytes());
                    }
                    var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
                    Port.Put(StorageFileId.Current, Port.Stored(temporary).CopyBytes());
                    Port.Remove(temporary);
                    return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
                };
            }

            internal FeatureValidationResult<PrototypeProductComposition> Inspect() =>
                Data.Controller.InspectStartup(Data.Profile, Data.Graph, Data.Registry, Data.Configuration, Data.Policy, Data.Clock,
                    Data.ProgressPolicies, Data.SlotId, Data.ProgressStorage);

            internal SessionLifecycleBinding Start()
            {
                ConfigurationTestData.Error(Inspect(), "ProductStartupChoiceRequired");
                return Valid(Data.Controller.ConfirmStartup(Data.Controller.PendingStartup)).Binding;
            }

            internal void CompleteOne()
            {
                Workers.Dequeue()();
                Deliveries.Dequeue()();
            }

            public void Dispose() { Data.Controller.Dispose(); }
        }
    }
}
