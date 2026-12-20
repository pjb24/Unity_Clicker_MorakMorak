using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSavePublicationDispatchTests;
using static MorakMorak.Tests.EditMode.ProgressSaveWriteStagingTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePublicationFinalizationTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;

        [TestCase(false)]
        [TestCase(true)]
        public void LeaseReleaseResultDoesNotChangeWriteConfirmation(bool releaseFails)
        {
            var test = new Fixture();
            var verification = test.Writer.VerifyPublication(Dispatch(test, applied: true, changeFiles: true));
            Assert.That(verification.Status, Is.EqualTo(Status.WriteConfirmed));
            test.Test.Port.Fault = releaseFails ? "release" : null;

            var result = test.Writer.FinalizePublication(verification);

            Assert.That(result.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(result.Owner, Is.SameAs(test.Test.Operation.Owner));
            Assert.That(result.Ticket, Is.EqualTo(test.Test.Operation.OperationId));
            Assert.That(result.Verification, Is.SameAs(verification));
            Assert.That(result.Diagnostic, Is.Null);
            Assert.That(result.Cleanup, Is.Null);
            Assert.That(test.Writer.FinalizePublication(verification), Is.SameAs(result));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            Assert.That(result.EvidenceState, Is.EqualTo(releaseFails ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear));
            if (releaseFails)
            {
                Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
                Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
                test.Test.Port.Fault = null;
                var observation = ObserveFresh(test);
                Assert.That(test.Writer.ReconcilePublication(result, observation, test.Test.Source, true).Recovery.Status, Is.EqualTo(Decision.ReadReady));
            }
            else
            {
                Assert.That(result.ReleaseDiagnostic, Is.Null);
                var observation = ObserveFresh(test);
                var recovered = test.Test.Recovery.Decide(observation, test.Test.Source, true, EvidenceState.Clear);
                var operation = observation.Operation;
                var oldLedger = recovered.Candidate.Payload.Ledger;
                char nextId = oldLedger.GenerationId[0] == '5' ? '6' : '5';
                var request = new Preparation.Request(operation, new object(), StoragePublishMode.Rotate, recovered,
                    test.Test.Port.Stored(Current).State, test.Test.Port.Stored(Backup).State,
                    ProgressSaveRecoveryTests.Successor(recovered.Candidate, nextId));
                var next = test.Writer.Prepare(request, test.Test.Source, true, _ => true, EvidenceState.Clear);
                Assert.That(next.Diagnostic, Is.Null);
                test.Test.Port.ReleaseLease(next.Candidate.Lease);
            }
        }

        [TestCase("cleanup-error", "InjectedCleanupFailure")]
        [TestCase("changed-temporary", "StorageVersionChanged")]
        [TestCase("changed-current", "StorageVersionChanged")]
        public void RejectionPreservesUnprovenResidualAndSeparatesCleanupFailure(string fault, string code)
        {
            var test = new Fixture();
            var ready = Ready(test);
            test.Test.Port.PublishOverride = (_, _) =>
            {
                if (fault == "changed-temporary")
                {
                    test.Test.Port.Put(test.Temporary, new byte[] { 8 });
                }
                else if (fault == "changed-current")
                {
                    test.Test.Port.Put(Current, new byte[] { 9 });
                }

                return StorageMutationResult.NotApplied(new FeatureDiagnostic("InjectedRejection", "storage.publish"));
            };
            test.Test.Port.CleanupOverride = (_, _) => StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("InjectedCleanupFailure", "storage.temporary"));

            var publication = test.Writer.Publish(ready);
            var result = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(result.Status, Is.EqualTo(Status.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("InjectedRejection"));
            Assert.That(result.Cleanup.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.EvidenceState, Is.EqualTo(EvidenceState.UnresolvedEvidence));
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.True);
            Assert.That(test.Test.Port.CleanupCalls, Is.EqualTo(fault == "cleanup-error" ? 1 : 0));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void UnknownOutcomeReconcilesOnlyWithACleanMatchedFileSet(bool rotate, bool published)
        {
            var test = new Fixture(rotate);
            var dispatch = Dispatch(test, applied: false, changeFiles: published);
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(dispatch));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            if (!published)
            {
                var residual = ObserveFresh(test);
                Assert.That(test.Writer.ReconcilePublication(final, residual, test.Test.Source, true).Recovery.Status, Is.EqualTo(Decision.Held));
                Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.True);
                // Simulate a separate explicit recovery action resolving the residual before re-observation.
                test.Test.Port.Remove(test.Temporary);
            }

            var observation = ObserveFresh(test);
            var proof = test.Writer.ReconcilePublication(final, observation, test.Test.Source, true);

            Assert.That(proof.Status, Is.EqualTo(published ? Status.WriteConfirmed : Status.NotApplied));
            Assert.That(proof.Recovery.Status, Is.EqualTo(!published && !rotate ? Decision.NoData : Decision.ReadReady));
            Assert.That(proof.Original, Is.SameAs(final));
            Assert.That(test.Writer.ReconcilePublication(final, observation, test.Test.Source, true).Recovery.Diagnostic.Code,
                Is.EqualTo("StoragePublicationTicketMismatch"));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
        }

        [TestCase("original-ticket", "StoragePublicationTicketMismatch")]
        [TestCase("unrelated-current", "StoragePublicationEvidenceMismatch")]
        [TestCase("changed-after-observation", "StorageObservationChanged")]
        [TestCase("observation-read-error", "StorageReadFailed")]
        public void UnknownRecoveryRejectsStaleOrUnrelatedEvidence(string fault, string code)
        {
            var test = new Fixture();
            var dispatch = Dispatch(test, applied: false, changeFiles: true);
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(dispatch));
            if (fault == "unrelated-current")
            {
                test.Test.Port.Put(Current, new byte[] { 9 });
            }

            test.Test.Port.Fault = fault == "observation-read-error" ? "read" : null;
            var observation = ObserveFresh(test, fault == "original-ticket");
            if (fault == "changed-after-observation")
            {
                test.Test.Port.Put(Current, new byte[] { 9 });
            }

            var proof = test.Writer.ReconcilePublication(final, observation, test.Test.Source, true);

            Assert.That(proof.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(proof.Recovery.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(proof.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
        }

        [Test]
        public void ReadbackFailureCanBeResolvedByALaterStableObservation()
        {
            var test = new Fixture();
            var dispatch = Dispatch(test, applied: true, changeFiles: true);
            test.Test.Port.Fault = "read";
            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(dispatch));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo("StorageReadFailed"));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            test.Test.Port.Fault = null;
            var proof = test.Writer.ReconcilePublication(final, ObserveFresh(test), test.Test.Source, true);

            Assert.That(proof.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(proof.Recovery.Status, Is.EqualTo(Decision.ReadReady));
            Assert.That(proof.Original, Is.SameAs(final));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
        }

        private static Preparation.PublicationResult Dispatch(Fixture test, bool applied, bool changeFiles)
        {
            var ready = Ready(test);
            test.Test.Port.PublishOverride = (_, request) =>
            {
                if (changeFiles)
                {
                    if (request.Mode == StoragePublishMode.Rotate)
                    {
                        test.Test.Port.Put(Backup, test.Test.Port.Stored(Current).CopyBytes());
                    }

                    test.Test.Port.Put(Current, test.Prepared.CopyBytes());
                    test.Test.Port.Remove(test.Temporary);
                }

                return applied ? StorageMutationResult.Applied(request.RequiredPublicationGuarantee)
                    : StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("InjectedOutcomeUnknown", "storage.publish"));
            };
            return test.Writer.Publish(ready);
        }

        private static ProgressSaveStorageObserver.Observation ObserveFresh(Fixture test, bool reuseTicket = false)
        {
            var operation = reuseTicket ? test.Test.Operation : new StorageOperation(test.Test.Operation.Owner, Guid.NewGuid());
            test.Test.Port.UseOperation(operation);
            var observer = new ProgressSaveStorageObserver(test.Test.Port, new ProgressSaveDocumentWriter());
            return observer.Observe(operation, test.Test.Source, true, (_, state, _) =>
            {
                var observed = test.Prepared.Observation.Files.FirstOrDefault(file => file.Read.State.Version == state.Version);
                var history = state.Version == test.Prepared.Publication.Temporary.Version ? test.Prepared.Candidate
                    : observed == null ? null : observed.Original;
                return FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(new ProgressSaveStorageObserver.Evidence(test.Test.Source, history));
            });
        }
    }
}
