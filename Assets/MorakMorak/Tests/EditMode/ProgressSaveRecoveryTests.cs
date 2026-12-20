using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.ProgressSaveGameplayValidationTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using Evidence = MorakMorak.Application.ProgressSaveStorageObserver.Evidence;
using Observation = MorakMorak.Application.ProgressSaveStorageObserver.Observation;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveRecoveryTests
    {
        private static readonly StorageFileId Current = StorageFileId.Current;
        private static readonly StorageFileId Backup = StorageFileId.PreviousNormal;
        private static readonly StorageFileId Temporary = StorageFileId.Temporary(new Guid("10000000-0000-0000-0000-000000000001"));
        private static readonly StorageFileId OtherTemporary = StorageFileId.Temporary(new Guid("10000000-0000-0000-0000-000000000002"));
        private static readonly StorageFileId Quarantine = StorageFileId.Quarantine(new Guid("10000000-0000-0000-0000-000000000003"));
        private static readonly byte[] Partial = { (byte)'{' };

        [TestCase("current-only", false)]
        [TestCase("identical-backup", true)]
        [TestCase("previous-generation", false)]
        [TestCase("damaged-backup", true)]
        [TestCase("partial-temporary", true)]
        [TestCase("verified-temporary", true)]
        public void ValidCurrentWinsAndRetainedEvidenceCanBlockWrites(string combination, bool writesHeld)
        {
            var test = new Scenario();
            var genesis = Running(test.Source);
            var current = combination == "previous-generation" ? Successor(genesis, '3') : genesis;
            test.Put(Current, current);
            if (combination == "identical-backup" || combination == "previous-generation")
            {
                test.Put(Backup, genesis);
            }
            else if (combination == "damaged-backup")
            {
                test.Port.Put(Backup, Partial);
            }
            else if (combination == "partial-temporary")
            {
                test.Port.Put(Temporary, Partial);
            }
            else if (combination == "verified-temporary")
            {
                test.Put(Temporary, Successor(current, '4'));
            }

            var observation = test.Observe();
            var result = test.Decide(observation);

            Assert.That(result.Status, Is.EqualTo(Decision.ReadReady));
            Assert.That(result.File.File, Is.EqualTo(Current));
            Assert.That(result.Candidate.Payload.Ledger.GenerationId, Is.EqualTo(current.Payload.Ledger.GenerationId));
            Assert.That(result.ReadVersion, Is.EqualTo(observation.Files.Single(file => file.File.Equals(Current)).Read.State.Version));
            Assert.That(result.WriteBlock == null, Is.EqualTo(!writesHeld));
            Assert.That(test.Port.Acquisitions, Is.EqualTo(2));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void PreviousNormalRequiresExplicitSelectionOfTheObservedVersion(bool damagedCurrent, bool stagedSuccessor)
        {
            var test = new Scenario();
            var backup = Running(test.Source);
            test.Put(Backup, backup);
            if (damagedCurrent)
            {
                test.Port.Put(Current, Partial);
            }

            if (stagedSuccessor)
            {
                test.Put(Temporary, Successor(backup, '3'));
            }

            var offered = test.Decide();

            Assert.That(offered.Status, Is.EqualTo(Decision.BackupAvailable));
            Assert.That(offered.File.File, Is.EqualTo(Backup));
            Assert.That(offered.Candidate, Is.Null);
            Assert.That(offered.WriteBlock.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
            if (damagedCurrent)
            {
                CollectionAssert.AreEqual(Partial, offered.Observation.Files.Single(file => file.File.Equals(Current)).Read.CopyBytes());
            }

            AssertHeld(test.Recovery.SelectBackup(offered, "different-read-version", test.Source, true, EvidenceState.Clear), "StorageBackupSelectionMismatch");
            var selected = test.Recovery.SelectBackup(offered, offered.ReadVersion, test.Source, true, EvidenceState.Clear);
            Assert.That(selected.Status, Is.EqualTo(Decision.BackupReady));
            Assert.That(selected.Candidate.Payload.Ledger.GenerationId, Is.EqualTo(backup.Payload.Ledger.GenerationId));
            Assert.That(selected.WriteBlock.Code, Is.EqualTo("StorageExplicitRecoveryRequired"));
        }

        [TestCase("valid-temporary")]
        [TestCase("partial-temporary")]
        [TestCase("quarantine")]
        [TestCase("both-damaged")]
        public void EvidenceOrDamageWithoutAValidCurrentOrBackupIsNotAnEmptySlot(string kind)
        {
            var test = new Scenario();
            if (kind == "valid-temporary")
            {
                test.Put(Temporary, Running(test.Source));
            }
            else if (kind == "partial-temporary")
            {
                test.Port.Put(Temporary, Partial);
            }
            else if (kind == "quarantine")
            {
                test.Port.Put(Quarantine, Partial);
            }
            else
            {
                test.Port.Put(Current, Partial);
                test.Port.Put(Backup, Partial);
            }

            AssertHeld(test.Decide(), kind == "both-damaged" ? "InvalidJson" : "StorageRecoveryEvidenceHeld");
        }

        [Test]
        public void OnlyConfirmedEmptySlotWithResolvedEvidenceReturnsNoData()
        {
            var test = new Scenario();
            var observation = test.Observe();
            AssertHeld(test.Decide(observation, EvidenceState.PublicationOutcomeUnknown), "OutcomeUnknown");
            AssertHeld(test.Decide(observation, EvidenceState.UnresolvedEvidence), "StorageRecoveryEvidenceHeld");
            var result = test.Decide(observation);
            Assert.That(result.Status, Is.EqualTo(Decision.NoData));
            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.File, Is.Null);
            Assert.That(result.ReadVersion, Is.Null);
            Assert.That(test.Port.Acquisitions, Is.EqualTo(2));
        }

        [TestCase("unsupported-current", "UnsupportedSaveSchema")]
        [TestCase("foreign-current", "SaveOwnerMismatch")]
        [TestCase("unresolved-current", "CompatibilityReviewRequired")]
        [TestCase("unknown-temporary", "UnsupportedSaveSchema")]
        [TestCase("quarantine", "StorageRecoveryEvidenceHeld")]
        public void UnverifiedRelatedFileBlocksAdoptionEvenWhenAnotherCandidateIsValid(string kind, string code)
        {
            var test = new Scenario();
            var document = Running(test.Source);
            byte[] normal = Encode(document);
            byte[] unsupported = Replace(normal, "\"saveSchema\":1", "\"saveSchema\":2");
            test.Put(Backup, document);
            if (kind == "unsupported-current")
            {
                test.Port.Put(Current, unsupported);
            }
            else if (kind == "foreign-current")
            {
                test.Port.Put(Current, Replace(normal, "\"slotId\":\"slot-0001\"", "\"slotId\":\"slot-0002\""));
            }
            else if (kind == "unresolved-current")
            {
                test.Port.Put(Current, Encode(Successor(document, '3')));
            }
            else
            {
                test.Put(Current, document);
                test.Port.Put(kind == "quarantine" ? Quarantine : Temporary, kind == "quarantine" ? normal : unsupported);
            }

            AssertHeld(test.Decide(), code);
        }

        [TestCase("backup-branch")]
        [TestCase("ancestry-conflict")]
        [TestCase("temporary-fork")]
        public void ConflictingGenerationsOrBranchesAreHeld(string conflict)
        {
            var test = new Scenario();
            var genesis = Running(test.Source);
            if (conflict == "temporary-fork")
            {
                test.Put(Current, genesis);
                test.Put(Temporary, Successor(genesis, '4'));
                test.Put(OtherTemporary, Successor(genesis, '5'));
            }
            else if (conflict == "ancestry-conflict")
            {
                var otherRoot = ChangeRoot(genesis, 'a');
                test.Put(Backup, Successor(genesis, '3'));
                test.Put(Current, Successor(Successor(otherRoot, '3'), '4'));
            }
            else
            {
                test.Put(Backup, Successor(genesis, '3'));
                test.Put(Current, Successor(genesis, '4'));
            }

            AssertHeld(test.Decide(), "InconsistentSaveHistory");
        }

        [TestCase("read-error", "StorageReadFailed")]
        [TestCase("changed-after-observation", "StorageObservationChanged")]
        [TestCase("file-appeared", "StorageObservationChanged")]
        [TestCase("changed-after-backup-offer", "StorageObservationChanged")]
        [TestCase("unknown-after-backup-offer", "OutcomeUnknown")]
        [TestCase("target-after-backup-offer", "StorageRecoveryTargetChanged")]
        [TestCase("service-unavailable", "MissingFeatureHandler")]
        public void RechecksStabilityAndPriorOutcomeBeforePreparingCandidate(string kind, string code)
        {
            var test = new Scenario();
            var before = Running(test.Source);
            if (kind.EndsWith("-after-backup-offer", StringComparison.Ordinal))
            {
                test.Put(Backup, before);
                var offered = test.Decide();
                Assert.That(offered.Status, Is.EqualTo(Decision.BackupAvailable));
                if (kind == "changed-after-backup-offer")
                {
                    test.Port.Put(Backup, Partial);
                }

                var state = kind == "unknown-after-backup-offer" ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.Clear;
                var target = kind == "target-after-backup-offer" ? Source(revision: 2) : test.Source;
                AssertHeld(test.Recovery.SelectBackup(offered, offered.ReadVersion, target, true, state), code);
                return;
            }

            if (kind != "file-appeared")
            {
                test.Put(Current, before);
            }

            if (kind == "read-error")
            {
                test.Port.Fault = "read";
            }

            var observation = test.Observe();
            if (kind != "read-error" && kind != "service-unavailable")
            {
                test.Port.Put(Current, Partial);
            }

            AssertHeld(test.Recovery.Decide(observation, test.Source, kind != "service-unavailable", EvidenceState.Clear), code);
        }

        internal static ProgressSaveEnvelope Successor(ProgressSaveEnvelope earlier, char id)
        {
            var old = earlier.Payload.Ledger;
            var history = old.PriorGenerations.Concat(new[] { new ProgressSaveLedger.GenerationLink(old.GenerationId, old.GenerationSequence, old.ParentGenerationId) });
            var ledger = new ProgressSaveLedger(old.LineageId, new string(id, 32), old.GenerationSequence + 1, old.GenerationId,
                old.NextIntervalOrdinal, old.Checkpoint, history, old.Intervals, old.Receipts);
            return SubstituteLedger(earlier, ledger);
        }

        private static ProgressSaveEnvelope ChangeRoot(ProgressSaveEnvelope earlier, char id)
        {
            var old = earlier.Payload.Ledger;
            return SubstituteLedger(earlier, new ProgressSaveLedger(old.LineageId, new string(id, 32), old.GenerationSequence, old.ParentGenerationId,
                old.NextIntervalOrdinal, old.Checkpoint, old.PriorGenerations, old.Intervals, old.Receipts));
        }

        private static ProgressSaveEnvelope SubstituteLedger(ProgressSaveEnvelope earlier, ProgressSaveLedger ledger)
        {
            var p = earlier.Payload;
            return new ProgressSaveEnvelope(earlier.Header, new ProgressSavePayload(p.Provenance, p.State, p.Facts, p.Time,
                p.Observation, p.Lifecycle, p.Capture, ledger));
        }

        private static byte[] Encode(ProgressSaveEnvelope envelope) => GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));

        private static byte[] Replace(byte[] bytes, string from, string to)
        {
            string text = Encoding.UTF8.GetString(bytes);
            Assert.That(text, Does.Contain(from));
            return Encoding.UTF8.GetBytes(text.Replace(from, to));
        }

        private static void AssertHeld(Result result, string code)
        {
            Assert.That(result.Status, Is.EqualTo(Decision.Held));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.WriteBlock, Is.SameAs(result.Diagnostic));
        }

        internal sealed class Scenario
        {
            internal readonly ProgressSaveSource Source = ProgressSaveGameplayValidationTests.Source();
            internal readonly ProgressSaveRecovery Recovery = new ProgressSaveRecovery();
            internal readonly ProgressSaveStorageObservationTests.PortDouble Port;
            internal readonly StorageOperation Operation;
            private readonly ProgressSaveStorageObserver _observer;
            private readonly Dictionary<StorageFileId, ProgressSaveEnvelope> _witnesses = new Dictionary<StorageFileId, ProgressSaveEnvelope>();

            internal Scenario()
            {
                Operation = new StorageOperation(GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001")), Guid.NewGuid());
                Port = new ProgressSaveStorageObservationTests.PortDouble(Operation);
                _observer = new ProgressSaveStorageObserver(Port, new ProgressSaveDocumentWriter());
            }

            internal void Put(StorageFileId file, ProgressSaveEnvelope envelope)
            {
                Port.Put(file, Encode(envelope));
                _witnesses[file] = envelope;
            }

            internal Observation Observe()
            {
                return _observer.Observe(Operation, Source, true, (file, state, envelope) =>
                {
                    _witnesses.TryGetValue(file, out var history);
                    return FeatureValidationResult<Evidence>.Success(new Evidence(Source, history));
                });
            }

            internal Result Decide() => Decide(Observe());

            internal Result Decide(Observation observation, EvidenceState state = EvidenceState.Clear) => Recovery.Decide(observation, Source, true, state);
        }
    }
}
