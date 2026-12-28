using System;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveAdmission;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.OfflineWritePublicationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class OfflineWriteReconciliationTests
    {
        [TestCase("response-lost", "StoragePublicationUnknown")]
        [TestCase("missing-result", "StoragePublicationUnknown")]
        [TestCase("current-read", "StorageReadFailed")]
        [TestCase("backup-read", "StoragePublicationReadbackFailed")]
        public void PublishedCandidateRecoversTheOriginalTicketForOneLiveAdoption(string fault, string expected)
        {
            var test = new Fixture(published: true, fault: fault);
            var game = test.Game;
            var current = game.Port.Stored(StorageFileId.Current);
            var backup = game.Port.Stored(StorageFileId.PreviousNormal);
            Assert.That(test.Unknown.Diagnostic.Code, Is.EqualTo(expected));
            Assert.That(test.Unknown.ConfirmedReceipt, Is.Null);
            Assert.That(game.Save.AdoptOfflineWrite(test.Unknown).Error.Code, Is.EqualTo("OfflineFileConfirmationRequired"));
            Assert.That(current.State.Version, Is.EqualTo(test.Candidate.Version));
            Assert.That(backup.State.Version, Is.EqualTo(test.InitialCurrent.State.Version));
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), current.CopyBytes());
            CollectionAssert.AreEqual(test.InitialCurrent.CopyBytes(), backup.CopyBytes());

            game.Port.Fault = "read";
            var held = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);
            Assert.That(held.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(held.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(held.Diagnostic.Code, Is.EqualTo("StorageReadFailed"));
            Assert.That(held.Confirmed, Is.Null);
            foreach (var kind in new[] { OperationKind.Save, OperationKind.OfflineWrite })
            {
                Assert.That(game.Admission.Request(game.Binding, kind, "while outcome is unknown").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            }
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            test.AssertLiveUnchanged();
            test.AssertNoPublicationOrCleanup();

            game.Port.Fault = null;
            var resolved = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);

            Assert.That(resolved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(resolved.Recovery.Status, Is.EqualTo(Decision.ReadReady));
            var recoveredCurrent = resolved.Recovery.File;
            var recoveredBackup = resolved.Recovery.Observation.Files.Single(file => file.File.Equals(StorageFileId.PreviousNormal));
            var generation = recoveredCurrent.Original.Payload.Ledger;
            var previousGeneration = recoveredBackup.Original.Payload.Ledger;
            Assert.That(recoveredCurrent.Read.State.Version, Is.EqualTo(current.State.Version));
            Assert.That(recoveredBackup.Read.State.Version, Is.EqualTo(backup.State.Version));
            Assert.That(generation.GenerationId, Is.EqualTo(test.Candidate.Envelope.Payload.Ledger.GenerationId));
            Assert.That(generation.ParentGenerationId, Is.EqualTo(previousGeneration.GenerationId));
            Assert.That(generation.GenerationSequence, Is.EqualTo(previousGeneration.GenerationSequence + 1));
            Assert.That(generation.LineageId, Is.EqualTo(previousGeneration.LineageId));
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(resolved.Confirmed.OperationId, Is.EqualTo(test.Unknown.OperationId));
            Assert.That(resolved.Confirmed.ConfirmedVersion, Is.EqualTo(test.Candidate.Version));
            Assert.That(resolved.Confirmed.ConfirmedReceipt.Span.To, Is.EqualTo(test.Candidate.Receipt.Span.To));
            Assert.That(resolved.Confirmed.AwaitingAdoption, Is.True);
            test.AssertLiveUnchanged();
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Read, "while waiting for adoption").Status,
                Is.EqualTo(AdmissionStatus.Deferred));
            Assert.That(game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown).Diagnostic.Code, Is.EqualTo("StoragePublicationTicketMismatch"));

            var adopted = Valid(game.Save.AdoptOfflineWrite(resolved.Confirmed));
            Assert.That(adopted.Receipt, Is.SameAs(resolved.Confirmed.ConfirmedReceipt));
            Assert.That(adopted.Acquired, Is.EqualTo(test.Candidate.Queue.Settlement.Projection.Production.Acquired));
            Assert.That(game.Save.AdoptOfflineWrite(resolved.Confirmed).Error.Code, Is.EqualTo("OfflineAdoptionAlreadyAttempted"));
            Assert.That(test.Notifications, Is.EqualTo(1));
            test.AssertNoPublicationOrCleanup();
        }

        [TestCase("missing", "StoragePublishedHistoryMismatch")]
        [TestCase("different-bytes", "CompatibilityReviewRequired")]
        [TestCase("unchanged-with-history", "StorageRecoveryEvidenceHeld")]
        public void ReobservationRequiresExactPublicationHistory(string fault, string code)
        {
            bool published = fault != "unchanged-with-history";
            var test = new Fixture(published);
            var game = test.Game;
            var port = game.Port;
            if (fault == "missing") { port.PublicationEvidence.Clear(); }
            if (fault == "different-bytes")
            {
                port.ReadHistoryOverride = record => StorageFileRead.Present(new byte[] { 7 }, record.Candidate.Version);
            }
            if (!published)
            {
                var candidate = port.Stored(test.Unknown.TemporaryFile);
                port.PublicationEvidence.Add(new StoragePublicationEvidence(candidate.State, test.InitialCurrent.State, test.InitialPrevious.State));
                port.ReadHistoryOverride = _ => candidate;
                port.Remove(test.Unknown.TemporaryFile);
            }

            var resolved = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);

            Assert.That(resolved.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(resolved.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(resolved.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(resolved.Confirmed, Is.Null);
            Assert.That(port.PublicationEvidence.Count, Is.EqualTo(fault == "missing" ? 0 : 1));
            test.AssertLiveUnchanged();
            test.AssertNoPublicationOrCleanup();
        }

        [Test]
        public void OldFileSetOnlyReopensAdmissionAfterResidualEvidenceIsResolved()
        {
            var test = new Fixture(published: false);
            var game = test.Game;
            var held = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);
            Assert.That(held.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(held.Recovery.Status, Is.EqualTo(Decision.Held));
            CollectionAssert.AreEqual(test.Candidate.CopyBytes(), game.Port.Stored(test.Unknown.TemporaryFile).CopyBytes());
            Assert.That(game.Admission.UpdateConditions(game.Binding, true, EvidenceState.Clear), Is.Null);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "held").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));

            game.Port.Remove(test.Unknown.TemporaryFile);
            var resolved = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);
            Assert.That(resolved.Status, Is.EqualTo(PublicationStatus.NotApplied));
            Assert.That(resolved.Confirmed, Is.Null);
            Assert.That(resolved.Recovery.ReadVersion, Is.EqualTo(test.Candidate.ExpectedCurrentVersion));
            Assert.That(resolved.Recovery.Candidate.Payload.Ledger.GenerationId, Is.EqualTo(test.Candidate.Envelope.Payload.Ledger.ParentGenerationId));
            Assert.That(game.Port.Stored(StorageFileId.Current), Is.SameAs(test.InitialCurrent));
            Assert.That(game.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(test.InitialPrevious));
            Assert.That(test.PrepareAgain().IsValid, Is.True);
            Assert.That(game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown).Diagnostic.Code, Is.EqualTo("StoragePublicationTicketMismatch"));
            test.AssertLiveUnchanged();
            test.AssertNoPublicationOrCleanup();
        }

        [TestCase("backup-absent")]
        [TestCase("backup-version")]
        [TestCase("current-version")]
        [TestCase("foreign-temporary")]
        [TestCase("own-temporary")]
        [TestCase("read-failure")]
        [TestCase("unstable")]
        public void InconsistentOrUnstableFilesRemainHeld(string fault)
        {
            var test = new Fixture(published: true);
            var game = test.Game;
            if (fault == "backup-absent") { game.Port.Remove(StorageFileId.PreviousNormal); }
            if (fault == "backup-version") { AppendWhitespace(game, StorageFileId.PreviousNormal); }
            if (fault == "current-version") { AppendWhitespace(game, StorageFileId.Current); }
            if (fault == "foreign-temporary") { game.Port.Put(StorageFileId.Temporary(Guid.NewGuid()), test.Candidate.CopyBytes()); }
            if (fault == "own-temporary") { game.Port.Put(test.Unknown.TemporaryFile, test.Candidate.CopyBytes()); }
            if (fault == "read-failure") { game.Port.Fault = "read"; }
            if (fault == "unstable")
            {
                int currentReads = 0;
                game.Port.ReadOverride = file =>
                {
                    if (file.Equals(StorageFileId.Current) && ++currentReads == 3) { AppendWhitespace(game, file); }
                    return null;
                };
            }

            var result = game.Save.ReconcileOfflineWrite(game.Binding, test.Unknown);
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(result.Recovery.Status, Is.EqualTo(Decision.Held));
            Assert.That(result.Diagnostic, Is.Not.Null);
            Assert.That(result.Confirmed, Is.Null);
            Assert.That(game.Admission.Request(game.Binding, OperationKind.Save, "still held").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            test.AssertLiveUnchanged();
            test.AssertNoPublicationOrCleanup();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChangedSessionCanOnlyRestoreTheReconciledFile(bool changedSession)
        {
            var test = new Fixture(published: true);
            var game = test.Game;
            var binding = game.Binding;
            if (changedSession)
            {
                var replacement = new Scenario(game.Binding.Source);
                binding = Valid(game.Admission.Bind(game.Binding.Owner, replacement.Session, replacement.Binding.Source, true, out _));
            }
            else { Assert.That(game.Session.Observe().IsSuccessful, Is.True); }

            var live = binding.Session.Current;
            var resolved = game.Save.ReconcileOfflineWrite(binding, test.Unknown);
            Assert.That(resolved.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
            Assert.That(resolved.RequiresRestore, Is.True);
            Assert.That(resolved.Confirmed.AwaitingAdoption, Is.False);
            Assert.That(game.Save.AdoptOfflineWrite(resolved.Confirmed).IsValid, Is.False);
            Assert.That(binding.Session.Current, Is.SameAs(live));
            Assert.That(game.Admission.Request(binding, OperationKind.Save, "before restore").Diagnostic.Code,
                Is.EqualTo("StorageRecoveryEvidenceHeld"));

            var restore = new SessionProgressRestore(game.Admission, game.Port, new ProgressSaveDocumentWriter());
            var blocked = Valid(restore.Begin(binding, binding.Owner, "restore changed file"));
            AppendWhitespace(game, StorageFileId.PreviousNormal);
            Assert.That(restore.Read(blocked).IsValid, Is.False);
            game.Port.Put(StorageFileId.PreviousNormal, test.InitialCurrent.CopyBytes());
            var preparation = Valid(restore.Begin(binding, binding.Owner, "restore confirmed file"));
            Valid(restore.Read(preparation));
            var restored = Valid(restore.Apply(preparation));
            Assert.That(restored.Basis.ReadVersion, Is.EqualTo(test.Candidate.Version));
            Assert.That(binding.Session.Current.Gameplay.State.Balance, Is.EqualTo(test.Candidate.Envelope.Payload.State.Balance));
            Assert.That(game.Admission.Request(binding, OperationKind.Save, "after restore").Status, Is.EqualTo(AdmissionStatus.Started));
            test.AssertNoPublicationOrCleanup();
        }

        [Test]
        public void AnotherSlotCannotResolveAnUnknownWrite()
        {
            var test = new Fixture(published: true);
            var other = new Scenario(test.Game.Binding.Source, otherSlot: true);
            var result = test.Game.Save.ReconcileOfflineWrite(other.Binding, test.Unknown);
            Assert.That(result.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
            Assert.That(result.Recovery, Is.Null);
            Assert.That(result.Diagnostic, Is.Not.Null);
            Assert.That(test.Game.Admission.Request(test.Game.Binding, OperationKind.Save, "held").Diagnostic.Code, Is.EqualTo("OutcomeUnknown"));
            test.AssertNoPublicationOrCleanup();
        }

        private static void AppendWhitespace(Scenario game, StorageFileId file) =>
            game.Port.Put(file, game.Port.Stored(file).CopyBytes().Append((byte)' ').ToArray());

        private sealed class Fixture
        {
            private readonly SessionOfflineProductionCalculationTests.Fixture _settlement = new SessionOfflineProductionCalculationTests.Fixture("2", "3");
            private readonly SessionReadSnapshot _live;
            private int _publishCalls;

            internal Fixture(bool published, string fault = "response-lost")
            {
                _live = Game.Session.Current;
                InitialCurrent = Game.Port.Stored(StorageFileId.Current);
                InitialPrevious = Game.Port.Stored(StorageFileId.PreviousNormal);
                Game.Session.Published += _ => Notifications++;
                Candidate = OfflineSettlementWriteTests.Prepare(_settlement);
                ConfigureStaging(Game);
                Game.Port.PublishOverride = (lease, request) =>
                {
                    _publishCalls++;
                    var rotated = published ? Rotate(Game, lease, request) : null;
                    if (fault == "response-lost") { throw new TimeoutException(); }
                    if (fault == "missing-result") { return null; }
                    if (fault == "current-read") { Game.Port.Fault = "read"; }
                    if (fault == "backup-read")
                    {
                        Game.Port.ReadOverride = file =>
                        {
                            if (file.Equals(StorageFileId.PreviousNormal)) { throw new TimeoutException(); }
                            return null;
                        };
                    }
                    return rotated;
                };
                Unknown = Game.Save.PublishOfflineWrite(Game.Save.StageOfflineSettlement(Candidate));
                Assert.That(Unknown.Status, Is.EqualTo(PublicationStatus.OutcomeUnknown));
                Game.Port.Fault = null;
                Game.Port.ReadOverride = null;
            }

            internal Scenario Game => _settlement.Game;
            internal OfflineSettlementWriteCandidate Candidate { get; }
            internal SessionProgressSave.OfflinePublicationOutcome Unknown { get; }
            internal StorageFileRead InitialCurrent { get; }
            internal StorageFileRead InitialPrevious { get; }
            internal int Notifications { get; private set; }

            internal FeatureValidationResult<OfflineSettlementCandidate> PrepareAgain() => Game.Save.PrepareOfflineSettlement(Game.Binding,
                Game.Session.Current.Gameplay.State.Stamp, _settlement.Allocation, ExactValue.Zero, ExactValue.One);

            internal void AssertLiveUnchanged()
            {
                Assert.That(Game.Session.Current, Is.SameAs(_live));
                Assert.That(Notifications, Is.Zero);
            }

            internal void AssertNoPublicationOrCleanup()
            {
                Assert.That(_publishCalls, Is.EqualTo(1));
                Assert.That(Game.Port.CleanupCalls, Is.Zero);
            }
        }
    }
}
