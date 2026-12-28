using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.ProgressSaveGameplayValidationTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveStorageObservationTests
    {
        private static readonly StorageFileId Temporary = StorageFileId.Temporary(new Guid("90000000-0000-0000-0000-000000000001"));
        private static readonly StorageFileId Quarantine = StorageFileId.Quarantine(new Guid("90000000-0000-0000-0000-000000000002"));

        [Test]
        public void ObservesEachRoleAndConfirmsAgainWithinTheSameIoBudget()
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            byte[] bytes = Encode(Running(source));
            port.Put(StorageFileId.Current, bytes);
            port.Put(StorageFileId.PreviousNormal, bytes);
            port.Put(Temporary, bytes);
            port.Put(Quarantine, bytes);
            var observer = Reader(port);
            var result = observer.Observe(operation, source, true, Resolve(source));

            Assert.That(result.IsStable, Is.True);
            CollectionAssert.AreEquivalent(new[] { StorageFileId.Current, StorageFileId.PreviousNormal, Temporary, Quarantine }, result.Directory.Files);
            Assert.That(result.Files.All(file => file.Status == FileStatus.Valid && file.Original != null), Is.True);
            Assert.That(Row(result, StorageFileId.Current).Candidate, Is.Not.Null);
            Assert.That(Row(result, StorageFileId.PreviousNormal).Candidate, Is.Not.Null);
            Assert.That(Row(result, Temporary).Candidate, Is.Null);
            Assert.That(Row(result, Quarantine).Candidate, Is.Null);
            CollectionAssert.AreEqual(bytes, Row(result, Temporary).Read.CopyBytes());
            Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(bytes.Length * 8));
            Assert.That(observer.Confirm(result), Is.Null);
            Assert.That(operation.Budget.ReadWriteBytes, Is.EqualTo(bytes.Length * 12));
            Assert.That(port.Releases, Is.EqualTo(2));
        }

        [Test]
        public void EmptyObservationConfirmsOnlyTheTwoFixedRolesWereAbsent()
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);

            var result = Reader(port).Observe(operation, source, true, Resolve(source));

            Assert.That(result.IsStable, Is.True);
            Assert.That(result.Directory.Files, Is.Empty);
            Assert.That(result.Files.Count, Is.EqualTo(2));
            Assert.That(result.Files.All(row => row.Status == FileStatus.Absent && row.Read == StorageFileRead.Absent), Is.True);
            Assert.That(port.Reads, Is.EqualTo(4));
        }

        [TestCase("structural", FileStatus.Corrupt, "InvalidJson")]
        [TestCase("domain", FileStatus.Corrupt, "InconsistentSaveCapture")]
        [TestCase("schema", FileStatus.ReviewRequired, "UnsupportedSaveSchema")]
        [TestCase("owner", FileStatus.ForeignOwner, "SaveOwnerMismatch")]
        [TestCase("source", FileStatus.ReviewRequired, "CompatibilityReviewRequired")]
        public void DistinguishesFileProblemsAndRetainsRawBytes(string fault, FileStatus status, string code)
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            byte[] normal = Encode(Running(source));
            byte[] bytes = normal;
            switch (fault)
            {
                case "structural": bytes = Encoding.UTF8.GetBytes("{"); break;
                case "domain": bytes = Encode(Running(source, "foreign-context")); break;
                case "schema": bytes = Replace(normal, "\"saveSchema\":1", "\"saveSchema\":2"); break;
                case "owner": bytes = Replace(normal, "\"slotId\":\"slot-0001\"", "\"slotId\":\"slot-0002\""); break;
            }

            port.Put(StorageFileId.Current, bytes);
            port.Put(StorageFileId.PreviousNormal, normal);
            var resolve = Resolve(source);
            var result = Reader(port).Observe(operation, source, true,
                (file, state, parsed) => fault == "source" && file.Equals(StorageFileId.Current) ? null : resolve(file, state, parsed));

            Assert.That(result.IsStable, Is.True);
            var current = Row(result, StorageFileId.Current);
            Assert.That(current.Status, Is.EqualTo(status));
            Assert.That(current.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(current.Candidate, Is.Null);
            CollectionAssert.AreEqual(bytes, current.Read.CopyBytes());
            Assert.That(Row(result, StorageFileId.PreviousNormal).Status, Is.EqualTo(FileStatus.Valid));
        }

        [Test]
        public void VerifiesTheOriginalEvenWhenItsLocalSaveWasOffAndKeepsTargetConflictForReview()
        {
            var source = Source(configurationChange: text => text.Replace("\"id\":\"feature-0030\",\"requested\":true",
                "\"id\":\"feature-0030\",\"requested\":false"));
            var target = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            port.Put(StorageFileId.Current, Encode(Running(source)));

            var result = Reader(port).Observe(operation, target, true, Resolve(source));

            Assert.That(result.IsStable, Is.True);
            var row = Row(result, StorageFileId.Current);
            Assert.That(row.Status, Is.EqualTo(FileStatus.ReviewRequired));
            Assert.That(row.Diagnostic.Code, Is.EqualTo("ConfigurationRevisionConflict"));
            Assert.That(row.Original, Is.Not.Null);
            Assert.That(row.Candidate, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LedgerVerificationUsesIndependentEvidence(bool supplied)
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            var persisted = Offline(source);
            port.Put(StorageFileId.Current, Encode(persisted));
            var original = supplied ? Offline(source) : null;
            var result = Reader(port).Observe(operation, source, true,
                (file, state, parsed) => FeatureValidationResult<Evidence>.Success(new Evidence(source, original)));

            Assert.That(result.IsStable, Is.True);
            var row = Row(result, StorageFileId.Current);
            Assert.That(row.Status, Is.EqualTo(supplied ? FileStatus.Valid : FileStatus.ReviewRequired));
            if (!supplied)
            {
                Assert.That(row.Diagnostic.Code, Is.EqualTo("CompatibilityReviewRequired"));
            }
        }

        [TestCase("lease", "StorageLeaseUnavailable")]
        [TestCase("directory", "StorageObservationFailed")]
        [TestCase("read", "StorageReadFailed")]
        [TestCase("release", "StorageLeaseReleaseFailed")]
        public void IoFailureIsNeverAStableObservationOrAbsence(string fault, string code)
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation) { Fault = fault };
            port.Put(StorageFileId.Current, Encode(Running(source)));
            var result = Reader(port).Observe(operation, source, true, Resolve(source));

            Assert.That(result.IsStable, Is.False);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Files.All(file => file.Candidate == null), Is.True);
            if (fault == "read")
            {
                Assert.That(Row(result, StorageFileId.Current).Status, Is.EqualTo(FileStatus.Unavailable));
                Assert.That(Row(result, StorageFileId.Current).Read, Is.Null);
            }

            if (fault == "release")
            {
                Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo(code));
                Assert.That(Row(result, StorageFileId.Current).Original, Is.Not.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChangeDuringValidationHoldsAllCandidatesWithoutDiscardingObservedOriginal(bool newEntry)
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            byte[] original = Encode(Running(source));
            port.Put(StorageFileId.Current, original);
            var result = Reader(port).Observe(operation, source, true, (file, state, parsed) =>
            {
                port.Put(newEntry ? Temporary : StorageFileId.Current, new byte[] { 1, 2, 3 });
                return FeatureValidationResult<Evidence>.Success(new Evidence(source));
            });

            Assert.That(result.IsStable, Is.False);
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(result.Files.All(row => row.Candidate == null), Is.True);
            CollectionAssert.AreEqual(original, Row(result, StorageFileId.Current).Read.CopyBytes());
        }

        [Test]
        public void FinalConfirmationRejectsAFileChangeAfterStableObservation()
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            port.Put(StorageFileId.Current, Encode(Running(source)));
            var observer = Reader(port);
            var observed = observer.Observe(operation, source, true, Resolve(source));
            Assert.That(observed.IsStable, Is.True);

            port.Put(StorageFileId.Current, new byte[] { 9 });
            var error = observer.Confirm(observed);

            Assert.That(error.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(port.Releases, Is.EqualTo(2));
        }

        [Test]
        public void ConfirmationUsesRemainingIoBudgetAndEvidenceCannotBeAssumed()
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            byte[] bytes = Encode(Running(source));
            port.Put(StorageFileId.Current, bytes);
            var observer = Reader(port);
            var observed = observer.Observe(operation, source, true, Resolve(source));
            Assert.That(observed.IsStable, Is.True);
            var budget = operation.Budget;
            Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
            Assert.That(observer.Confirm(observed).Code, Is.EqualTo("SaveIoBudgetExceeded"));

            var otherOperation = Operation();
            var unknown = new PortDouble(otherOperation) { HasUnclassifiedEntries = true };
            unknown.Put(StorageFileId.Current, bytes);
            var held = Reader(unknown).Observe(otherOperation, source, true, Resolve(source));
            Assert.That(held.Diagnostic.Code, Is.EqualTo("StorageUnclassifiedEntries"));
            Assert.That(Row(held, StorageFileId.Current).Candidate, Is.Null);
        }

        [Test]
        public void AccessGateRunsBeforeTakingALease()
        {
            var source = Source();
            var operation = Operation();
            var port = new PortDouble(operation);
            var result = Reader(port).Observe(operation, source, false, Resolve(source));

            Assert.That(result.Diagnostic.Code, Is.EqualTo("MissingFeatureHandler"));
            Assert.That(port.Acquisitions, Is.Zero);
            Assert.That(port.Reads, Is.Zero);
        }

        private static byte[] Encode(ProgressSaveEnvelope envelope) => GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));

        private static byte[] Replace(byte[] bytes, string from, string to)
        {
            string text = Encoding.UTF8.GetString(bytes);
            Assert.That(text, Does.Contain(from));
            return Encoding.UTF8.GetBytes(text.Replace(from, to));
        }

        private static StorageOperation Operation()
        {
            return new StorageOperation(GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001")), Guid.NewGuid());
        }

        private static ProgressSaveStorageObserver Reader(IStoragePort port) => new ProgressSaveStorageObserver(port, new ProgressSaveDocumentWriter());

        private static Func<StorageFileId, StorageFileState, ProgressSaveEnvelope, FeatureValidationResult<Evidence>> Resolve(ProgressSaveSource source)
        {
            return (file, state, parsed) => FeatureValidationResult<Evidence>.Success(new Evidence(source));
        }

        private static ObservedFile Row(Observation observation, StorageFileId file) => observation.Files.Single(row => row.File.Equals(file));

        internal sealed class PortDouble : IStoragePort, IProgressSavePublicationEvidence, IProgressSaveRepairCapabilities
        {
            private StorageOperation _operation;
            private readonly Dictionary<StorageFileId, StorageFileRead> _files = new Dictionary<StorageFileId, StorageFileRead>();
            private readonly Dictionary<string, StorageFileRead> _history = new Dictionary<string, StorageFileRead>();
            private StorageLease _lease;
            private string _stagedVersion;
            internal string Fault;
            internal FeatureDiagnostic LeaseFailure;
            internal bool HasUnclassifiedEntries;
            internal List<StoragePublicationEvidence> PublicationEvidence { get; } = new List<StoragePublicationEvidence>();
            internal int Acquisitions;
            internal int Reads;
            internal int Releases;
            internal int CapabilityChecks;
            internal Func<ProgressSaveKey, StorageGuarantees> CapabilitiesOverride;
            internal Func<ProgressSaveKey, bool, StorageGuarantees> RepairCapabilitiesOverride;
            internal StorageGuarantees Capabilities = StorageGuarantees.CooperativeLease;
            internal Func<StorageFileId, FeatureValidationResult<StorageFileRead>> ReadOverride;
            internal Func<StoragePublicationEvidence, StorageFileRead> ReadHistoryOverride;
            internal Func<StorageLease, byte[], StorageMutationResult> StageTemporary;
            internal Func<StorageLease, byte[], StorageMutationResult> StageQuarantine;
            internal Func<StorageLease, StoragePublishRequest, StorageMutationResult> PublishOverride;
            internal Func<StorageLease, StorageFileState, StorageMutationResult> CleanupOverride;
            internal int CleanupCalls;
            internal bool AcceptFreshOperation;
            internal StorageOperation Operation => _operation;

            internal PortDouble(StorageOperation operation) { _operation = operation; }

            internal void Put(StorageFileId file, byte[] bytes)
            {
                using (var hash = SHA256.Create())
                {
                    _files[file] = StorageFileRead.Present(bytes, Convert.ToBase64String(hash.ComputeHash(bytes)));
                }
            }

            internal StorageFileRead Stored(StorageFileId file)
            {
                return _files.TryGetValue(file, out var read) ? read : StorageFileRead.Absent;
            }

            internal void Remove(StorageFileId file) => _files.Remove(file);

            internal void UseOperation(StorageOperation operation)
            {
                Assert.That(_lease, Is.Null);
                _operation = operation;
            }

            public StorageGuarantees GetCapabilities(ProgressSaveKey owner)
            {
                CapabilityChecks++;
                return CapabilitiesOverride == null ? Capabilities : CapabilitiesOverride(owner);
            }

            public StorageGuarantees GetRepairCapabilities(ProgressSaveKey owner, bool hasCurrent) =>
                RepairCapabilitiesOverride == null ? GetCapabilities(owner) : RepairCapabilitiesOverride(owner, hasCurrent);

            public FeatureValidationResult<StorageDirectoryContents> Observe(StorageOperation operation)
            {
                AssertActive(operation);
                return Fault == "directory" ? Failure<StorageDirectoryContents>("StorageObservationFailed")
                    : FeatureValidationResult<StorageDirectoryContents>.Success(
                        new StorageDirectoryContents(_files.Keys, HasUnclassifiedEntries, PublicationEvidence));
            }

            public FeatureValidationResult<StorageFileRead> Read(StorageOperation operation, StorageFileId file)
            {
                AssertActive(operation);
                Reads++;
                if (Fault == "read" && file.Equals(StorageFileId.Current))
                {
                    return Failure<StorageFileRead>("StorageReadFailed");
                }

                var overridden = ReadOverride == null ? null : ReadOverride(file);
                if (overridden != null && !overridden.IsValid)
                {
                    return overridden;
                }

                var read = overridden == null ? Stored(file) : overridden.Value;
                var error = operation.Budget.RecordTransfer(read.Length);
                return error == null ? FeatureValidationResult<StorageFileRead>.Success(read) : FeatureValidationResult<StorageFileRead>.Failure(error);
            }

            public FeatureValidationResult<StorageLease> AcquireLease(StorageOperation operation)
            {
                if (AcceptFreshOperation && _lease == null)
                {
                    Assert.That(_operation.Owner.CheckOwner(operation.Owner), Is.Null);
                    _operation = operation;
                }
                Assert.That(operation, Is.SameAs(_operation));
                Acquisitions++;
                if (LeaseFailure != null)
                {
                    return FeatureValidationResult<StorageLease>.Failure(LeaseFailure);
                }

                if (Fault == "lease" || _lease != null)
                {
                    return Failure<StorageLease>("StorageLeaseUnavailable");
                }

                _lease = new Lease(operation);
                return FeatureValidationResult<StorageLease>.Success(_lease);
            }

            public StorageMutationResult ReleaseLease(StorageLease lease)
            {
                if (_lease == null || !ReferenceEquals(lease, _lease))
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageLeaseNotOwned", "storage.lease"));
                }

                Releases++;
                _lease = null;
                _stagedVersion = null;
                return Fault == "release" ? StorageMutationResult.OutcomeUnknown(new FeatureDiagnostic("StorageLeaseReleaseFailed", "storage.lease"))
                    : StorageMutationResult.Applied();
            }

            public StorageMutationResult CreateTemporary(StorageLease lease, byte[] bytes)
            {
                AssertActive(lease.Operation);
                Assert.That(lease, Is.SameAs(_lease));
                var result = StageTemporary == null ? throw new NotSupportedException() : StageTemporary(lease, bytes);
                if (result.Status == StorageMutationStatus.Applied)
                {
                    using (var hash = SHA256.Create())
                    {
                        _stagedVersion = Convert.ToBase64String(hash.ComputeHash(bytes));
                    }
                }

                return result;
            }
            public FeatureDiagnostic CheckTemporaryOwnership(StorageLease lease, StorageFileState expected)
            {
                var diagnostic = CheckLease(lease);
                if (diagnostic != null)
                {
                    return diagnostic;
                }

                return Fault == "ownership" || expected == null || !expected.Exists || _stagedVersion != expected.Version
                    ? new FeatureDiagnostic("StorageTemporaryOwnershipUnverified", "storage.temporary") : null;
            }

            public FeatureDiagnostic CheckLease(StorageLease lease)
            {
                return _lease != null && ReferenceEquals(lease, _lease) && Fault != "lease-check"
                    ? null : new FeatureDiagnostic("StorageLeaseNotOwned", "storage.lease");
            }

            public StorageMutationResult CreateQuarantine(StorageLease lease, byte[] bytes)
            {
                AssertActive(lease.Operation);
                Assert.That(lease, Is.SameAs(_lease));
                return StageQuarantine == null ? throw new NotSupportedException() : StageQuarantine(lease, bytes);
            }
            public StorageMutationResult Publish(StorageLease lease, StoragePublishRequest request)
            {
                AssertActive(lease.Operation);
                Assert.That(lease, Is.SameAs(_lease));
                var staged = Stored(StorageFileId.Temporary(lease.Operation.OperationId));
                try
                {
                    return PublishOverride == null ? throw new NotSupportedException() : PublishOverride(lease, request);
                }
                finally
                {
                    // Also model a retained record when the caller loses the response after rotation.
                    if (request.RetainHistoryEvidence && staged.State.Version == request.Temporary.Version
                        && Stored(StorageFileId.Current).State.Version == staged.State.Version)
                    {
                        PublicationEvidence.RemoveAll(row => row.Candidate.Version != request.Current.Version
                            && row.Candidate.Version != request.PreviousNormal.Version);
                        PublicationEvidence.Add(new StoragePublicationEvidence(request.Temporary, request.Current, request.PreviousNormal));
                        _history[staged.State.Version] = staged;
                    }
                }
            }

            public FeatureValidationResult<StorageFileRead> ReadPublicationEvidence(StorageOperation operation, StoragePublicationEvidence evidence)
            {
                AssertActive(operation);
                var read = ReadHistoryOverride == null
                    ? (_history.TryGetValue(evidence.Candidate.Version, out var stored) ? stored : StorageFileRead.Absent)
                    : ReadHistoryOverride(evidence);
                var error = operation.Budget.RecordTransfer(read.Length);
                return error == null ? FeatureValidationResult<StorageFileRead>.Success(read) : FeatureValidationResult<StorageFileRead>.Failure(error);
            }
            public StorageMutationResult RemoveTemporary(StorageLease lease, StorageFileState expected)
            {
                CleanupCalls++;
                if (CleanupOverride != null)
                {
                    return CleanupOverride(lease, expected);
                }

                var diagnostic = CheckTemporaryOwnership(lease, expected);
                if (diagnostic != null)
                {
                    return StorageMutationResult.NotApplied(diagnostic);
                }

                var file = StorageFileId.Temporary(lease.Operation.OperationId);
                if (Stored(file).State.Version != expected.Version)
                {
                    return StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageVersionChanged", "storage.temporary"));
                }

                Remove(file);
                _stagedVersion = null;
                return StorageMutationResult.Applied();
            }

            private void AssertActive(StorageOperation operation)
            {
                Assert.That(operation, Is.SameAs(_operation));
                Assert.That(_lease, Is.Not.Null);
            }

            private static FeatureValidationResult<T> Failure<T>(string code) where T : class
            {
                return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, "storage"));
            }

            private sealed class Lease : StorageLease
            {
                internal Lease(StorageOperation operation) : base(operation) { }
            }
        }
    }
}
