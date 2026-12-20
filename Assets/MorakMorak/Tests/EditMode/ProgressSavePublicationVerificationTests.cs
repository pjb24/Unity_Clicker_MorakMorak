using System;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.ProgressSavePublicationDispatchTests;
using static MorakMorak.Tests.EditMode.ProgressSaveWriteStagingTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;
using Status = MorakMorak.Application.ProgressSaveWritePreparation.PublicationStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePublicationVerificationTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;

        [TestCase("create")]
        [TestCase("rotate-first")]
        [TestCase("rotate-verbatim")]
        public void CompleteReadbackConfirmsOriginalTicketEvenAfterSessionStopsOwningIt(string kind)
        {
            bool rotate = kind != "create";
            var test = new Fixture(rotate, nonCanonicalCurrent: kind == "rotate-verbatim", keepPrevious: kind != "rotate-first");
            var original = test.Test.Port.Stored(Current);
            var publication = PublishApplied(test);
            test.TicketActive = false;
            var result = test.Writer.VerifyPublication(publication);

            try
            {
                Assert.That(result.Status, Is.EqualTo(Status.WriteConfirmed));
                Assert.That(result.Publication, Is.SameAs(publication));
                Assert.That(result.Publication.Request.Lease.Operation, Is.SameAs(test.Test.Operation));
                Assert.That(result.Diagnostic, Is.Null);
                Assert.That(result.VerifiedCurrent, Is.Not.Null);
                Assert.That(test.Codec.Reads, Is.EqualTo(2));
                CollectionAssert.AreEqual(test.Prepared.CopyBytes(), result.Current.Value.CopyBytes());
                Assert.That(result.Current.Value.State.Version, Is.EqualTo(test.Prepared.Publication.Temporary.Version));
                Assert.That(result.Previous.Value.State.Exists, Is.EqualTo(rotate));
                Assert.That(result.Directory.Value.Files.Count, Is.EqualTo(rotate ? 2 : 1));
                if (rotate)
                {
                    Assert.That(result.Previous.Value.State.Version, Is.EqualTo(original.State.Version));
                    CollectionAssert.AreEqual(original.CopyBytes(), result.Previous.Value.CopyBytes());
                }

                Assert.That(test.Writer.VerifyPublication(publication).Diagnostic.Code, Is.EqualTo("StoragePublicationVerificationAlreadyAttempted"));
                Assert.That(test.Test.Port.Releases, Is.EqualTo(2));
                Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            }
            finally
            {
                test.Test.Port.ReleaseLease(publication.Request.Lease);
            }
        }

        [TestCase("current-changed", "StoragePublishedCurrentMismatch")]
        [TestCase("current-missing", "StoragePublishedCurrentMismatch")]
        [TestCase("current-owner", "SaveOwnerMismatch")]
        [TestCase("current-domain", "InconsistentGameTime")]
        [TestCase("current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase("backup-missing", "StoragePublishedBackupMismatch")]
        [TestCase("backup-changed", "StoragePublishedBackupMismatch")]
        [TestCase("backup-bytes", "StoragePublishedBackupMismatch")]
        [TestCase("unexpected-backup", "StoragePublishedBackupMismatch")]
        [TestCase("temporary-remains", "StoragePublishedDirectoryMismatch")]
        [TestCase("directory", "StorageObservationFailed")]
        [TestCase("read", "StorageReadFailed")]
        [TestCase("response-lost", "StoragePublicationReadbackFailed")]
        [TestCase("lease-late", "StorageLeaseNotOwned")]
        [TestCase("budget", "SaveIoBudgetExceeded")]
        public void IncompleteReadbackRetainsObservationsAndFencesFurtherWrites(string fault, string code)
        {
            var test = new Fixture(fault != "unexpected-backup");
            var publication = PublishApplied(test);
            ConfigureFault(test, fault);
            var current = test.Test.Port.Stored(Current);
            var backup = test.Test.Port.Stored(Backup);
            var residual = test.Test.Port.Stored(test.Temporary);

            var result = test.Writer.VerifyPublication(publication);

            Assert.That(result.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Publication, Is.SameAs(publication));
            Assert.That(result.Current, Is.Not.Null);
            Assert.That(result.Previous, Is.Not.Null);
            Assert.That(result.Directory, Is.Not.Null);
            if (fault.StartsWith("backup-", StringComparison.Ordinal) || fault == "unexpected-backup" || fault == "response-lost")
            {
                Assert.That(result.VerifiedCurrent, Is.Not.Null);
                Assert.That(result.Current.Value, Is.SameAs(current));
            }

            Assert.That(test.Test.Port.Stored(Current), Is.SameAs(current));
            Assert.That(test.Test.Port.Stored(Backup), Is.SameAs(backup));
            Assert.That(test.Test.Port.Stored(test.Temporary), Is.SameAs(residual));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
        }

        [TestCase(StorageMutationStatus.NotApplied, Status.NotApplied)]
        [TestCase(StorageMutationStatus.OutcomeUnknown, Status.OutcomeUnknown)]
        public void W5WithoutObservedCompletionCannotBeConfirmedByW6(StorageMutationStatus dispatchStatus, Status expected)
        {
            var test = new Fixture();
            var ready = Ready(test);
            var diagnostic = new FeatureDiagnostic("InjectedPublicationFailure", "storage.publish");
            test.Test.Port.PublishOverride = (_, _) => dispatchStatus == StorageMutationStatus.NotApplied
                ? StorageMutationResult.NotApplied(diagnostic) : StorageMutationResult.OutcomeUnknown(diagnostic);
            var publication = test.Writer.Publish(ready);
            int reads = test.Test.Port.Reads;

            var result = test.Writer.VerifyPublication(publication);

            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(result.Diagnostic, Is.SameAs(diagnostic));
            Assert.That(result.Current, Is.Null);
            Assert.That(test.Test.Port.Reads, Is.EqualTo(reads));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
        }

        [Test]
        public void RejectsReadbackWithoutTheOriginalLease()
        {
            var test = new Fixture();
            var publication = PublishApplied(test);
            test.Test.Port.ReleaseLease(publication.Request.Lease);
            int reads = test.Test.Port.Reads;

            var result = test.Writer.VerifyPublication(publication);

            Assert.That(result.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(result.Diagnostic.Code, Is.EqualTo("StorageLeaseNotOwned"));
            Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseNotOwned"));
            Assert.That(test.Test.Port.Reads, Is.EqualTo(reads));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
        }

        private static Preparation.PublicationResult PublishApplied(Fixture test)
        {
            var ready = Ready(test);
            test.Test.Port.PublishOverride = (_, request) =>
            {
                if (request.Mode == StoragePublishMode.Rotate)
                {
                    test.Test.Port.Put(Backup, test.Test.Port.Stored(Current).CopyBytes());
                }

                test.Test.Port.Put(Current, test.Test.Port.Stored(test.Temporary).CopyBytes());
                test.Test.Port.Remove(test.Temporary);
                return StorageMutationResult.Applied(request.RequiredPublicationGuarantee);
            };

            var publication = test.Writer.Publish(ready);
            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            return publication;
        }

        private static void ConfigureFault(Fixture test, string fault)
        {
            switch (fault)
            {
                case "current-changed": test.Test.Port.Put(Current, new byte[] { 7 }); break;
                case "current-missing": test.Test.Port.Remove(Current); break;
                case "current-owner": test.Codec.ReadFault = "owner"; break;
                case "current-domain": test.Codec.ReadFault = "cross-validation"; break;
                case "current-bytes": OverrideBytes(test, Current); break;
                case "backup-missing": test.Test.Port.Remove(Backup); break;
                case "backup-changed":
                case "unexpected-backup": test.Test.Port.Put(Backup, new byte[] { 8 }); break;
                case "backup-bytes": OverrideBytes(test, Backup); break;
                case "temporary-remains": test.Test.Port.Put(test.Temporary, test.Prepared.CopyBytes()); break;
                case "directory":
                case "read": test.Test.Port.Fault = fault; break;
                case "response-lost":
                    test.Test.Port.ReadOverride = file =>
                    {
                        if (file.Equals(Backup))
                        {
                            throw new TimeoutException();
                        }

                        return null;
                    };
                    break;
                case "lease-late":
                    test.Test.Port.ReadOverride = _ =>
                    {
                        test.Test.Port.Fault = "lease-check";
                        return null;
                    };
                    break;
                case "budget":
                    var budget = test.Test.Operation.Budget;
                    Assert.That(budget.RecordTransfer(StorageIoBudget.MaximumReadWriteBytes - budget.ReadWriteBytes), Is.Null);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(fault));
            }
        }

        private static void OverrideBytes(Fixture test, StorageFileId changed)
        {
            var actual = test.Test.Port.Stored(changed);
            byte[] bytes = actual.CopyBytes();
            bytes[0] ^= 1;
            var wrong = StorageFileRead.Present(bytes, actual.State.Version);
            test.Test.Port.ReadOverride = file => file.Equals(changed) ? FeatureValidationResult<StorageFileRead>.Success(wrong) : null;
        }
    }
}
