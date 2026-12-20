using System;
using System.Linq;
using System.Text;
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
    public sealed class ProgressSaveWriteStagingTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void StagesExactBytesAndTransfersVerifiedTemporaryOnlyOnce(bool rotate)
        {
            var test = new Fixture(rotate);
            var result = test.Writer.Stage(test.Prepared);

            Assert.That(result.Verified, Is.Not.Null);
            try
            {
                Assert.That(result.Diagnostic, Is.Null);
                Assert.That(result.File, Is.EqualTo(test.Temporary));
                Assert.That(result.Verified.Prepared, Is.SameAs(test.Prepared));
                Assert.That(result.Verified.VerifiedRead.State.Version, Is.EqualTo(test.Prepared.Publication.Temporary.Version));
                Assert.That(result.Verified.RereadCandidate, Is.Not.SameAs(test.Prepared.Candidate));
                Assert.That(result.Verified.RereadCandidate.Payload.Capture.GameplayRevision, Is.EqualTo(test.Prepared.Candidate.Payload.Capture.GameplayRevision));
                CollectionAssert.AreEqual(test.Prepared.CopyBytes(), result.Verified.VerifiedRead.CopyBytes());
                Assert.That(test.Codec.Reads, Is.EqualTo(1));
                Assert.That(test.Writer.Stage(test.Prepared).Diagnostic.Code, Is.EqualTo("StorageTemporaryAlreadyAttempted"));
                Assert.That(test.Writes, Is.EqualTo(1));
                Assert.That(test.Test.Port.Releases, Is.EqualTo(2));
                test.AssertOriginalsPreserved();
            }
            finally
            {
                test.Test.Port.ReleaseLease(test.Prepared.Lease);
            }
        }

        [TestCase("permission", StorageMutationStatus.OutcomeUnknown, "create", 0)]
        [TestCase("capacity", StorageMutationStatus.NotApplied, "write", 0)]
        [TestCase("partial", StorageMutationStatus.PartiallyApplied, "write", 1)]
        [TestCase("flush", StorageMutationStatus.PartiallyApplied, "flush", 2)]
        [TestCase("close", StorageMutationStatus.PartiallyApplied, "close", 2)]
        [TestCase("existing", StorageMutationStatus.NotApplied, "", 2)]
        public void FailedWritePreservesDiagnosticsAndAnyObservableTemporary(string fault, StorageMutationStatus status, string phase, int length)
        {
            var test = new Fixture();
            if (fault == "existing")
            {
                test.Test.Port.Put(test.Temporary, new byte[] { 5, 8 });
            }

            test.Test.Port.StageTemporary = (lease, bytes) =>
            {
                if (fault == "existing")
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageTemporaryExists", "storage.temporary"));
                }

                if (length != 0)
                {
                    test.Test.Port.Put(test.Temporary, bytes.Take(length).ToArray());
                }

                var diagnostic = new FeatureDiagnostic("InjectedTemporaryFailure", "storage.temporary/" + phase, details: fault);
                switch (status)
                {
                    case StorageMutationStatus.PartiallyApplied:
                        return StorageMutationResult.PartiallyApplied(diagnostic, fault == "close" ? StorageGuarantees.FileFlush : StorageGuarantees.None);
                    case StorageMutationStatus.OutcomeUnknown:
                        return StorageMutationResult.OutcomeUnknown(diagnostic);
                    default:
                        return StorageMutationResult.NotApplied(diagnostic);
                }
            };

            var result = test.Writer.Stage(test.Prepared);

            test.AssertFailure(result, fault == "existing" ? "StorageTemporaryExists" : "InjectedTemporaryFailure");
            Assert.That(result.Write.Status, Is.EqualTo(status));
            Assert.That(result.Diagnostic, Is.SameAs(result.Write.Diagnostic));
            Assert.That(test.Test.Port.Stored(test.Temporary).Length, Is.EqualTo(length));
            if (result.Observed != null)
            {
                Assert.That(result.Observed.Value.State.Exists, Is.EqualTo(length != 0));
                Assert.That(result.Observed.Value.Length, Is.EqualTo(length));
            }

            Assert.That(result.Observed == null, Is.EqualTo(fault == "capacity"));
            Assert.That(test.Codec.Reads, Is.Zero);
            if (fault == "existing")
            {
                CollectionAssert.AreEqual(new byte[] { 5, 8 }, result.Observed.Value.CopyBytes());
            }
        }

        [Test]
        public void UnreadableResidualRetainsWriteAndObservationErrors()
        {
            var test = new Fixture();
            test.Test.Port.StageTemporary = (_, bytes) =>
            {
                test.Test.Port.Put(test.Temporary, new[] { bytes[0] });
                return StorageMutationResult.PartiallyApplied(new FeatureDiagnostic("InjectedWriteFailure", "storage.temporary/write"));
            };
            test.Test.Port.ReadOverride = _ => FeatureValidationResult<StorageFileRead>.Failure(
                new FeatureDiagnostic("InjectedReadFailure", "storage.temporary"));

            var result = test.Writer.Stage(test.Prepared);

            test.AssertFailure(result, "InjectedWriteFailure");
            Assert.That(result.Observed.Error.Code, Is.EqualTo("InjectedReadFailure"));
            Assert.That(test.Test.Port.Stored(test.Temporary).Length, Is.EqualTo(1));
            Assert.That(test.Codec.Reads, Is.Zero);
        }

        [TestCase("reread", "InjectedTemporaryReadFailure")]
        [TestCase("absent", "StorageTemporaryMissing")]
        [TestCase("digest", "StorageTemporaryVersionMismatch")]
        [TestCase("bytes", "StorageTemporaryVersionMismatch")]
        [TestCase("codec", "InjectedTemporaryDecodeFailure")]
        [TestCase("owner", "SaveOwnerMismatch")]
        [TestCase("source", "InconsistentSaveProvenance")]
        [TestCase("cross-validation", "InconsistentGameTime")]
        [TestCase("capture", "StorageTemporaryCandidateMismatch")]
        [TestCase("flush-unverified", "StorageTemporaryFlushUnverified")]
        [TestCase("late-ticket", "StorageWriteTicketInactive")]
        [TestCase("release", "InjectedTemporaryReadFailure")]
        public void RereadFailureNeverProducesAVerifiedTemporary(string fault, string code)
        {
            var test = new Fixture();
            test.Codec.ReadFault = fault;
            test.Test.Port.Fault = fault;
            test.Test.Port.StageTemporary = (_, bytes) =>
            {
                test.Test.Port.Put(test.Temporary, bytes);
                test.TicketActive = fault != "late-ticket";
                return StorageMutationResult.Applied(fault == "flush-unverified" ? StorageGuarantees.None : StorageGuarantees.FileFlush);
            };
            test.Test.Port.ReadOverride = file =>
            {
                Assert.That(file, Is.EqualTo(test.Temporary));
                switch (fault)
                {
                    case "reread":
                    case "release":
                        return FeatureValidationResult<StorageFileRead>.Failure(new FeatureDiagnostic("InjectedTemporaryReadFailure", "storage.temporary"));
                    case "absent":
                        return FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Absent);
                    case "digest":
                        var different = test.Test.Port.Stored(StorageFileId.Current).State.Version;
                        return FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(test.Prepared.CopyBytes(), different));
                    case "bytes":
                        byte[] bytes = test.Prepared.CopyBytes();
                        bytes[0] ^= 1;
                        return FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(bytes, test.Prepared.Publication.Temporary.Version));
                    default:
                        return null;
                }
            };

            var result = test.Writer.Stage(test.Prepared);

            test.AssertFailure(result, code);
            Assert.That(result.Write.Status, Is.EqualTo(StorageMutationStatus.Applied));
            CollectionAssert.AreEqual(test.Prepared.CopyBytes(), test.Test.Port.Stored(test.Temporary).CopyBytes());
            if (fault == "release")
            {
                Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            }
        }

        [TestCase(false, "StorageWriteTicketInactive")]
        [TestCase(true, "SaveIoBudgetExceeded")]
        public void RechecksTicketAndBudgetBeforeWriting(bool exhaustBudget, string code)
        {
            var test = new Fixture();
            test.TicketActive = exhaustBudget;
            if (exhaustBudget)
            {
                var budget = test.Test.Operation.Budget;
                Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
            }

            var result = test.Writer.Stage(test.Prepared);

            test.AssertFailure(result, code);
            Assert.That(result.Write, Is.Null);
            Assert.That(test.Test.Port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(test.Writes, Is.Zero);
        }

        internal sealed class Fixture
        {
            internal readonly Scenario Test = new Scenario();
            internal readonly Preparation Writer;
            internal readonly Preparation.Request Request;
            internal readonly Preparation.Prepared Prepared;
            internal readonly StorageFileId Temporary;
            internal readonly CodecDouble Codec;
            internal bool TicketActive = true;
            internal int Writes;
            private readonly byte[] _currentBytes;
            private readonly byte[] _backupBytes;

            internal Fixture(bool rotate = true, bool nonCanonicalCurrent = false, bool keepPrevious = true)
            {
                Test.Port.Capabilities |= StorageGuarantees.FileFlush | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
                var genesis = Running(Test.Source);
                var current = Successor(genesis, '3');
                if (rotate)
                {
                    Test.Put(StorageFileId.Current, current);
                    if (nonCanonicalCurrent)
                    {
                        byte[] prefixed = new[] { (byte)' ' }.Concat(Test.Port.Stored(StorageFileId.Current).CopyBytes()).ToArray();
                        Test.Port.Put(StorageFileId.Current, prefixed);
                    }

                    if (keepPrevious)
                    {
                        Test.Put(StorageFileId.PreviousNormal, genesis);
                    }
                }

                _currentBytes = Test.Port.Stored(StorageFileId.Current).CopyBytes();
                _backupBytes = Test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes();
                var recovery = Test.Decide();
                Request = new Preparation.Request(Test.Operation, Test, rotate ? StoragePublishMode.Rotate : StoragePublishMode.Create,
                    recovery, Test.Port.Stored(StorageFileId.Current).State, Test.Port.Stored(StorageFileId.PreviousNormal).State,
                    rotate ? Successor(current, '4') : genesis);
                Codec = new CodecDouble(Test.Source);
                Writer = new Preparation(Test.Port, Codec);
                var preparation = Writer.Prepare(Request, Test.Source, true, operation => ReferenceEquals(operation, Test.Operation) && TicketActive, EvidenceState.Clear);
                Assert.That(preparation.Diagnostic, Is.Null);
                Prepared = preparation.Candidate;
                Temporary = StorageFileId.Temporary(Test.Operation.OperationId);
                Test.Port.StageTemporary = (_, bytes) =>
                {
                    Writes++;
                    Test.Port.Put(Temporary, bytes);
                    return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
                };
            }

            internal void AssertFailure(Preparation.StagingResult result, string code)
            {
                Assert.That(result.Verified, Is.Null);
                Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
                Assert.That(Test.Port.Releases, Is.EqualTo(3));
                AssertOriginalsPreserved();
            }

            internal void AssertOriginalsPreserved()
            {
                Assert.That(Test.Port.Stored(StorageFileId.Current).CopyBytes(), Is.EqualTo(_currentBytes));
                Assert.That(Test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes(), Is.EqualTo(_backupBytes));
            }
        }

        internal sealed class CodecDouble : IProgressSaveDocumentCodec
        {
            private readonly IProgressSaveDocumentCodec _codec = new ProgressSaveDocumentWriter();
            private readonly ProgressSaveSource _source;
            internal string ReadFault;
            internal int Reads;

            internal CodecDouble(ProgressSaveSource source) { _source = source; }

            public FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope, ProgressSaveValidationWork work) => _codec.Encode(envelope, work);

            public FeatureValidationResult<ProgressSaveEnvelope> ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner,
                ProgressSaveKey sourceKey, ProgressSaveValidationWork work)
            {
                Reads++;
                if (ReadFault == "owner")
                {
                    byte[] foreign = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("slot-0001", "slot-0002"));
                    var otherOwner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0002"));
                    return _codec.ReadEnvelope(foreign, otherOwner, otherOwner, work);
                }

                var read = _codec.ReadEnvelope(bytes, expectedOwner, sourceKey, work);
                if (ReadFault == "codec")
                {
                    return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("InjectedTemporaryDecodeFailure", "bytes"));
                }

                if (ReadFault == "source")
                {
                    return FeatureValidationResult<ProgressSaveEnvelope>.Success(Running(ProgressSaveGameplayValidationTests.Source(revision: 2)));
                }

                if (ReadFault != "capture" && ReadFault != "cross-validation")
                {
                    return read;
                }

                var payload = read.Value.Payload;
                var time = ReadFault == "cross-validation" ? Running(_source, "axes").Payload.Time : payload.Time;
                var capture = new ProgressSaveCapture(payload.Capture.GameplayRevision + 1, payload.Capture.ObservationRevision);
                return FeatureValidationResult<ProgressSaveEnvelope>.Success(new ProgressSaveEnvelope(read.Value.Header,
                    new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts, time, payload.Observation, payload.Lifecycle, capture, payload.Ledger)));
            }
        }
    }
}
