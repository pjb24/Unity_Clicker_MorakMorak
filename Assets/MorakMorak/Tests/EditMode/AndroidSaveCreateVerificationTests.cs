using System;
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
    public sealed class AndroidSaveCreateVerificationTests
    {
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void VerifyAndFinalize_BothCreateMethods_ConfirmFilesBeforeRecordingLeaseRelease(bool useLink, bool releaseFails)
        {
            var test = new Fixture(rotate: false);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = !useLink };
            var publication = PublishThroughAndroid(test, native);
            var port = test.Test.Port;

            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            Assert.That(publication.PortResult.ObservedGuarantees, Is.EqualTo(StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync));
            var verification = test.Writer.VerifyPublication(publication);
            Assert.That(verification.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(port.Releases, Is.EqualTo(2));
            CollectionAssert.AreEqual(test.Prepared.CopyBytes(), verification.Current.Value.CopyBytes());
            Assert.That(verification.Current.Value.State.Version, Is.EqualTo(test.Prepared.Publication.Temporary.Version));
            Assert.That(verification.Directory.Value.Files, Is.EquivalentTo(new[] { StorageFileId.Current }));
            Assert.That(native.SlotChanges, Is.EqualTo(useLink ? new[] { "link", "unlink" } : new[] { "rename-no-replace" }));

            port.Fault = releaseFails ? "release" : null;
            var final = test.Writer.FinalizePublication(verification);

            Assert.That(final.Status, Is.EqualTo(Status.WriteConfirmed));
            Assert.That(final.Diagnostic, Is.Null);
            Assert.That(final.EvidenceState, Is.EqualTo(releaseFails ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear));
            if (releaseFails)
            {
                Assert.That(final.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            }
            else
            {
                Assert.That(final.ReleaseDiagnostic, Is.Null);
            }

            Assert.That(test.Writer.FinalizePublication(verification), Is.SameAs(final));
            Assert.That(port.Releases, Is.EqualTo(3));
            Assert.That(port.CleanupCalls, Is.Zero);
        }

        [TestCase("backup", "StoragePublishedDirectoryMismatch")]
        [TestCase("temporary", "StoragePublishedDirectoryMismatch")]
        [TestCase("quarantine", "StoragePublishedDirectoryMismatch")]
        [TestCase("history", "StoragePublishedDirectoryMismatch")]
        [TestCase("current-version", "StoragePublishedCurrentMismatch")]
        [TestCase("current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase("lease", "StorageLeaseNotOwned")]
        public void Verify_CreateChangesDuringReadback_LeaveOutcomeUnknownAndKeepTheFiles(string fault, string code)
        {
            var test = new Fixture(rotate: false);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble { HasRenameNoReplace = false };
            var publication = PublishThroughAndroid(test, native);
            Assert.That(publication.Status, Is.EqualTo(Status.AwaitingVerification));
            var port = test.Test.Port;
            int currentReads = 0;
            var quarantine = StorageFileId.Quarantine(test.Test.Operation.OperationId);
            port.ReadOverride = file =>
            {
                if (!file.Equals(StorageFileId.Current) || ++currentReads != 2)
                {
                    return null;
                }

                var original = port.Stored(StorageFileId.Current);
                switch (fault)
                {
                    case "backup":
                        port.Put(StorageFileId.PreviousNormal, new byte[] { 5 });
                        break;
                    case "temporary":
                        port.Put(test.Temporary, test.Prepared.CopyBytes());
                        break;
                    case "quarantine":
                        port.Put(quarantine, test.Prepared.CopyBytes());
                        break;
                    case "history":
                        port.PublicationEvidence.Add(new StoragePublicationEvidence(original.State, original.State, StorageFileState.Absent));
                        break;
                    case "current-version":
                        port.Put(StorageFileId.Current, new byte[] { 7 });
                        break;
                    case "current-bytes":
                        return FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(new byte[] { 7 }, original.State.Version));
                    case "lease":
                        port.Fault = "lease-check";
                        break;
                }
                return null;
            };

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(currentReads, Is.EqualTo(2));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.EqualTo(fault == "backup"));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(fault == "temporary"));
            Assert.That(port.Stored(quarantine).State.Exists, Is.EqualTo(fault == "quarantine"));
            Assert.That(port.PublicationEvidence.Count, Is.EqualTo(fault == "history" ? 1 : 0));
            Assert.That(port.CleanupCalls, Is.Zero);
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
        }

        [TestCase("rename-response-lost", true, false)]
        [TestCase("hard-link-unlink-failed", true, true)]
        [TestCase("hard-link-response-lost-before-change", false, true)]
        public void Verify_CreateMutationOutcomeUnknown_DoesNotReadBackAsSuccessOrCleanUp(string fault, bool current, bool temporary)
        {
            var test = new Fixture(rotate: false);
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble
            {
                HasRenameNoReplace = fault == "rename-response-lost",
                LoseSlotChangeResult = fault == "rename-response-lost",
                SlotUnlinkError = fault == "hard-link-unlink-failed" ? AndroidSaveErrno.Io : 0,
                SlotRenameError = fault == "hard-link-response-lost-before-change" ? AndroidSaveErrno.Io : 0
            };
            var publication = PublishThroughAndroid(test, native);
            var port = test.Test.Port;
            int reads = port.Reads;

            var final = test.Writer.FinalizePublication(test.Writer.VerifyPublication(publication));

            Assert.That(publication.PortResult.Status, Is.EqualTo(StorageMutationStatus.OutcomeUnknown));
            Assert.That(final.Status, Is.EqualTo(Status.OutcomeUnknown));
            Assert.That(final.EvidenceState, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(final.Verification.Current, Is.Null);
            Assert.That(port.Reads, Is.EqualTo(reads));
            Assert.That(port.Stored(StorageFileId.Current).State.Exists, Is.EqualTo(current));
            Assert.That(port.Stored(test.Temporary).State.Exists, Is.EqualTo(temporary));
            Assert.That(test.Writer.Publish(publication.Request).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            Assert.That(FollowUp(test).Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(port.CleanupCalls, Is.Zero);

            if (temporary)
            {
                var operation = new StorageOperation(test.Test.Operation.Owner, Guid.NewGuid());
                port.UseOperation(operation);
                var observer = new ProgressSaveStorageObserver(port, new ProgressSaveDocumentWriter());
                var observed = observer.Observe(operation, test.Test.Source, true, (_, _, _) =>
                    FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                        new ProgressSaveStorageObserver.Evidence(test.Test.Source, test.Prepared.Candidate)));
                var reconciled = test.Writer.ReconcilePublication(final, observed, test.Test.Source, true);
                Assert.That(reconciled.Recovery.Status, Is.EqualTo(Decision.Held));
                Assert.That(reconciled.Status, Is.EqualTo(Status.OutcomeUnknown));
                Assert.That(port.Stored(test.Temporary).State.Exists, Is.True);
                Assert.That(port.CleanupCalls, Is.Zero);
            }
        }

        private static Preparation.PublicationResult PublishThroughAndroid(Fixture test, AndroidProgressSavePublicationTests.FileOperationsDouble native)
        {
            var ready = Ready(test);
            var template = AndroidProgressSavePublicationTests.Context();
            var adapter = new AndroidProgressSavePublication(native);
            var port = test.Test.Port;
            port.PublishOverride = (lease, request) =>
            {
                var context = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory, lease.Operation, request,
                    template.CurrentName, template.PreviousNormalName, template.TemporaryName, quarantineName: null,
                    confirmationEntries: 8, checkBeforeMutation: () => port.CheckLease(lease));
                var result = adapter.Publish(context);
                if (native.HasFile(context.CurrentName))
                {
                    port.Put(StorageFileId.Current, port.Stored(test.Temporary).CopyBytes());
                }
                if (!native.HasFile(context.TemporaryName))
                {
                    port.Remove(test.Temporary);
                }
                return result;
            };

            return test.Writer.Publish(ready);
        }
    }
}
