using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.GameSessionTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductRestartTests
    {
        internal const string PrimaryGame = "game-0003";
        internal const string PrimarySlot = "slot-0001";
        internal const string CurrentFile = "progress.json";
        internal const string BackupFile = "progress.last-good.json";
        private const long ElapsedMilliseconds = 1500;
        private const long SavedUtc = 1000000000 + ElapsedMilliseconds * TimeSpan.TicksPerMillisecond;
        internal const long SettlementUtc = SavedUtc + 4 * TimeSpan.TicksPerSecond;
        private string _root;
        private IContextualProgressSaveFilePublication _publication;

        [SetUp]
        public void SetUp() => SetUpStorage(null);

        internal void SetUpStorage(IContextualProgressSaveFilePublication publication)
        {
            _root = Path.Combine(Path.GetTempPath(), "MorakMorak-Restart-" + Guid.NewGuid().ToString("N"));
            _publication = publication;
            var store = CreateStorage();
            var owner = Valid(ProgressSaveKey.Create(PrimaryGame, PrimarySlot));
            const StorageGuarantees required = StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;
            var available = store.GetCapabilities(owner) & required;
            if (_publication != null)
            {
                Assert.That(available, Is.EqualTo(required));
            }
            else if (available != required)
            {
                Assert.Ignore("Product save publication requires a local NTFS directory on Windows.");
            }
        }

        private ProgressSaveFileStore CreateStorage() => _publication == null ? new ProgressSaveFileStore(_root)
            : ProgressSaveFileStore.CreateWithPublicationContext(_root, _publication);

        [TearDown]
        public void TearDown()
        {
            if (_root != null && Directory.Exists(_root))
            {
                string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Assert.That(Path.GetDirectoryName(Path.GetFullPath(_root)), Is.EqualTo(temp).IgnoreCase);
                Assert.That(Path.GetFileName(_root), Does.StartWith("MorakMorak-Restart-"));
                Directory.Delete(_root, recursive: true);
            }
        }

        [Test]
        public void ANewProductRestoresTheConfirmedProgressAndSettlementBaseline()
        {
            var written = SavePrimaryProgress(out var closedBinding);
            var currentBytes = File.ReadAllBytes(FilePath(written.Header.Owner, CurrentFile));
            var backupBytes = File.ReadAllBytes(FilePath(written.Header.Owner, BackupFile));
            var data = NewProduct(PrimaryGame, PrimarySlot, "restart");
            using (data.Controller)
            {
                var reopened = Valid(Inspect(data));
                var basis = reopened.StartupProgress.Basis;
                var ledger = basis.Candidate.Payload.Ledger;
                Assert.That(basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.ReadReady));
                Assert.That(data.Controller.PendingStartup, Is.Null);
                Assert.That(reopened.StartupProgress.InitialSave, Is.Null);
                Assert.That(reopened.Binding, Is.Not.SameAs(closedBinding));
                Assert.That(data.Target.Current, Is.SameAs(reopened.Binding));
                AssertProgress(reopened.Binding.Current);
                Assert.That(reopened.Binding.Current.LastCompletedReceipt, Is.EqualTo(written.Payload.Time.LastCompletedReceipt));
                Assert.That(ledger.GenerationSequence, Is.EqualTo(2));
                Assert.That(ledger.LineageId, Is.EqualTo(written.Payload.Ledger.LineageId));
                Assert.That(ledger.GenerationId, Is.EqualTo(written.Payload.Ledger.GenerationId));
                Assert.That(ledger.ParentGenerationId, Is.EqualTo(written.Payload.Ledger.ParentGenerationId));
                var opening = ledger.Intervals.Single();
                Assert.That(opening.Start.BoundaryId, Is.EqualTo(written.Payload.Ledger.Intervals.Single().Start.BoundaryId));
                Assert.That(opening.Start.UtcTicks, Is.EqualTo(SavedUtc));
                Assert.That(opening.End, Is.Null);
                Assert.That(opening.Consumed, Is.EqualTo(ExactValue.Zero));
                Assert.That(ledger.Receipts, Is.Empty);
                CollectionAssert.AreEqual(currentBytes, File.ReadAllBytes(FilePath(reopened.ProgressOwner, CurrentFile)));
                CollectionAssert.AreEqual(backupBytes, File.ReadAllBytes(FilePath(reopened.ProgressOwner, BackupFile)));
            }
        }

        [TestCase(PrimaryGame, "slot-0002")]
        [TestCase("game-0004", PrimarySlot)]
        public void StartingAndSavingAnotherOwnerPreservesTheOriginalSlot(string game, string slot)
        {
            var original = SavePrimaryProgress(out _);
            var source = original.Header.Owner;
            var target = Valid(ProgressSaveKey.Create(game, slot));
            var sourceCurrent = File.ReadAllBytes(FilePath(source, CurrentFile));
            var sourceBackup = File.ReadAllBytes(FilePath(source, BackupFile));

            var other = NewProduct(game, slot, "other-owner");
            using (other.Controller)
            {
                var fresh = StartEmpty(other, target);
                Assert.That(fresh.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.NoData));
                Assert.That(fresh.Binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                Assert.That(fresh.Binding.Current.Gameplay.State.Automations.All(row => row.Owned.IsZero), Is.True);
                Assert.That(File.Exists(FilePath(target, CurrentFile)), Is.False);
                Success(ProductCompositionTestData.Tap(fresh, 0));
                Success(fresh.Binding.Tick());
                var saved = ConfirmedSave(fresh.Binding);
                Assert.That(saved.Header.Owner.CheckOwner(target), Is.Null);
                Assert.That(saved.Payload.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(saved.Payload.Ledger.GenerationSequence, Is.EqualTo(1));
                Assert.That(saved.Payload.Ledger.LineageId, Is.Not.EqualTo(original.Payload.Ledger.LineageId));
                Assert.That(File.Exists(FilePath(target, CurrentFile)), Is.True);
                Assert.That(File.Exists(FilePath(target, BackupFile)), Is.False);
            }

            CollectionAssert.AreEqual(sourceCurrent, File.ReadAllBytes(FilePath(source, CurrentFile)));
            CollectionAssert.AreEqual(sourceBackup, File.ReadAllBytes(FilePath(source, BackupFile)));
            var data = NewProduct(PrimaryGame, PrimarySlot, "original-owner");
            using (data.Controller)
            {
                var reopened = Valid(Inspect(data));
                AssertProgress(reopened.Binding.Current);
                Assert.That(reopened.StartupProgress.Basis.Candidate.Payload.Ledger.GenerationId,
                    Is.EqualTo(original.Payload.Ledger.GenerationId));
            }
        }

        [Test]
        public void IndependentlyConfirmedSettlementRestoresWithoutAnotherPaymentOnRepeatedResume()
        {
            var confirmed = SaveAndSettlePrimaryProgress();
            var data = NewProduct(PrimaryGame, PrimarySlot, "verified-restart");
            data.Clock.Utc = SettlementUtc;
            using (data.Controller)
            using (var product = Valid(PrototypeProductComposition.Prepare(data.Profile, data.Graph, data.Registry, data.Configuration,
                data.Policy, CreateClock(data), data.ProgressPolicies, data.SlotId, data.ProgressStorage, new ProgressSaveAdmission())))
            {
                var progress = product.Progress;
                var restore = progress.Restore;
                var preparation = Valid(restore.Begin(progress.Binding, product.ProgressOwner, "restore independently confirmed settlement"));
                var basis = Valid(restore.Read(preparation, (file, state, _) =>
                {
                    var witnessed = confirmed.Observation.Files.Single(row => row.File.Equals(file));
                    Assert.That(state.Version, Is.EqualTo(witnessed.Read.State.Version));
                    return FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                        new ProgressSaveStorageObserver.Evidence(confirmed.Observation.Target, witnessed.Original));
                }));
                Assert.That(basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.ReadReady));
                var applied = Valid(restore.Apply(preparation));
                var binding = product.Binding;
                Assert.That(product.ConfirmProgressBinding(), Is.True);
                Assert.That(binding.EnableProductSaving(applied, offlinePolicy: product.ProgressPolicies.Offline,
                    findOfflinePolicy: product.ProgressPolicies.FindOfflinePolicy), Is.Null);

                var paid = confirmed.Candidate.Payload;
                var restored = binding.Current;
                var ledger = basis.Candidate.Payload.Ledger;
                var receipt = ledger.Receipts.Single();
                var automation = restored.Gameplay.State.Automations.Single(row => row.ContentId == "automation-0001");
                Assert.That(restored.Gameplay.State.Balance, Is.EqualTo(N("7")));
                Assert.That(automation.Owned, Is.EqualTo(BigInteger.One));
                Assert.That(automation.PurchaseIndex, Is.EqualTo(BigInteger.One));
                Assert.That(automation.Groups.Single().Progress, Is.EqualTo(ExactValue.Create(1, 2)));
                Assert.That(restored.Gameplay.Facts.ProductionAcquired, Is.EqualTo(N("5")));
                Assert.That(restored.Simulation, Is.EqualTo(paid.Time.Simulation));
                Assert.That(restored.LastCompletedReceipt, Is.EqualTo(paid.Time.LastCompletedReceipt));
                Assert.That(ledger.GenerationId, Is.EqualTo(paid.Ledger.GenerationId));
                Assert.That(receipt.GenerationId, Is.EqualTo(paid.Ledger.Receipts.Single().GenerationId));
                Assert.That(receipt.Span.IntervalOrdinal, Is.EqualTo(paid.Ledger.Receipts.Single().Span.IntervalOrdinal));
                Assert.That(receipt.Span.From, Is.EqualTo(ExactValue.Zero));
                Assert.That(receipt.Span.To, Is.EqualTo(N("4")));
                Assert.That(ledger.Intervals.Single().Consumed, Is.EqualTo(receipt.Span.To));

                var replay = progress.PrepareRecoveredAllocation(restored.Gameplay.State.Stamp, basis, receipt.Span.IntervalOrdinal);
                ConfigurationTestData.Error(replay, "OfflineApprovalRequired");
                int payments = 0;
                binding.OfflineSettled += _ => payments++;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    Success(binding.ApplicationPause(false));
                    Success(binding.Tick());
                }
                Assert.That(binding.CaptureInput().IsValid, Is.True);
                Assert.That(payments, Is.Zero);
                Assert.That(binding.LastOfflineSettlement, Is.Null);
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(restored.Gameplay.State.Balance));
                AssertConfirmedFile(confirmed, StorageFileId.Current, CurrentFile);
                AssertConfirmedFile(confirmed, StorageFileId.PreviousNormal, BackupFile);
            }
        }

        [TestCase(0)]
        [TestCase(3)]
        public void ProductColdRestartRestoresVerifiedSettlementAfterNormalRotations(int rotations)
        {
            var confirmed = SaveAndSettlePrimaryProgress();
            var written = confirmed.Candidate;
            string settledGeneration = written.Payload.Ledger.GenerationId;
            for (int rotation = 0; rotation < rotations; rotation++)
            {
                var next = RotatePaidProgress(rotation);
                Assert.That(next.Payload.Ledger.GenerationSequence, Is.GreaterThan(written.Payload.Ledger.GenerationSequence));
                written = next;
            }

            var restart = NewProduct(PrimaryGame, PrimarySlot, "cold-verified");
            restart.Clock.Utc = SettlementUtc;
            using (restart.Controller)
            {
                var product = Valid(Inspect(restart));
                var basis = product.StartupProgress.Basis;
                var ledger = basis.Candidate.Payload.Ledger;
                var receipt = ledger.Receipts.Single();
                Assert.That(ledger.GenerationId, Is.EqualTo(written.Payload.Ledger.GenerationId));
                if (rotations != 0)
                {
                    Assert.That(ledger.GenerationId, Is.Not.EqualTo(settledGeneration));
                    Assert.That(ledger.ParentGenerationId, Is.Not.EqualTo(settledGeneration));
                }
                Assert.That(receipt.GenerationId, Is.EqualTo(settledGeneration));
                Assert.That(receipt.Span.To, Is.EqualTo(N("4")));
                Assert.That(ledger.Intervals.Single(row => row.Ordinal == receipt.Span.IntervalOrdinal).Consumed, Is.EqualTo(receipt.Span.To));
                Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Create(7 + rotations, 1)));
                int payments = 0;
                product.Binding.OfflineSettled += _ => payments++;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    Success(product.Binding.ApplicationPause(false));
                    Success(product.Binding.Tick());
                }
                Assert.That(payments, Is.Zero);
                Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(written.Payload.State.Balance));
                Assert.That(EvidenceFiles(written.Header.Owner).Count(), Is.LessThanOrEqualTo(3));
            }
        }

        [TestCase("no-evidence")]
        [TestCase("changed-evidence")]
        [TestCase("no-backup")]
        [TestCase("different-slot")]
        public void ColdRestartHoldsPaidProgressWithoutMatchingPublicationEvidence(string fault)
        {
            var confirmed = SaveAndSettlePrimaryProgress();
            var owner = confirmed.Candidate.Header.Owner;
            string backup = FilePath(owner, BackupFile);
            var evidence = EvidenceFiles(owner).Single();
            if (fault == "no-backup") { File.Delete(backup); }
            if (fault == "no-evidence") { File.Delete(evidence); }
            if (fault == "changed-evidence") { File.AppendAllText(evidence, " "); }
            if (fault == "different-slot")
            {
                var other = NewProduct(PrimaryGame, "slot-0002", "orphan-evidence");
                var otherOwner = Valid(ProgressSaveKey.Create(PrimaryGame, other.SlotId));
                var destination = FilePath(otherOwner, Path.GetFileName(evidence));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Move(evidence, destination);
                using (other.Controller)
                {
                    ConfigurationTestData.Error(Inspect(other), "StorageUnclassifiedEntries");
                    Assert.That(other.Controller.PendingStartup, Is.Null);
                }
                Assert.That(File.Exists(destination), Is.True);
            }

            for (int attempt = 0; attempt < 2; attempt++)
            {
                var data = NewProduct(PrimaryGame, PrimarySlot, "cold-restart-" + attempt);
                data.Clock.Utc = SettlementUtc;
                using (data.Controller)
                {
                    var result = Inspect(data);
                    ConfigurationTestData.Error(result, "CompatibilityReviewRequired");
                    Assert.That(result.Error.Field, Is.EqualTo("#/payload/ledger"));
                    Assert.That(data.Controller.Current, Is.Null);
                    Assert.That(data.Controller.PendingStartup, Is.Null);
                    Assert.That(data.Target.Calls, Is.Zero);
                }
                AssertConfirmedFile(confirmed, StorageFileId.Current, CurrentFile);
                if (fault == "no-backup") { Assert.That(File.Exists(backup), Is.False); }
                else { AssertConfirmedFile(confirmed, StorageFileId.PreviousNormal, BackupFile); }
            }
        }

        internal IEnumerable<string> EvidenceFiles(ProgressSaveKey owner) =>
            Directory.EnumerateFiles(Path.GetDirectoryName(FilePath(owner, CurrentFile)), "publication-v1.*");

        internal ProgressSaveEnvelope RotatePaidProgress(int rotation)
        {
            var data = NewProduct(PrimaryGame, PrimarySlot, "rotate-" + rotation);
            data.Clock.Utc = SettlementUtc;
            using (data.Controller)
            {
                var product = Valid(Inspect(data));
                var binding = product.Binding;
                Success(binding.Tick());
                for (int tick = 0; tick < 3 && !binding.CaptureInput().IsValid; tick++) { Success(binding.Tick()); }
                Success(ProductCompositionTestData.Tap(product, 0));
                Success(binding.Close());
                return ConfirmedSave(binding);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StartupReconcilesLostPublicationResponseAgainstTheObservedFilePair(bool replaceBeforeFailure)
        {
            var opening = SavePrimaryProgress(out _);
            var owner = opening.Header.Owner;
            string currentPath = FilePath(owner, CurrentFile);
            byte[] openingBytes = File.ReadAllBytes(currentPath);
            var publication = new InterruptedRotation(replaceBeforeFailure);
            var writer = NewProduct(PrimaryGame, PrimarySlot, "interrupted-rotation");
            writer.ProgressStorage = new ProgressSaveFileStore(_root, publication);
            writer.Clock.Utc = SettlementUtc;
            using (writer.Controller)
            {
                var product = Valid(Inspect(writer));
                for (int step = 0; step < 3 && publication.Calls == 0; step++) { Success(product.Binding.Tick()); }
                Assert.That(publication.Calls, Is.EqualTo(1));
                Assert.That(product.Binding.LastOfflineSettlement, Is.Null);
                Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(opening.Payload.State.Balance));
            }

            CollectionAssert.AreEqual(publication.SealedBytes, File.ReadAllBytes(EvidenceFiles(owner).Single()));
            var reader = NewProduct(PrimaryGame, PrimarySlot, "after-interruption");
            reader.Clock.Utc = SettlementUtc;
            using (reader.Controller)
            {
                var result = Inspect(reader);
                if (replaceBeforeFailure)
                {
                    var restored = Valid(result);
                    CollectionAssert.AreEqual(publication.SealedBytes, File.ReadAllBytes(currentPath));
                    CollectionAssert.AreEqual(openingBytes, File.ReadAllBytes(FilePath(owner, BackupFile)));
                    Assert.That(restored.Binding.Current.Gameplay.State.Balance, Is.EqualTo(N("7")));
                    int payments = 0;
                    restored.Binding.OfflineSettled += _ => payments++;
                    Success(restored.Binding.Tick());
                    Assert.That(payments, Is.Zero);
                }
                else
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(reader.Controller.Current, Is.Null);
                    CollectionAssert.AreEqual(openingBytes, File.ReadAllBytes(currentPath));
                }
            }
        }

        private sealed class InterruptedRotation : IProgressSaveFilePublication
        {
            private readonly bool _replace;

            internal InterruptedRotation(bool replace) { _replace = replace; }
            internal int Calls { get; private set; }
            internal byte[] SealedBytes { get; private set; }

            public StorageGuarantees GetCapabilities(string directory) =>
                StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup;

            public void MoveNew(string temporary, string current) => File.Move(temporary, current);

            public void ReplaceExisting(string temporary, string current, string backup)
            {
                Calls++;
                SealedBytes = File.ReadAllBytes(temporary);
                string evidence = Directory.EnumerateFiles(Path.GetDirectoryName(current), "publication-v1.*").Single();
                CollectionAssert.AreEqual(SealedBytes, File.ReadAllBytes(evidence));
                if (_replace) { File.Replace(temporary, current, backup); }
                throw new IOException("Publication response lost.");
            }
        }

        internal ProgressSaveRecovery.Result SaveAndSettlePrimaryProgress()
        {
            var opening = SavePrimaryProgress(out _);
            var data = NewProduct(PrimaryGame, PrimarySlot, "settlement-restart");
            data.Clock.Utc = SettlementUtc;
            using (data.Controller)
            {
                var reopened = Valid(Inspect(data));
                var binding = reopened.Binding;
                AssertProgress(binding.Current);
                ConfigurationTestData.Error(binding.CaptureInput(), "OfflineSettlementRequired");
                int payments = 0;
                binding.OfflineSettled += _ => payments++;
                for (int step = 0; step < 3 && binding.LastOfflineSettlement == null; step++)
                {
                    Success(binding.Tick());
                }

                var settlement = binding.LastOfflineSettlement;
                Assert.That(settlement, Is.Not.Null);
                Assert.That(binding.LastOfflineDiagnostic, Is.Null);
                Assert.That(settlement.ReleaseDiagnostic, Is.Null);
                Assert.That(settlement.Acquired, Is.EqualTo(N("4")));
                Assert.That(payments, Is.EqualTo(1));
                Assert.That(binding.Current.Gameplay.State.Balance, Is.EqualTo(N("7")));
                Assert.That(settlement.Basis.Candidate.Payload.Ledger.ParentGenerationId, Is.EqualTo(opening.Payload.Ledger.GenerationId));
                Assert.That(settlement.Receipt.Span.IntervalOrdinal, Is.EqualTo(opening.Payload.Ledger.Intervals.Single().Ordinal));
                // Close before the following tick completes the offline pump, so no new close boundary rotates the verified pair.
                Success(binding.Close());
                AssertConfirmedFile(settlement.Basis, StorageFileId.Current, CurrentFile);
                AssertConfirmedFile(settlement.Basis, StorageFileId.PreviousNormal, BackupFile);
                return settlement.Basis;
            }
        }

        private void AssertConfirmedFile(ProgressSaveRecovery.Result basis, StorageFileId role, string fileName)
        {
            var confirmed = basis.Observation.Files.Single(row => row.File.Equals(role));
            CollectionAssert.AreEqual(confirmed.Read.CopyBytes(), File.ReadAllBytes(FilePath(basis.Candidate.Header.Owner, fileName)));
        }

        private ProgressSaveEnvelope SavePrimaryProgress(out SessionLifecycleBinding closedBinding)
        {
            var data = NewProduct(PrimaryGame, PrimarySlot, "first-run");
            data.Clock.Utc = SavedUtc - ElapsedMilliseconds * TimeSpan.TicksPerMillisecond;
            using (data.Controller)
            {
                var first = StartEmpty(data, Valid(ProgressSaveKey.Create(PrimaryGame, PrimarySlot)));
                var binding = first.Binding;
                Success(binding.Tick());
                var initial = ConfirmedSave(binding);
                Assert.That(initial.Payload.Ledger.GenerationSequence, Is.EqualTo(1));
                var initialBytes = File.ReadAllBytes(FilePath(first.ProgressOwner, CurrentFile));

                for (int sequence = 0; sequence < 12; sequence++)
                {
                    Success(ProductCompositionTestData.Tap(first, sequence));
                }
                Success(ProductCompositionTestData.Buy(first, 12));
                data.Clock.Counter = ElapsedMilliseconds;
                data.Clock.Utc = SavedUtc;
                Success(binding.Tick());
                AssertProgress(binding.Current);

                Success(binding.Close());
                closedBinding = binding;
                var saved = ConfirmedSave(binding);
                Assert.That(saved.Payload.Ledger.GenerationSequence, Is.EqualTo(2));
                Assert.That(saved.Payload.Ledger.ParentGenerationId, Is.EqualTo(initial.Payload.Ledger.GenerationId));
                CollectionAssert.AreEqual(initialBytes, File.ReadAllBytes(FilePath(first.ProgressOwner, BackupFile)));
                return saved;
            }
        }

        internal ProductCompositionTestData NewProduct(string game, string slot, string clockEpoch)
        {
            var data = new ProductCompositionTestData { SlotId = slot, ProgressStorage = CreateStorage() };
            data.Clock.Epoch = clockEpoch;
            data.Clock.Utc = SavedUtc;
            if (game != PrimaryGame)
            {
                data.Registry = data.Registry.Replace("\"entries\": [", "\"entries\": [{\"id\":\"game-0004\",\"scope\":\"product\",\"status\":\"active\"},");
                data.Configuration = data.Configuration.Replace(PrimaryGame, game);
            }
            return data;
        }

        internal static FeatureValidationResult<PrototypeProductComposition> Inspect(ProductCompositionTestData data)
        {
            return data.Controller.InspectStartup(data.Profile, data.Graph, data.Registry, data.Configuration, data.Policy,
                CreateClock(data), data.ProgressPolicies, data.SlotId, data.ProgressStorage);
        }

        private static StopwatchClockSource CreateClock(ProductCompositionTestData data) =>
            new StopwatchClockSource(data.Clock.Epoch, () => data.Clock.Counter, () => data.Clock.Frequency, () => data.Clock.Utc);

        private static PrototypeProductComposition StartEmpty(ProductCompositionTestData data, ProgressSaveKey owner)
        {
            ConfigurationTestData.Error(Inspect(data), "ProductStartupChoiceRequired");
            var choice = data.Controller.PendingStartup;
            Assert.That(choice.Kind, Is.EqualTo(PrototypeProductController.StartupChoiceKind.NewGame));
            Assert.That(choice.Owner.CheckOwner(owner), Is.Null);
            return Valid(data.Controller.ConfirmStartup(choice));
        }

        private static ProgressSaveEnvelope ConfirmedSave(SessionLifecycleBinding binding)
        {
            Assert.That(binding.LastSaveDiagnostic, Is.Null);
            Assert.That(binding.LastSaveOutcome, Is.Not.Null);
            Assert.That(binding.LastSaveOutcome.Status, Is.EqualTo(ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed));
            return binding.LastSaveOutcome.Finalization.Verification.VerifiedCurrent;
        }

        private static void AssertProgress(SessionReadSnapshot snapshot)
        {
            var state = snapshot.Gameplay.State;
            var facts = snapshot.Gameplay.Facts;
            var automation = state.Automations.Single(row => row.ContentId == "automation-0001");
            Assert.That(state.Balance, Is.EqualTo(N("3")));
            Assert.That(automation.Owned, Is.EqualTo(BigInteger.One));
            Assert.That(automation.PurchaseIndex, Is.EqualTo(BigInteger.One));
            Assert.That(automation.Groups.Single().Progress, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(facts.Automations.Single(row => row.ContentId == automation.ContentId).Purchases, Is.EqualTo(BigInteger.One));
            Assert.That(facts.ProductionAcquired, Is.EqualTo(ExactValue.One));
            Assert.That(snapshot.ActivePlay, Is.EqualTo(ExactValue.Create(3, 2)));
            Assert.That(snapshot.Simulation, Is.EqualTo(ExactValue.Create(3, 2)));
        }

        internal string FilePath(ProgressSaveKey owner, string file) =>
            Path.Combine(_root, "saves", owner.GameId, owner.SlotId, file);
    }
}
