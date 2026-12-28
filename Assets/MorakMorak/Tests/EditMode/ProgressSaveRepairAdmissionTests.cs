using System;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.ProgressSaveRecoveryTests;
using Fixture = MorakMorak.Tests.EditMode.ProgressSaveRepairTests.Fixture;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveRepairAdmissionTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void Prepare_BindsTheSelectedBytesAndExpectedFileStatesToTheNewWriteLease(bool damaged)
        {
            var test = new Fixture(damaged);
            var port = test.Test.Port;
            var backup = port.Stored(StorageFileId.PreviousNormal);

            var result = test.Prepare(test.Selection, test.OriginalState);

            Assert.That(result.Diagnostic, Is.Null);
            var prepared = result.Candidate;
            try
            {
                Assert.That(prepared.Lease.Operation, Is.SameAs(test.RepairOperation));
                Assert.That(prepared.Publication.Operation, Is.SameAs(test.RepairOperation));
                Assert.That(prepared.Lease.Operation.OperationId, Is.Not.EqualTo(test.Selection.Observation.Operation.OperationId));
                Assert.That(prepared.Publication.Current.Version, Is.EqualTo(test.OriginalState.Version));
                Assert.That(prepared.Publication.PreviousNormal.Version, Is.EqualTo(backup.State.Version));
                Assert.That(prepared.Publication.Temporary.Version, Is.EqualTo(backup.State.Version));
                Assert.That(prepared.Publication.RequiredPublicationGuarantee, Is.EqualTo(damaged
                    ? StorageGuarantees.AtomicRepairPreservingBackup : StorageGuarantees.AtomicCreate));
                Assert.That(prepared.Candidate, Is.SameAs(test.Selection.Candidate));
                CollectionAssert.AreEqual(test.BackupBytes, prepared.CopyBytes());
                Assert.That(test.QuarantineWrites, Is.Zero);
                Assert.That(test.PublishCalls, Is.Zero);
                Assert.That(port.Stored(test.Temporary).State.Exists, Is.False);
            }
            finally
            {
                port.ReleaseLease(prepared.Lease);
            }
        }

        [TestCase("restore-operation", "StorageRepairRequiresNewOperation")]
        [TestCase("copied-restore-id", "StorageRepairRequiresNewOperation")]
        [TestCase("different-owner", "SaveOwnerMismatch")]
        [TestCase("different-generation", "StorageWriteIntentMismatch")]
        [TestCase("inactive-write", "StorageWriteTicketInactive")]
        [TestCase("missing-create", "StorageCapabilityUnavailable")]
        public void Prepare_RejectsMismatchedSelectionOrWriteOperationBeforeAcquiringLease(string fault, string code)
        {
            var test = new Fixture(damaged: false);
            var port = test.Test.Port;
            var source = test.Selection.Observation.Operation;
            var operation = test.RepairOperation;
            var candidate = test.Selection.Candidate;
            switch (fault)
            {
                case "restore-operation": operation = source; break;
                case "copied-restore-id": operation = new StorageOperation(source.Owner, source.OperationId); break;
                case "different-owner":
                    var other = GameplayModelTestData.Valid(ProgressSaveKey.Create(source.Owner.GameId, "slot-0002"));
                    operation = new StorageOperation(other, Guid.NewGuid());
                    break;
                case "different-generation": candidate = Successor(candidate, '4'); break;
                case "missing-create": port.Capabilities &= ~StorageGuarantees.AtomicCreate; break;
            }
            int acquisitions = port.Acquisitions;
            var backup = port.Stored(StorageFileId.PreviousNormal);

            var result = test.Prepare(test.Selection, test.OriginalState, operation: operation, candidate: candidate,
                active: ticket => fault != "inactive-write" && ReferenceEquals(ticket, operation));

            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(port.Acquisitions, Is.EqualTo(acquisitions));
            Assert.That(port.Stored(StorageFileId.Current).State.Exists, Is.False);
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(test.QuarantineWrites, Is.Zero);
            Assert.That(test.PublishCalls, Is.Zero);
        }

        [Test]
        public void Prepare_WhenCurrentAppearsAfterSelection_ReleasesTheNewLeaseWithoutChangingFiles()
        {
            var test = new Fixture(damaged: false);
            var port = test.Test.Port;
            port.Put(StorageFileId.Current, new byte[] { 42 });
            var appeared = port.Stored(StorageFileId.Current);
            var backup = port.Stored(StorageFileId.PreviousNormal);
            int releases = port.Releases;

            var result = test.Prepare(test.Selection, test.OriginalState);

            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(port.Releases, Is.EqualTo(releases + 1));
            Assert.That(port.Stored(StorageFileId.Current), Is.SameAs(appeared));
            Assert.That(port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.False);
            Assert.That(test.QuarantineWrites, Is.Zero);
            Assert.That(test.PublishCalls, Is.Zero);
        }
    }
}
