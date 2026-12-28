using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRecoveryTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using RecoveryResult = MorakMorak.Application.ProgressSaveRecovery.Result;
using Scenario = MorakMorak.Tests.EditMode.OfflineIntervalEligibilityTests.Scenario;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePublicationHistoryRetentionTests
    {
        private const string RootPrefix = "mm-hr-";
        private string _root;
        private ProgressSaveFileStore _store;
        private readonly ProgressSaveDocumentWriter _codec = new ProgressSaveDocumentWriter();

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), RootPrefix + Guid.NewGuid().ToString("N"));
            _store = ProgressSaveFileStore.CreateWithPublicationContext(_root, new PublicationBackend());
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(Path.GetDirectoryName(Path.GetFullPath(_root)), Is.EqualTo(parent).IgnoreCase);
                Assert.That(Path.GetFileName(_root), Does.StartWith(RootPrefix));
                Directory.Delete(_root, recursive: true);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SuccessorRecordsRetainThePaidRangeAfterTheOriginalRecordIsPruned(bool compact)
        {
            var source = Source();
            var first = SeedSettlement(source);
            var paid = first.Candidate.Payload.Ledger;
            var receipt = paid.Receipts.Single();
            string paidVersion = first.ReadVersion;
            string originalRecord = RecordPaths(first.Candidate.Header.Owner).Single();

            if (compact)
            {
                var game = new Scenario(source);
                var basis = ReadVerified(game);
                var save = new SessionProgressSave(game.Admission, _store, _codec);
                var candidate = Valid(save.PrepareOfflineHistoryCompaction(game.Binding, basis,
                    generationId: new Guid(new string('4', 32))));
                var staged = save.StageOfflineHistoryCompaction(candidate);
                var outcome = save.PublishOfflineWrite(staged);
                Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed));
                Assert.That(save.DeferOfflineAdoption(outcome), Is.True);
            }
            else
            {
                Rotate(source, '4');
            }
            Assert.That(File.Exists(originalRecord), Is.True);
            Assert.That(ReadVerified(new Scenario(source)).Observation.Directory.PublicationEvidence.Count, Is.EqualTo(2));

            Rotate(source, '5');
            var afterTwoRotations = ReadVerified(new Scenario(source));
            Assert.That(afterTwoRotations.Observation.Files.Any(file => file.Read.State.Version == paidVersion), Is.False);
            Assert.That(File.Exists(originalRecord), Is.True);

            Rotate(source, '6');
            var reopened = new Scenario(source);
            var final = ReadVerified(reopened);
            var retained = final.Observation.Directory.PublicationEvidence;
            Assert.That(retained.Count, Is.EqualTo(3));
            Assert.That(retained.Any(record => record.Candidate.Version == paidVersion), Is.False);
            Assert.That(File.Exists(originalRecord), Is.False);
            Assert.That(final.Candidate.Payload.Ledger.LineageId, Is.EqualTo(paid.LineageId));

            var ledger = final.Candidate.Payload.Ledger;
            if (compact)
            {
                Assert.That(ledger.Receipts, Is.Empty);
                Assert.That(ledger.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(receipt.Span.IntervalOrdinal));
                Assert.That(ledger.Checkpoint.ConsumedOfflineSeconds, Is.EqualTo(receipt.Span.To));
                Assert.That(ledger.Checkpoint.AutomationTotals.Single().Produced, Is.EqualTo(receipt.AutomationDeltas.Single().Produced));
                var save = new SessionProgressSave(reopened.Admission, _store, _codec);
                var replay = save.PrepareRecoveredOfflineAllocation(reopened.Binding,
                    reopened.Session.Current.Gameplay.State.Stamp, final, receipt.Span.IntervalOrdinal, reopened.Policy);
                Assert.That(replay.Error.Code, Is.EqualTo("RetiredInterval"));
            }
            else
            {
                var retainedReceipt = ledger.Receipts.Single();
                Assert.That(retainedReceipt.GenerationId, Is.EqualTo(receipt.GenerationId));
                Assert.That(retainedReceipt.Span.From, Is.EqualTo(receipt.Span.From));
                Assert.That(retainedReceipt.Span.To, Is.EqualTo(receipt.Span.To));
                var interval = ledger.Intervals.Single();
                var approved = interval.Spans.Single(span => span.Disposition == ProgressSaveLedger.DispositionKind.Approved);
                Assert.That(approved.RawFrom, Is.EqualTo(receipt.Span.From));
                Assert.That(approved.RawTo, Is.EqualTo(receipt.Span.To));
                Assert.That(interval.Consumed, Is.EqualTo(receipt.Span.To));
            }
        }

        [TestCase(false, "StorageRecoveryEvidenceHeld")]
        [TestCase(true, "StorageObservationChanged")]
        public void PruningRequiresTheOriginalVerifiedInventory(bool changed, string code)
        {
            var source = Source();
            var first = SeedSettlement(source);
            var owner = first.Candidate.Header.Owner;
            Rotate(source, '4');
            Rotate(source, '5');
            var basis = ReadVerified(new Scenario(source));
            var expected = basis.Observation.Directory.PublicationEvidence;
            if (changed)
            {
                var record = expected.Single(row => row.Candidate.Version == basis.ReadVersion);
                File.Delete(RecordPaths(owner).Single(path =>
                    Path.GetFileName(path).StartsWith("publication-v1." + NameVersion(record.Candidate), StringComparison.Ordinal)));
            }
            var originalRecords = RecordPaths(owner).ToArray();
            var current = File.ReadAllBytes(Path.Combine(Slot(owner), "progress.json"));
            var previous = File.ReadAllBytes(Path.Combine(Slot(owner), "progress.last-good.json"));

            var result = PublishRaw(Successor(basis.Candidate, '6'), changed ? expected : null);

            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
            CollectionAssert.AreEquivalent(originalRecords, RecordPaths(owner));
            CollectionAssert.AreEqual(current, File.ReadAllBytes(Path.Combine(Slot(owner), "progress.json")));
            CollectionAssert.AreEqual(previous, File.ReadAllBytes(Path.Combine(Slot(owner), "progress.last-good.json")));
        }

        private RecoveryResult SeedSettlement(ProgressSaveSource source)
        {
            var game = new Scenario(source);
            var genesis = Running(source);
            var owner = game.Binding.Owner;
            var lease = Valid(_store.AcquireLease(new StorageOperation(owner, Guid.NewGuid())));
            try
            {
                File.WriteAllBytes(Path.Combine(Slot(owner), "progress.json"), Valid(_codec.Encode(genesis)));
            }
            finally
            {
                Assert.That(_store.ReleaseLease(lease).Status, Is.EqualTo(StorageMutationStatus.Applied));
            }
            Assert.That(PublishRaw(OfflineHistoryCompactionTests.Completed(game, source)).Status, Is.EqualTo(StorageMutationStatus.Applied));
            return ReadVerified(game);
        }

        private RecoveryResult ReadVerified(Scenario game)
        {
            var restore = new SessionProgressRestore(game.Admission, _store, _codec);
            var preparation = Valid(restore.Begin(game.Binding, game.Binding.Owner, "verify retained history"));
            var basis = Valid(restore.ReadProductStartup(preparation));
            Assert.That(basis.Status, Is.EqualTo(Decision.ReadReady));
            Valid(restore.Apply(preparation));
            return basis;
        }

        private void Rotate(ProgressSaveSource source, char generation)
        {
            var game = new Scenario(source);
            var basis = ReadVerified(game);
            var operation = new StorageOperation(game.Binding.Owner, Guid.NewGuid());
            var writer = new ProgressSaveWritePreparation(_store, _codec);
            var current = basis.File.Read.State;
            var previous = basis.Observation.Files.Single(row => row.File.Equals(StorageFileId.PreviousNormal)).Read.State;
            var request = new Request(operation, game.Binding, StoragePublishMode.Rotate, basis, current, previous,
                Successor(basis.Candidate, generation));
            var preparation = writer.Prepare(request, source, true, active => ReferenceEquals(active, operation), EvidenceState.Clear);
            Assert.That(preparation.Diagnostic, Is.Null);
            var staged = writer.Stage(preparation.Candidate);
            Assert.That(staged.Diagnostic, Is.Null);
            var ready = writer.ConfirmForPublication(staged.Verified, _ => new WriteContext(game.Binding, game.Binding.Owner, source, true, EvidenceState.Clear));
            Assert.That(ready.Diagnostic, Is.Null);
            var published = writer.Publish(ready.Ready);
            var outcome = writer.FinalizePublication(writer.VerifyPublication(published));
            Assert.That(outcome.Status, Is.EqualTo(PublicationStatus.WriteConfirmed), outcome.Diagnostic == null ? null : outcome.Diagnostic.Code);
        }

        private StorageMutationResult PublishRaw(ProgressSaveEnvelope candidate,
            IReadOnlyList<StoragePublicationEvidence> expected = null)
        {
            var operation = new StorageOperation(candidate.Header.Owner, Guid.NewGuid());
            var lease = Valid(_store.AcquireLease(operation));
            try
            {
                var current = Valid(_store.Read(operation, StorageFileId.Current)).State;
                var previous = Valid(_store.Read(operation, StorageFileId.PreviousNormal)).State;
                Assert.That(_store.CreateTemporary(lease, Valid(_codec.Encode(candidate))).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var staged = Valid(_store.Read(operation, StorageFileId.Temporary(operation.OperationId))).State;
                return _store.Publish(lease, new StoragePublishRequest(operation, StoragePublishMode.Rotate, current, previous, staged,
                    retainHistoryEvidence: true, expectedRotationHistory: expected));
            }
            finally
            {
                _store.ReleaseLease(lease);
            }
        }

        private string Slot(ProgressSaveKey owner) => Path.Combine(_root, "saves", owner.GameId, owner.SlotId);
        private string[] RecordPaths(ProgressSaveKey owner) => Directory.GetFiles(Slot(owner), "publication-v1.*");
        private static string NameVersion(StorageFileState state) => state.Version.TrimEnd('=').Replace('+', '-').Replace('/', '_');

        internal sealed class PublicationBackend : IContextualProgressSaveFilePublication
        {
            internal int HistoryRotations { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) =>
                StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.DirectorySync;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                var template = AndroidProgressSavePublicationTests.Context();
                var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
                native.RemoveFile(template.TemporaryName);
                native.PutFile(context.TemporaryName);
                if (context.Request.Current.Exists) { native.PutFile(context.CurrentName); }
                if (context.Request.PreviousNormal.Exists) { native.PutFile(context.PreviousNormalName); }
                string evidenceName = context.PublicationEvidenceName;
                if (evidenceName != null) { native.PutFile(evidenceName); }
                native.BeforeSlotChange = _ =>
                {
                    if (native.SlotChanges.Count == 0)
                    {
                        if (evidenceName != null)
                        {
                            Assert.That(native.SlotSyncs, Is.GreaterThanOrEqualTo(3));
                            string record = Path.Combine(context.OwnerDirectory, evidenceName);
                            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(context.OwnerDirectory, context.TemporaryName)), File.ReadAllBytes(record));
                        }
                        // Mirror the native double's ordered renames in the isolated real store.
                        Replace(context, context.TemporaryName, context.CurrentName);
                    }
                    else { Replace(context, context.RotationCopyName, context.PreviousNormalName); }
                };
                var androidContext = new ProgressSaveFilePublicationContext(template.RootDirectory, template.OwnerDirectory,
                    context.Operation, context.Request, context.CurrentName, context.PreviousNormalName, context.TemporaryName,
                    context.QuarantineName, context.ConfirmationEntries, context.CheckBeforeMutation, context.RotationCopyName, () =>
                    {
                        var prepared = context.PrepareRotationCopy();
                        if (prepared.IsValid) { native.PutFile(context.RotationCopyName); }
                        return prepared;
                    }, context.CheckRotationCurrent, context.CheckRotationBackup, context.PublicationEvidenceName);
                var result = new AndroidProgressSavePublication(native).Publish(androidContext);
                if (result.Status == StorageMutationStatus.Applied && evidenceName != null) { HistoryRotations++; }
                return result;
            }

            private static void Replace(ProgressSaveFilePublicationContext context, string source, string destination)
            {
                string path = Path.Combine(context.OwnerDirectory, source);
                File.Copy(path, Path.Combine(context.OwnerDirectory, destination), overwrite: true);
                File.Delete(path);
            }
        }
    }
}
