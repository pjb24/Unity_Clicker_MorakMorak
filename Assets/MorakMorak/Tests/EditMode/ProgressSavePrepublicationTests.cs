using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSaveWriteStagingTests;
using Preparation = MorakMorak.Application.ProgressSaveWritePreparation;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePrepublicationTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;

        [TestCase(false)]
        [TestCase(true)]
        public void ReconfirmsPinnedVersionsOrAbsenceAndHandsOffLeaseOnce(bool rotate)
        {
            var test = new Fixture(rotate);
            var staged = Stage(test);
            int contextReads = 0;
            var checkedFiles = test.Writer.ConfirmForPublication(staged, operation =>
            {
                Assert.That(operation, Is.SameAs(test.Test.Operation));
                contextReads++;
                return Context(test);
            });

            Assert.That(checkedFiles.Diagnostic, Is.Null);
            Assert.That(checkedFiles.Ready, Is.Not.Null);
            try
            {
                Assert.That(checkedFiles.Ready.Lease, Is.SameAs(test.Prepared.Lease));
                Assert.That(checkedFiles.Ready.Publication, Is.SameAs(test.Prepared.Publication));
                Assert.That(checkedFiles.Ready.Staged, Is.SameAs(staged));
                Assert.That(checkedFiles.Files.Count, Is.EqualTo(3));
                Assert.That(checkedFiles.Files[Current].State.Exists, Is.EqualTo(rotate));
                Assert.That(checkedFiles.Files[Backup].State.Exists, Is.EqualTo(rotate));
                Assert.That(checkedFiles.Files[test.Temporary].State.Version, Is.EqualTo(test.Prepared.Publication.Temporary.Version));
                Assert.That(checkedFiles.Directory.Files.Count, Is.EqualTo(rotate ? 3 : 1));
                Assert.That(contextReads, Is.EqualTo(2));
                Assert.That(test.Codec.Reads, Is.EqualTo(1));
                Assert.That(test.Writer.ConfirmForPublication(staged, _ => Context(test)).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyChecked"));
                Assert.That(test.Test.Port.Releases, Is.EqualTo(2));
                test.AssertOriginalsPreserved();
            }
            finally
            {
                test.Test.Port.ReleaseLease(test.Prepared.Lease);
            }
        }

        [TestCase("current", "StorageVersionChanged", "storage.current")]
        [TestCase("backup", "StorageVersionChanged", "storage.previousNormal")]
        [TestCase("reencoded-current", "StorageVersionChanged", "storage.current")]
        [TestCase("reencoded-backup", "StorageVersionChanged", "storage.previousNormal")]
        [TestCase("temporary", "StorageVersionChanged", "storage.temporary")]
        [TestCase("missing-current", "StorageVersionChanged", "storage.current")]
        [TestCase("missing-backup", "StorageVersionChanged", "storage.previousNormal")]
        [TestCase("missing-temporary", "StorageVersionChanged", "storage.temporary")]
        [TestCase("appeared-current", "StorageVersionChanged", "storage.current")]
        [TestCase("appeared-backup", "StorageVersionChanged", "storage.previousNormal")]
        public void RejectsFileChangesWithoutReplacingExpectedVersions(string fault, string code, string field)
        {
            bool rotate = !fault.StartsWith("appeared-", StringComparison.Ordinal);
            var test = new Fixture(rotate);
            var staged = Stage(test);
            var changed = fault.EndsWith("current", StringComparison.Ordinal) ? Current
                : fault.EndsWith("backup", StringComparison.Ordinal) ? Backup : test.Temporary;
            var pinned = test.Prepared.Publication;
            if (fault.StartsWith("missing-", StringComparison.Ordinal))
            {
                test.Test.Port.Remove(changed);
            }
            else if (fault.StartsWith("reencoded-", StringComparison.Ordinal))
            {
                var existing = test.Test.Port.Stored(changed);
                byte[] sameEnvelope = existing.CopyBytes().Append((byte)' ').ToArray();
                test.Test.Port.Put(changed, sameEnvelope);
                Assert.That(test.Test.Port.Stored(changed).State.Version, Is.Not.EqualTo(existing.State.Version));
            }
            else
            {
                test.Test.Port.Put(changed, new byte[] { 7, 8 });
            }

            var actual = test.Test.Port.Stored(changed);
            var current = test.Test.Port.Stored(Current);
            var backup = test.Test.Port.Stored(Backup);
            var temporary = test.Test.Port.Stored(test.Temporary);
            var result = test.Writer.ConfirmForPublication(staged, _ => Context(test));

            AssertFailure(test, result, code);
            Assert.That(result.Diagnostic.Field, Is.EqualTo(field));
            Assert.That(result.Files[changed], Is.SameAs(actual));
            Assert.That(test.Test.Port.Stored(Current), Is.SameAs(current));
            Assert.That(test.Test.Port.Stored(Backup), Is.SameAs(backup));
            Assert.That(test.Test.Port.Stored(test.Temporary), Is.SameAs(temporary));
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
            Assert.That(test.Prepared.Publication, Is.SameAs(pinned));
            Assert.That(test.Writes, Is.EqualTo(1));
        }

        [TestCase("lease", "StorageLeaseNotOwned")]
        [TestCase("ownership", "StorageTemporaryOwnershipUnverified")]
        [TestCase("read", "StorageReadFailed")]
        [TestCase("directory", "StorageObservationFailed")]
        [TestCase("evidence", "StorageObservationChanged")]
        [TestCase("unclassified", "StorageObservationChanged")]
        [TestCase("bytes", "StorageTemporaryVersionMismatch")]
        public void CannotIssueHandoffWithoutActiveOwnershipAndMatchingFileEvidence(string fault, string code)
        {
            var test = new Fixture();
            var staged = Stage(test);
            test.Test.Port.Fault = fault;
            if (fault == "lease")
            {
                Assert.That(test.Test.Port.ReleaseLease(test.Prepared.Lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
            }
            else if (fault == "evidence")
            {
                test.Test.Port.Put(StorageFileId.Quarantine(Guid.NewGuid()), new byte[] { 7 });
            }
            else if (fault == "unclassified")
            {
                test.Test.Port.HasUnclassifiedEntries = true;
            }
            else if (fault == "bytes")
            {
                byte[] bytes = test.Prepared.CopyBytes();
                bytes[0] ^= 1;
                test.Test.Port.ReadOverride = file => file.Equals(test.Temporary)
                    ? FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(bytes, test.Prepared.Publication.Temporary.Version)) : null;
            }

            var result = test.Writer.ConfirmForPublication(staged, _ => Context(test));

            AssertFailure(test, result, code);
            if (fault == "lease")
            {
                Assert.That(result.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseNotOwned"));
            }

            CollectionAssert.AreEqual(test.Prepared.CopyBytes(), test.Test.Port.Stored(test.Temporary).CopyBytes());
            test.AssertOriginalsPreserved();
        }

        [TestCase("session", false, "StorageWriteSessionChanged")]
        [TestCase("session", true, "StorageWriteSessionChanged")]
        [TestCase("missing-session", false, "StorageWriteSessionChanged")]
        [TestCase("owner", false, "SaveOwnerMismatch")]
        [TestCase("ticket", false, "StorageWriteTicketInactive")]
        [TestCase("ticket", true, "StorageWriteTicketInactive")]
        [TestCase("target", false, "StorageRecoveryTargetChanged")]
        [TestCase("service", false, "MissingFeatureHandler")]
        [TestCase("unresolved", true, "StorageRecoveryEvidenceHeld")]
        [TestCase("unknown", false, "OutcomeUnknown")]
        public void RejectsChangedWriteContextBeforeHandoff(string fault, bool afterRead, string code)
        {
            var test = new Fixture();
            var staged = Stage(test);
            int contextReads = 0;
            var result = test.Writer.ConfirmForPublication(staged, _ =>
            {
                contextReads++;
                if (afterRead && contextReads == 1)
                {
                    return Context(test);
                }

                test.TicketActive = fault != "ticket";
                return fault == "missing-session" ? null : ChangedContext(test, fault);
            });

            AssertFailure(test, result, code);
            Assert.That(result.Files.Count, Is.EqualTo(afterRead ? 3 : 0));
            Assert.That(contextReads, Is.EqualTo(afterRead ? 2 : 1));
            test.AssertOriginalsPreserved();
            CollectionAssert.AreEqual(test.Prepared.CopyBytes(), test.Test.Port.Stored(test.Temporary).CopyBytes());
            Assert.That(test.Test.Port.CleanupCalls, Is.Zero);
        }

        private static Preparation.WriteContext ChangedContext(Fixture test, string fault)
        {
            var owner = fault == "owner" ? GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0002")) : test.Test.Operation.Owner;
            var target = fault == "target" ? ProgressSaveGameplayValidationTests.Source(revision: 2) : test.Test.Source;
            var evidence = fault == "unresolved" ? EvidenceState.UnresolvedEvidence
                : fault == "unknown" ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.Clear;
            return new Preparation.WriteContext(fault == "session" ? new object() : test.Test, owner, target, fault != "service", evidence);
        }

        private static Preparation.WriteContext Context(Fixture test)
        {
            return new Preparation.WriteContext(test.Test, test.Test.Operation.Owner, test.Test.Source, true, EvidenceState.Clear);
        }

        private static Preparation.Staged Stage(Fixture test)
        {
            var result = test.Writer.Stage(test.Prepared);
            Assert.That(result.Diagnostic, Is.Null);
            Assert.That(result.Verified, Is.Not.Null);
            return result.Verified;
        }

        private static void AssertFailure(Fixture test, Preparation.PrepublicationResult result, string code)
        {
            Assert.That(result.Ready, Is.Null);
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(test.Test.Port.Releases, Is.EqualTo(3));
        }
    }
}
