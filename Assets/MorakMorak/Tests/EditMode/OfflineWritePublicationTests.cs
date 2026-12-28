using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineWritePublicationTests
    {
        [Test]
        public void ConfirmedRotationHandsTheReceiptAndActiveTicketToAdoptionOnce()
        {
            var test = new Fixture();
            var game = test.Game;
            var outcome = game.Save.PublishOfflineWrite(test.Staged);

            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(outcome.OperationId, Is.EqualTo(test.Staged.TemporaryFile.OperationId));
            Assert.That(outcome.Owner, Is.SameAs(game.Binding.Owner));
            Assert.That(outcome.ConfirmedVersion, Is.EqualTo(test.Candidate.Version));
            Assert.That(outcome.PreviousVersion, Is.EqualTo(test.Candidate.ExpectedCurrentVersion));
            Assert.That(outcome.ConfirmedEnvelope.Payload.Ledger.GenerationId, Is.EqualTo(test.Candidate.Envelope.Payload.Ledger.GenerationId));
            Assert.That(outcome.ConfirmedReceipt.GenerationId, Is.EqualTo(test.Candidate.Receipt.GenerationId));
            Assert.That(outcome.ConfirmedReceipt.Span.To, Is.EqualTo(test.Candidate.Receipt.Span.To));
            Assert.That(outcome.AwaitingAdoption, Is.True);
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.Clear));
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "after file confirmation").Status, Is.EqualTo(AdmissionStatus.Pending));
            Assert.That(game.Save.PublishOfflineWrite(test.Staged).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            Assert.That(game.Save.AbandonOfflineWrite(test.Staged).Code, Is.EqualTo("StorageWriteTicketInactive"));
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), game.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(test.Original.CopyBytes(), game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            Assert.That(game.Port.Stored(test.Staged.TemporaryFile).State.Exists, Is.False);
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.True);
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.False);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "before recovery").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));
            test.AssertNoLivePublication(1);
        }

        [TestCase("missing-record")]
        [TestCase("wrong-predecessor")]
        [TestCase("duplicate-record")]
        [TestCase("late-missing-record")]
        [TestCase("late-different-bytes")]
        public void RotationRequiresTheMatchingHistoryRecordAndItsSealedBytes(string fault)
        {
            var test = new Fixture();
            var port = test.Game.Port;
            int currentReads = 0;
            int historyReads = 0;
            test.Publish = (lease, request) =>
            {
                var result = test.Rotate(lease, request);
                Assert.That(request.RetainHistoryEvidence, Is.True);
                port.ReadOverride = file =>
                {
                    if (!file.Equals(StorageFileId.Current)) { return null; }
                    currentReads++;
                    if ((fault == "missing-record" && currentReads == 1) || (fault == "late-missing-record" && currentReads == 2))
                    {
                        port.PublicationEvidence.Clear();
                    }
                    if (currentReads == 1 && fault == "wrong-predecessor")
                    {
                        port.PublicationEvidence[0] = new StoragePublicationEvidence(request.Temporary, request.Temporary, request.PreviousNormal);
                    }
                    if (currentReads == 1 && fault == "duplicate-record")
                    {
                        port.PublicationEvidence.Add(port.PublicationEvidence[0]);
                    }
                    return null;
                };
                if (fault == "late-different-bytes")
                {
                    port.ReadHistoryOverride = entry => ++historyReads == 2
                        ? StorageFileRead.Present(new byte[] { 7 }, entry.Candidate.Version) : port.Stored(StorageFileId.Current);
                }
                return result;
            };

            var outcome = test.Game.Save.PublishOfflineWrite(test.Staged);

            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo("StoragePublishedHistoryMismatch"));
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(port.CleanupCalls, Is.Zero);
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(test.Original.CopyBytes(), port.Stored(StorageFileId.PreviousNormal).CopyBytes());
        }

        [TestCase("stale", "StorageWriteTicketInactive", 0)]
        [TestCase("rejected", "InjectedPublicationRejection", 1)]
        [TestCase("capability-lost", "StorageCapabilityUnavailable", 0)]
        public void VerifiedUnchangedFailureCleansOnlyItsTemporaryAndReleasesTheSlot(string fault, string code, int calls)
        {
            var test = new Fixture();
            var game = test.Game;
            if (fault == "stale") { Assert.That(game.Session.Observe().IsSuccessful, Is.True); }
            if (fault == "capability-lost") { game.Port.Capabilities &= ~StorageGuarantees.AtomicReplaceWithBackup; }
            if (fault == "rejected")
            {
                test.Publish = (_, _) => StorageMutationResult.NotApplied(new FeatureDiagnostic(code, "storage.publish"));
            }

            var outcome = game.Save.PublishOfflineWrite(test.Staged);
            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(outcome.ConfirmedEnvelope, Is.Null);
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(outcome.AwaitingAdoption, Is.False);
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.Clear));
            Assert.That(game.Port.CleanupCalls, Is.EqualTo(1));
            Assert.That(game.Port.Stored(test.Staged.TemporaryFile).State.Exists, Is.False);
            CollectionAssert.AreEqual(test.Original.CopyBytes(), game.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.False);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "after failure").Status, Is.EqualTo(AdmissionStatus.Started));
            test.AssertNoLivePublication(calls);
        }

        [TestCase("lost-before-rotation", "StoragePublicationUnknown")]
        [TestCase("lost-after-rotation", "StoragePublicationUnknown")]
        [TestCase("guarantee", "StoragePublicationGuaranteeUnverified")]
        [TestCase("current-read", "InjectedReadbackFailure")]
        [TestCase("backup-read", "InjectedReadbackFailure")]
        [TestCase("current-bytes", "StoragePublishedCurrentMismatch")]
        [TestCase("backup-bytes", "StoragePublishedBackupMismatch")]
        public void UnknownFileOutcomeKeepsEvidenceAndExposesNoReceipt(string fault, string code)
        {
            var test = new Fixture();
            var game = test.Game;
            test.Publish = (lease, request) =>
            {
                if (fault == "lost-before-rotation") { throw new TimeoutException(); }
                var mutation = test.Rotate(lease, request);
                if (fault == "lost-after-rotation") { throw new TimeoutException(); }
                if (fault == "guarantee") { return StorageMutationResult.Applied(); }
                var role = fault.StartsWith("current", StringComparison.Ordinal) ? StorageFileId.Current : StorageFileId.PreviousNormal;
                if (fault.EndsWith("read", StringComparison.Ordinal))
                {
                    game.Port.ReadOverride = file => file.Equals(role)
                        ? FeatureValidationResult<StorageFileRead>.Failure(new FeatureDiagnostic(code, "storage")) : null;
                }
                else
                {
                    var version = game.Port.Stored(role).State.Version;
                    game.Port.ReadOverride = file => file.Equals(role)
                        ? FeatureValidationResult<StorageFileRead>.Success(StorageFileRead.Present(new byte[] { 42 }, version)) : null;
                }
                return mutation;
            };

            var outcome = game.Save.PublishOfflineWrite(test.Staged);
            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.PublicationOutcomeUnknown));
            Assert.That(outcome.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(outcome.ConfirmedVersion, Is.Null);
            Assert.That(outcome.ConfirmedEnvelope, Is.Null);
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(outcome.AwaitingAdoption, Is.False);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "while unconfirmed").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            Assert.That(game.Port.CleanupCalls, Is.Zero);
            Assert.That(game.Port.Stored(outcome.TemporaryFile).State.Exists, Is.EqualTo(fault == "lost-before-rotation"));
            Assert.That(game.Save.PublishOfflineWrite(test.Staged).Diagnostic.Code, Is.EqualTo("StoragePublicationAlreadyAttempted"));
            test.AssertNoLivePublication(1);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FileConfirmationSurvivesSessionReplacementWithoutOpeningAnotherWriter(bool duringRotation)
        {
            var test = new Fixture();
            var game = test.Game;
            var replacement = new Scenario(game.Binding.Source);
            Binding replacementBinding = null;
            void ReplaceSession() => replacementBinding = Valid(game.Admission.Bind(game.Binding.Owner,
                replacement.Session, replacement.Binding.Source, true, out _));
            if (duringRotation)
            {
                test.Publish = (lease, request) =>
                {
                    var mutation = test.Rotate(lease, request);
                    ReplaceSession();
                    return mutation;
                };
            }
            var outcome = game.Save.PublishOfflineWrite(test.Staged);
            if (!duringRotation) { ReplaceSession(); }

            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(outcome.AwaitingAdoption, Is.EqualTo(!duringRotation));
            Assert.That(game.Admission.Request(replacementBinding, OperationKind.Save, "replacement writes").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.False);
            test.AssertNoLivePublication(1);
        }

        [Test]
        public void LeaseReleaseFailurePreservesFileConfirmationAndKeepsTheSlotFenced()
        {
            var test = new Fixture();
            var game = test.Game;
            game.Port.Fault = "release";
            var outcome = game.Save.PublishOfflineWrite(test.Staged);

            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(outcome.ConfirmedVersion, Is.EqualTo(test.Candidate.Version));
            Assert.That(outcome.ReleaseDiagnostic.Code, Is.EqualTo("StorageLeaseReleaseFailed"));
            Assert.That(outcome.Evidence, Is.EqualTo(EvidenceState.UnresolvedEvidence));
            Assert.That(outcome.AwaitingAdoption, Is.True);
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.True);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "after failed release").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));
            test.AssertNoLivePublication(1);
        }

        [Test]
        public void CheckpointRotationConfirmsTheSummaryWithoutASettlementReceipt()
        {
            var source = Source();
            var game = new Scenario(source);
            var basis = SessionOfflineQueueTests.Restore(game, source, OfflineHistoryCompactionTests.Completed(game, source));
            var original = game.Port.Stored(StorageFileId.Current);
            var write = Valid(game.Save.PrepareOfflineHistoryCompaction(game.Binding, basis));
            ConfigureStaging(game);
            game.Port.PublishOverride = (lease, request) => Rotate(game, lease, request);
            var live = game.Session.Current;
            var outcome = game.Save.PublishOfflineWrite(game.Save.StageOfflineHistoryCompaction(write));

            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(outcome.ConfirmedEnvelope.Payload.Ledger.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(1));
            Assert.That(outcome.ConfirmedReceipt, Is.Null);
            Assert.That(outcome.ConfirmedVersion, Is.EqualTo(write.Version));
            Assert.That(outcome.PreviousVersion, Is.EqualTo(original.State.Version));
            Assert.That(game.Session.Current, Is.SameAs(live));
            Assert.That(game.Save.DeferOfflineAdoption(outcome), Is.True);
        }

        internal static void ConfigureStaging(Scenario game)
        {
            game.Port.StageTemporary = (lease, bytes) =>
            {
                game.Port.Put(StorageFileId.Temporary(lease.Operation.OperationId), bytes);
                return StorageMutationResult.Applied(StorageGuarantees.FileFlush);
            };
        }

        internal static StorageMutationResult Rotate(Scenario game, StorageLease lease, StoragePublishRequest request)
        {
            var temporary = StorageFileId.Temporary(lease.Operation.OperationId);
            var current = game.Port.Stored(StorageFileId.Current);
            var staged = game.Port.Stored(temporary);
            Assert.That(request.Mode, Is.EqualTo(StoragePublishMode.Rotate));
            Assert.That(current.State.Version, Is.EqualTo(request.Current.Version));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal).State.Version, Is.EqualTo(request.PreviousNormal.Version));
            Assert.That(staged.State.Version, Is.EqualTo(request.Temporary.Version));
            game.Port.Put(StorageFileId.PreviousNormal, current.CopyBytes());
            game.Port.Put(StorageFileId.Current, staged.CopyBytes());
            game.Port.Remove(temporary);
            return StorageMutationResult.Applied(StorageGuarantees.AtomicReplaceWithBackup);
        }

        private sealed class Fixture
        {
            private readonly SessionOfflineProductionCalculationTests.Fixture _settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            private readonly int _releases;
            private int _publishCalls;
            private int _sessionPublications;

            internal Fixture()
            {
                Candidate = OfflineSettlementWriteTests.Prepare(_settlement);
                Original = Game.Port.Stored(StorageFileId.Current);
                _releases = Game.Port.Releases;
                Game.Session.Published += _ => _sessionPublications++;
                ConfigureStaging(Game);
                Publish = Rotate;
                Game.Port.PublishOverride = (lease, request) =>
                {
                    _publishCalls++;
                    return Publish(lease, request);
                };
                Staged = Game.Save.StageOfflineSettlement(Candidate);
                Assert.That(Staged.IsReady, Is.True, Staged.Diagnostic == null ? null : Staged.Diagnostic.Code);
            }

            internal Scenario Game => _settlement.Game;
            internal OfflineSettlementWriteCandidate Candidate { get; }
            internal StorageFileRead Original { get; }
            internal SessionProgressSave.OfflineStagingOutcome Staged { get; }
            internal Func<StorageLease, StoragePublishRequest, StorageMutationResult> Publish { get; set; }
            internal StorageMutationResult Rotate(StorageLease lease, StoragePublishRequest request) => OfflineWritePublicationTests.Rotate(Game, lease, request);

            internal void AssertNoLivePublication(int expectedCalls)
            {
                Assert.That(_publishCalls, Is.EqualTo(expectedCalls));
                Assert.That(_sessionPublications, Is.Zero);
                Assert.That(_settlement.Allocation.Consumed, Is.EqualTo(ExactValue.Zero));
                Assert.That(Game.Port.Releases, Is.EqualTo(_releases + 1));
            }
        }
    }
}
