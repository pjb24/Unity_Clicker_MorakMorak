using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class StoragePortContractTests
    {
        private const string OldVersion = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
        private const string NewVersion = "AQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

        [Test]
        public void ObservationDistinguishesAbsenceEmptyFileAndReadFailure()
        {
            var operation = Operation();
            var fake = new PortDouble();
            IStoragePort port = fake;
            var absent = port.Read(operation, StorageFileId.Current);
            Assert.That(absent.IsValid, Is.True);
            Assert.That(absent.Value.State.Exists, Is.False);
            Assert.That(absent.Value.CopyBytes(), Is.Null);

            fake.ReadResult = FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(Array.Empty<byte>(), NewVersion));
            var empty = port.Read(operation, StorageFileId.Current);
            Assert.That(empty.Value.State.Exists, Is.True);
            Assert.That(empty.Value.Length, Is.Zero);
            Assert.That(empty.Value.CopyBytes(), Is.Empty);

            fake.ReadResult = FeatureValidationResult<StorageFileRead>.Failure(new FeatureDiagnostic("StorageReadFailed", "storage.current"));
            var failed = port.Read(operation, StorageFileId.Current);
            Assert.That(failed.IsValid, Is.False);
            Assert.That(failed.Value, Is.Null);
            Assert.That(failed.Error.Code, Is.EqualTo("StorageReadFailed"));
        }

        [Test]
        public void ReadBytesAndDirectoryRolesAreDetachedFromInputs()
        {
            byte[] bytes = { 1, 2 };
            var read = StorageFileRead.Present(bytes, OldVersion);
            bytes[0] = 9;
            read.CopyBytes()[1] = 9;
            CollectionAssert.AreEqual(new byte[] { 1, 2 }, read.CopyBytes());
            Assert.That(read.State.Version, Is.EqualTo(OldVersion));

            var operation = Operation();
            var temporary = StorageFileId.Temporary(operation.OperationId);
            var quarantine = StorageFileId.Quarantine(operation.OperationId);
            var list = new List<StorageFileId> { StorageFileId.Current, StorageFileId.PreviousNormal, temporary, quarantine };
            var observed = new StorageDirectoryContents(list, hasUnclassifiedEntries: true);
            list.Clear();
            Assert.That(observed.Files.Count, Is.EqualTo(4));
            Assert.That(observed.HasUnclassifiedEntries, Is.True);
            Assert.That(temporary, Is.EqualTo(StorageFileId.Temporary(operation.OperationId)));
            Assert.That(temporary, Is.Not.EqualTo(quarantine));
            Assert.Throws<ArgumentException>(() => new StorageDirectoryContents(new[] { temporary, temporary }, false));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not-a-hash")]
        public void PresentStateRequiresCanonicalReadVersion(string version)
        {
            Assert.Throws<ArgumentException>(() => StorageFileState.Present(version));
            Assert.That(StorageFileState.Absent.Version, Is.Null);
        }

        [Test]
        public void LeaseAndCapabilityAreSeparateFromMutationOutcome()
        {
            var operation = Operation();
            var fake = new PortDouble();
            IStoragePort port = fake;
            StorageLease lease = port.AcquireLease(operation).Value;
            Assert.That(lease.Operation, Is.SameAs(operation));
            Assert.That(port.GetCapabilities(operation.Owner), Is.EqualTo(StorageGuarantees.CooperativeLease | StorageGuarantees.AtomicCreate));

            var request = new StoragePublishRequest(StoragePublishMode.Create, StorageFileState.Absent, StorageFileState.Absent,
                StorageFileState.Present(NewVersion));
            var diagnostic = new FeatureDiagnostic("StorageConfirmationLost", "storage.publish");
            fake.MutationResult = StorageMutationResult.OutcomeUnknown(diagnostic);
            var unknown = port.Publish(lease, request);
            Assert.That(unknown.Status, Is.EqualTo(StorageMutationStatus.OutcomeUnknown));
            Assert.That(unknown.Diagnostic, Is.SameAs(diagnostic));
            Assert.That(unknown.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));

            fake.MutationResult = StorageMutationResult.NotApplied(new FeatureDiagnostic("StorageVersionChanged", "storage.current"));
            Assert.That(port.Publish(lease, request).Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            fake.MutationResult = StorageMutationResult.PartiallyApplied(new FeatureDiagnostic("StorageWriteFailed", "storage.temporary"));
            Assert.That(port.CreateTemporary(lease, new byte[] { 1 }).Status, Is.EqualTo(StorageMutationStatus.PartiallyApplied));
            fake.MutationResult = StorageMutationResult.Applied(StorageGuarantees.AtomicCreate);
            var applied = port.Publish(lease, request);
            Assert.That(applied.Status, Is.EqualTo(StorageMutationStatus.Applied));
            Assert.That(applied.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicCreate));
            Assert.That(applied.Diagnostic, Is.Null);
        }

        [Test]
        public void PublicationRequiresKnownPreconditionsAndCorrectGuarantees()
        {
            var absent = StorageFileState.Absent;
            var current = StorageFileState.Present(OldVersion);
            var candidate = StorageFileState.Present(NewVersion);
            var create = new StoragePublishRequest(StoragePublishMode.Create, absent, absent, candidate);
            var rotate = new StoragePublishRequest(StoragePublishMode.Rotate, current, absent, candidate);
            var repair = new StoragePublishRequest(StoragePublishMode.Repair, current, current, candidate, current);
            var repairMissing = new StoragePublishRequest(StoragePublishMode.Repair, absent, current, candidate);

            Assert.That(create.RequiredPublicationGuarantee, Is.EqualTo(StorageGuarantees.AtomicCreate));
            Assert.That(rotate.RequiredPublicationGuarantee, Is.EqualTo(StorageGuarantees.AtomicReplaceWithBackup));
            Assert.That(repair.RequiredPublicationGuarantee, Is.EqualTo(StorageGuarantees.AtomicRepairPreservingBackup));
            Assert.That(repairMissing.RequiredPublicationGuarantee, Is.EqualTo(StorageGuarantees.AtomicCreate));
            Assert.Throws<ArgumentException>(() => new StoragePublishRequest(StoragePublishMode.Create, absent, current, candidate));
            Assert.Throws<ArgumentException>(() => new StoragePublishRequest(StoragePublishMode.Rotate, absent, absent, candidate));
            Assert.Throws<ArgumentException>(() => new StoragePublishRequest(StoragePublishMode.Rotate, current, absent, absent));
            Assert.Throws<ArgumentException>(() => new StoragePublishRequest(StoragePublishMode.Repair, current, current, candidate));
            Assert.Throws<ArgumentException>(() => new StoragePublishRequest(StoragePublishMode.Repair, current, current, candidate, candidate));
        }

        [Test]
        public void OperationSharesInclusiveIoLimitsAndCountsRereads()
        {
            var operation = Operation();
            var budget = operation.Budget;
            for (int index = 0; index < StorageIoBudget.MaximumDirectoryEntries; index++)
            {
                Assert.That(budget.ExamineDirectoryEntry(), Is.Null);
            }

            for (int index = 0; index < StorageIoBudget.MaximumFiles; index++)
            {
                Assert.That(budget.ObserveFile("file-" + index), Is.Null);
            }

            Assert.That(budget.ObserveFile("file-0"), Is.Null);
            Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - 1), Is.Null);
            Assert.That(budget.CheckRemaining(0, 0, 1), Is.Null);
            AssertBudget(budget.CheckRemaining(0, 0, 2), "maxReadWriteBytes");
            Assert.That(budget.ReadWriteBytes, Is.EqualTo(StorageIoBudget.MaximumReadWriteBytes - 1));
            Assert.That(budget.RecordTransfer(1), Is.Null);
            AssertBudget(budget.RecordTransfer(1), "maxReadWriteBytes");
            AssertBudget(budget.ObserveFile("extra"), "maxFilesObserved");
            AssertBudget(budget.ExamineDirectoryEntry(), "maxDirectoryEntriesExamined");
            Assert.That(budget.FilesObserved, Is.EqualTo(StorageIoBudget.MaximumFiles));
            Assert.That(budget.DirectoryEntriesExamined, Is.EqualTo(StorageIoBudget.MaximumDirectoryEntries));
            Assert.That(Operation().Budget.ReadWriteBytes, Is.Zero);
        }

        private static StorageOperation Operation()
        {
            return new StorageOperation(ProgressSaveKey.Create("game-0003", "slot-0001").Value, Guid.NewGuid());
        }

        private static void AssertBudget(FeatureDiagnostic error, string details)
        {
            Assert.That(error.Code, Is.EqualTo("SaveIoBudgetExceeded"));
            Assert.That(error.Details, Is.EqualTo(details));
        }

        private sealed class PortDouble : IStoragePort
        {
            internal FeatureValidationResult<StorageFileRead> ReadResult = FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Absent);
            internal StorageMutationResult MutationResult;

            public StorageGuarantees GetCapabilities(ProgressSaveKey owner) => StorageGuarantees.CooperativeLease | StorageGuarantees.AtomicCreate;
            public FeatureValidationResult<StorageDirectoryContents> Observe(StorageOperation operation) => throw new NotSupportedException();
            public FeatureValidationResult<StorageFileRead> Read(StorageOperation operation, StorageFileId file) => ReadResult;
            public FeatureValidationResult<StorageLease> AcquireLease(StorageOperation operation) => FeatureValidationResult<StorageLease>.Success(new Lease(operation));
            public StorageMutationResult ReleaseLease(StorageLease lease) => throw new NotSupportedException();
            public FeatureDiagnostic CheckLease(StorageLease lease) => throw new NotSupportedException();
            public StorageMutationResult CreateTemporary(StorageLease lease, byte[] bytes) => MutationResult;
            public StorageMutationResult CreateQuarantine(StorageLease lease, byte[] bytes) => throw new NotSupportedException();
            public FeatureDiagnostic CheckTemporaryOwnership(StorageLease lease, StorageFileState expected) => throw new NotSupportedException();
            public StorageMutationResult Publish(StorageLease lease, StoragePublishRequest request) => MutationResult;
            public StorageMutationResult RemoveTemporary(StorageLease lease, StorageFileState expected) => throw new NotSupportedException();

            private sealed class Lease : StorageLease
            {
                internal Lease(StorageOperation operation) : base(operation) { }
            }
        }
    }
}
