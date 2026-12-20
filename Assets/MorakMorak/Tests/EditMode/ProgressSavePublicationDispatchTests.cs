using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSaveWriteStagingTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePublicationDispatchTests
    {
        [TestCase(false, StoragePublishMode.Create, StorageGuarantees.AtomicCreate)]
        [TestCase(true, StoragePublishMode.Rotate, StorageGuarantees.AtomicReplaceWithBackup)]
        public void PortCompletionHandsOffVerificationAndKeepsLease(bool rotate, StoragePublishMode mode, StorageGuarantees guarantee)
        {
            var test = new Fixture(rotate);
            var ready = Ready(test);
            int calls = 0;
            test.Test.Port.PublishOverride = (lease, request) =>
            {
                calls++;
                Assert.That(lease, Is.SameAs(test.Prepared.Lease));
                Assert.That(request, Is.SameAs(test.Prepared.Publication));
                Assert.That(request.Mode, Is.EqualTo(mode));
                Assert.That(request.RequiredPublicationGuarantee, Is.EqualTo(guarantee));
                Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
                return StorageMutationResult.Applied(guarantee);
            };

            var result = test.Writer.Publish(ready);

            try
            {
                Assert.That(result.Status, Is.EqualTo(Status.AwaitingVerification));
                Assert.That(result.Request, Is.SameAs(ready));
                Assert.That(result.Diagnostic, Is.Null);
                Assert.That(result.PortResult.ObservedGuarantees, Is.EqualTo(guarantee));
                Assert.That(test.Test.Port.Releases, Is.EqualTo(2));
                Assert.That(test.Writer.Publish(ready).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                test.Test.Port.ReleaseLease(ready.Lease);
            }

            // Releasing the handle alone cannot resolve a missing W6 confirmation.
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
        }

        [TestCase("port-rejected", "StorageVersionChanged")]
        [TestCase("stale-ticket", "StorageWriteTicketInactive")]
        [TestCase("changed-session", "StorageWriteSessionChanged")]
        public void KnownPreDispatchFailureDoesNotCreateUnresolvedPublication(string fault, string code)
        {
            var test = new Fixture();
            object session = test.Test;
            var ready = Ready(test, _ => CurrentContext(test, session));
            int calls = 0;
            var refused = StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageVersionChanged", "storage.current"));
            test.Test.Port.PublishOverride = (_, _) =>
            {
                calls++;
                return refused;
            };
            test.TicketActive = fault != "stale-ticket";
            if (fault == "changed-session")
            {
                session = new object();
            }

            var result = test.Writer.Publish(ready);

            Assert.That(result.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.PortResult, Is.SameAs(fault == "port-rejected" ? refused : null));
            Assert.That(calls, Is.EqualTo(fault == "port-rejected" ? 1 : 0));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
            Assert.That(result.Cleanup.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.False);
            test.AssertOriginalsPreserved();

            var next = new Preparation(test.Test.Port, new ProgressSaveDocumentWriter())
                .Prepare(test.Request, test.Test.Source, true, _ => true, EvidenceState.Clear);
            Assert.That(next.Diagnostic, Is.Null);
            test.Test.Port.ReleaseLease(next.Candidate.Lease);
        }

        [TestCase("unknown", "InjectedInterruptedPublication", false)]
        [TestCase("partial", "InjectedInterruptedPublication", true)]
        [TestCase("timeout", "StoragePublicationUnknown", true)]
        [TestCase("missing-result", "StoragePublicationUnknown", true)]
        [TestCase("unverified-guarantee", "StoragePublicationGuaranteeUnverified", true)]
        public void UncertainPublicationFencesSameOwnerAcrossWritersAndPreservesObservedEffects(string fault, string code, bool moved)
        {
            var test = new Fixture();
            var ready = Ready(test);
            var currentId = StorageFileId.Current;
            var original = test.Test.Port.Stored(currentId);
            int calls = 0;
            test.Test.Port.PublishOverride = (_, _) =>
            {
                calls++;
                if (moved)
                {
                    test.Test.Port.Put(StorageFileId.PreviousNormal, original.CopyBytes());
                    test.Test.Port.Put(currentId, test.Prepared.CopyBytes());
                    test.Test.Port.Remove(test.Temporary);
                }

                var failure = new FeatureDiagnostic("InjectedInterruptedPublication", "storage.publish");
                switch (fault)
                {
                    case "unknown": return StorageMutationResult.OutcomeUnknown(failure);
                    case "partial": return StorageMutationResult.PartiallyApplied(failure);
                    case "timeout": throw new TimeoutException();
                    case "missing-result": return null;
                    default: return StorageMutationResult.Applied();
                }
            };

            var result = test.Writer.Publish(ready);

            Assert.That(result.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Request, Is.SameAs(ready));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.EqualTo(!moved));
            CollectionAssert.AreEqual(moved ? test.Prepared.CopyBytes() : original.CopyBytes(), test.Test.Port.Stored(currentId).CopyBytes());
            Assert.That(test.Writer.Publish(ready).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            Assert.That(calls, Is.EqualTo(1));

            int acquisitions = test.Test.Port.Acquisitions;
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Test.Port.Acquisitions, Is.EqualTo(acquisitions));
        }

        internal static Preparation.ReadyToPublish Ready(Fixture test, Func<StorageOperation, Preparation.WriteContext> getContext = null)
        {
            var staged = test.Writer.Stage(test.Prepared);
            Assert.That(staged.Diagnostic, Is.Null);
            var ready = test.Writer.ConfirmForPublication(staged.Verified, getContext ?? (_ => CurrentContext(test, test.Test)));
            Assert.That(ready.Diagnostic, Is.Null);
            return ready.Ready;
        }

        private static Preparation.WriteContext CurrentContext(Fixture test, object session) =>
            new Preparation.WriteContext(session, test.Test.Operation.Owner, test.Test.Source, true, EvidenceState.Clear);

        internal static Preparation.Result FollowUp(Fixture test)
        {
            var original = test.Request;
            var owner = original.Operation.Owner;
            var sameOwner = GameplayModelTestData.Valid(ProgressSaveKey.Create(owner.GameId, owner.SlotId));
            var fresh = new Preparation.Request(new StorageOperation(sameOwner, Guid.NewGuid()), new object(), original.Mode,
                original.Recovery, original.ExpectedCurrent, original.ExpectedPrevious, original.Candidate);
            return new Preparation(test.Test.Port, new ProgressSaveDocumentWriter())
                .Prepare(fresh, test.Test.Source, true, _ => true, EvidenceState.Clear);
        }
    }
}
