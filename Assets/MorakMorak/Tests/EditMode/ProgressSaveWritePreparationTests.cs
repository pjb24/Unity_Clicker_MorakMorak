using System;
using System.Linq;
using System.Security.Cryptography;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSaveRecoveryTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveWritePreparationTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;

        [TestCase("create")]
        [TestCase("rotate")]
        [TestCase("rotate-with-backup")]
        public void SealsCandidateAndTransfersWriteLeaseWithExactExpectations(string kind)
        {
            var test = NewScenario();
            var genesis = Running(test.Source);
            var mode = kind == "create" ? StoragePublishMode.Create : StoragePublishMode.Rotate;
            var original = kind == "rotate-with-backup" ? Successor(genesis, '3') : genesis;
            if (mode == StoragePublishMode.Rotate)
            {
                test.Put(Current, original);
            }

            if (kind == "rotate-with-backup")
            {
                test.Put(Backup, genesis);
            }

            var recovery = test.Decide();
            var envelope = mode == StoragePublishMode.Create ? genesis : Successor(original, '4');
            var request = Request(test, recovery, mode, envelope);
            var codec = new CodecDouble();
            var result = Prepare(test, request, codec: codec);

            Assert.That(result.Diagnostic, Is.Null);
            var prepared = result.Candidate;
            try
            {
                Assert.That(prepared.Lease.Operation, Is.SameAs(test.Operation));
                Assert.That(prepared.Observation, Is.SameAs(recovery.Observation));
                Assert.That(prepared.Candidate, Is.SameAs(envelope));
                Assert.That(prepared.OriginalCurrent, Is.SameAs(recovery.File));
                Assert.That(prepared.Publication.Mode, Is.EqualTo(mode));
                Assert.That(prepared.Publication.Current, Is.SameAs(request.ExpectedCurrent));
                Assert.That(prepared.Publication.PreviousNormal, Is.SameAs(request.ExpectedPrevious));
                Assert.That(test.Port.Acquisitions, Is.EqualTo(3));
                Assert.That(test.Port.Releases, Is.EqualTo(2));

                var expected = codec.Encoded.ToArray();
                codec.Encoded[0] ^= 1;
                prepared.CopyBytes()[1] ^= 1;
                Assert.That(prepared.Length, Is.EqualTo(expected.Length));
                CollectionAssert.AreEqual(expected, prepared.CopyBytes());
                using (var hash = SHA256.Create())
                {
                    Assert.That(prepared.Publication.Temporary.Version, Is.EqualTo(Convert.ToBase64String(hash.ComputeHash(expected))));
                }
            }
            finally
            {
                test.Port.ReleaseLease(prepared.Lease);
            }
        }

        [TestCase("existing-create", "StorageWriteIntentMismatch")]
        [TestCase("empty-rotate", "StorageWriteIntentMismatch")]
        [TestCase("repair", "StorageWriteIntentMismatch")]
        [TestCase("backup-offer", "StorageExplicitRecoveryRequired")]
        [TestCase("residual", "StorageMaintenanceRequired")]
        [TestCase("foreign-current", "SaveOwnerMismatch")]
        [TestCase("foreign-owner", "SaveOwnerMismatch")]
        [TestCase("wrong-current", "StorageVersionChanged")]
        [TestCase("wrong-backup", "StorageVersionChanged")]
        [TestCase("unresolved", "StorageRecoveryEvidenceHeld")]
        [TestCase("unknown", "OutcomeUnknown")]
        [TestCase("service", "MissingFeatureHandler")]
        [TestCase("target", "StorageRecoveryTargetChanged")]
        [TestCase("capabilities", "StorageCapabilityUnavailable")]
        [TestCase("inactive", "StorageWriteTicketInactive")]
        public void RejectsUnadmittedRequestsBeforeAcquiringWriteLease(string kind, string code)
        {
            var test = NewScenario();
            var genesis = Running(test.Source);
            var current = kind == "wrong-backup" ? Successor(genesis, '3') : genesis;
            bool rotate = kind == "empty-rotate" || kind == "residual" || kind == "wrong-current" || kind == "wrong-backup";
            if (kind == "existing-create" || (rotate && kind != "empty-rotate"))
            {
                test.Put(Current, current);
            }

            if (kind == "wrong-backup" || kind == "backup-offer")
            {
                test.Put(Backup, genesis);
            }

            if (kind == "residual" || kind == "foreign-current")
            {
                var bytes = kind == "residual" ? new[] { (byte)'{' } :
                    System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8
                        .GetString(GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(genesis)))
                        .Replace("slot-0001", "slot-0002"));
                test.Port.Put(kind == "residual" ? StorageFileId.Temporary(Guid.NewGuid()) : Current, bytes);
            }

            var recovery = test.Decide();
            var mode = kind == "repair" ? StoragePublishMode.Repair : rotate ? StoragePublishMode.Rotate : StoragePublishMode.Create;
            var owner = kind == "foreign-owner" ? GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0002")) : null;
            var request = new Preparation.Request(owner == null ? test.Operation : new StorageOperation(owner, Guid.NewGuid()), test, mode, recovery,
                kind == "wrong-current" ? StorageFileState.Absent : Observed(recovery, Current),
                kind == "wrong-backup" ? StorageFileState.Absent : Observed(recovery, Backup),
                kind == "wrong-backup" ? Successor(current, '4') : genesis);
            var evidence = kind == "unknown" ? EvidenceState.PublicationOutcomeUnknown
                : kind == "unresolved" ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear;
            if (kind == "capabilities")
            {
                test.Port.Capabilities = StorageGuarantees.CooperativeLease;
            }

            int acquisitions = test.Port.Acquisitions;
            var target = kind == "target" ? ProgressSaveGameplayValidationTests.Source(revision: 2) : test.Source;
            var result = new Preparation(test.Port, new ProgressSaveDocumentWriter())
                .Prepare(request, target, kind != "service", _ => kind != "inactive", evidence);

            AssertFailure(result, code);
            Assert.That(test.Port.Acquisitions, Is.EqualTo(acquisitions));
        }

        [TestCase("read", "StorageReadFailed")]
        [TestCase("changed", "StorageObservationChanged")]
        [TestCase("late-residual", "StorageObservationChanged")]
        [TestCase("domain", "InconsistentSaveCapture")]
        [TestCase("requires-genesis", "CompatibilityReviewRequired")]
        [TestCase("encoding", "InjectedEncodingFailure")]
        [TestCase("lease", "StorageLeaseUnavailable")]
        [TestCase("budget", "SaveIoBudgetExceeded")]
        [TestCase("ticket-after-encode", "StorageWriteTicketInactive")]
        [TestCase("release", "InjectedEncodingFailure")]
        public void FailureDuringPreparationDoesNotExposeBytesAndReleasesAcquiredLease(string kind, string code)
        {
            var test = NewScenario();
            var genesis = Running(test.Source);
            var recovery = test.Decide();
            var envelope = kind == "domain" ? Running(test.Source, "foreign-context")
                : kind == "requires-genesis" ? Successor(genesis, '3') : genesis;
            var request = Request(test, recovery, StoragePublishMode.Create, envelope);
            var codec = new CodecDouble { Fail = kind == "encoding" || kind == "release" };
            test.Port.Fault = kind;
            if (kind == "changed" || kind == "late-residual")
            {
                test.Put(kind == "changed" ? Current : StorageFileId.Temporary(Guid.NewGuid()), genesis);
            }

            if (kind == "budget")
            {
                Assert.That(test.Operation.Budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes), Is.Null);
            }

            var result = Prepare(test, request, _ => kind != "ticket-after-encode" || codec.Encoded == null, codec);

            AssertFailure(result, code);
            if (kind == "release")
            {
                Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            }
            else
            {
                Assert.That(result.ReleaseDiagnostic, Is.Null);
            }
            Assert.That(test.Port.Acquisitions, Is.EqualTo(3));
            Assert.That(test.Port.Releases, Is.EqualTo(kind == "lease" ? 2 : 3));
        }

        [Test]
        public void RefusesRotationWithoutAnImmediateSuccessor()
        {
            var test = NewScenario();
            var original = Running(test.Source);
            test.Put(Current, original);
            var request = Request(test, test.Decide(), StoragePublishMode.Rotate, original);

            AssertFailure(Prepare(test, request), "InconsistentSaveHistory");
            Assert.That(test.Port.Releases, Is.EqualTo(3));
        }

        [Test]
        public void CaptureMismatchCannotHandOffARotationWithValidCurrentAndBackup()
        {
            var test = NewScenario();
            var genesis = Running(test.Source);
            var current = Successor(genesis, '3');
            test.Put(Backup, genesis);
            test.Put(Current, current);
            var originalCurrent = test.Port.Stored(Current);
            var originalBackup = test.Port.Stored(Backup);
            var next = Successor(current, '4');
            var payload = next.Payload;
            var inconsistentCapture = new ProgressSaveCapture(payload.Capture.GameplayRevision, payload.Capture.ObservationRevision + 1);
            var invalid = new ProgressSaveEnvelope(next.Header, new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts,
                payload.Time, payload.Observation, payload.Lifecycle, inconsistentCapture, payload.Ledger));
            var request = Request(test, test.Decide(), StoragePublishMode.Rotate, invalid);

            var result = Prepare(test, request);

            AssertFailure(result, "InconsistentSaveCapture");
            Assert.That(result.Diagnostic.Field, Is.EqualTo("#/payload/capture/observationRevision"));
            Assert.That(result.ReleaseDiagnostic, Is.Null);
            Assert.That(test.Port.Stored(Current), Is.SameAs(originalCurrent));
            Assert.That(test.Port.Stored(Backup), Is.SameAs(originalBackup));
            Assert.That(test.Port.Stored(StorageFileId.Temporary(test.Operation.OperationId)).State.Exists, Is.False);
            Assert.That(test.Port.Releases, Is.EqualTo(3));
        }

        private static Scenario NewScenario()
        {
            var test = new Scenario();
            test.Port.Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
                | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
            return test;
        }

        private static Preparation.Request Request(Scenario test, Result recovery, StoragePublishMode mode, ProgressSaveEnvelope envelope)
        {
            return new Preparation.Request(test.Operation, test, mode, recovery, Observed(recovery, Current), Observed(recovery, Backup), envelope);
        }

        private static StorageFileState Observed(Result recovery, StorageFileId file)
        {
            var fileRead = recovery.Observation.Files.Single(entry => entry.File.Equals(file)).Read;
            return fileRead == null ? StorageFileState.Absent : fileRead.State;
        }

        private static Preparation.Result Prepare(Scenario test, Preparation.Request request, Func<StorageOperation, bool> active = null,
            IProgressSaveDocumentCodec codec = null)
        {
            return new Preparation(test.Port, codec ?? new ProgressSaveDocumentWriter())
                .Prepare(request, test.Source, true, active ?? (_ => true), EvidenceState.Clear);
        }

        private static void AssertFailure(Preparation.Result result, string code)
        {
            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.Diagnostic, Is.Not.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private sealed class CodecDouble : IProgressSaveDocumentCodec
        {
            internal bool Fail;
            internal byte[] Encoded;

            public FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope, ProgressSaveValidationWork work)
            {
                if (Fail)
                {
                    return FeatureValidationResult<byte[]>.Failure(new FeatureDiagnostic("InjectedEncodingFailure", "storage"));
                }

                var encoded = new ProgressSaveDocumentWriter().Encode(envelope, work);
                Encoded = encoded.Value;
                return encoded;
            }

            public FeatureValidationResult<ProgressSaveEnvelope> ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner,
                ProgressSaveKey sourceKey, ProgressSaveValidationWork work) => throw new NotSupportedException();
        }
    }
}
