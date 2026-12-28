using System;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductStartupTests
    {
        [Test]
        public void EmptySlotWaitsForItsOwnOneTimeApproval()
        {
            var test = new Fixture();
            using (test.Data.Controller)
            {
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var choice = test.Data.Controller.PendingStartup;
                Assert.That(choice.Kind, Is.EqualTo(PrototypeProductController.StartupChoiceKind.NewGame));
                Assert.That(choice.Owner.SlotId, Is.EqualTo(test.Data.SlotId));
                Assert.That(test.Data.Target.Calls, Is.Zero);
                Assert.That(test.Data.Controller.Current, Is.Null);
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                Assert.That(test.Data.Controller.PendingStartup, Is.SameAs(choice));

                var product = Valid(test.Data.Controller.ConfirmStartup(choice));
                Assert.That(product.StartupProgress.InitialSave, Is.Not.Null);
                Assert.That(product.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.NoData));
                Assert.That(test.Data.Target.Current, Is.SameAs(product.Binding));
                Assert.That(test.Data.Target.Calls, Is.EqualTo(1));
                Assert.That(test.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
                Assert.That(test.Port.Stored(StorageFileId.PreviousNormal).State.Exists, Is.False);
                Assert.That(choice.ReadVersion, Is.Null);
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(choice), "LiveConfigurationChangeNotSupported");
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void NormalStartupRestoresBeforeTheFirstHostAttachment(int generation)
        {
            var test = new Fixture();
            var bytes = test.PutSaves(generation);
            test.Data.Target.OnAttach = () =>
            {
                Assert.That(test.Data.Target.Candidate.Current.Gameplay.State.Balance, Is.EqualTo(N("3")));
                Assert.That(test.Data.Controller.Current, Is.Null);
            };
            using (test.Data.Controller)
            {
                var product = Valid(test.Inspect());
                Assert.That(product.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.ReadReady));
                Assert.That(product.StartupProgress.Basis.Candidate.Payload.Ledger.GenerationSequence, Is.EqualTo(generation));
                Assert.That(product.StartupProgress.InitialSave, Is.Null);
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                Assert.That(test.Data.Target.Calls, Is.EqualTo(1));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PreviousNormalIsAnExplicitVersionBoundChoice(bool changeBackup)
        {
            var test = new Fixture();
            var bytes = test.PutSaves(1, StorageFileId.PreviousNormal);
            var corrupt = new byte[] { 255 };
            test.Port.Put(StorageFileId.Current, corrupt);
            using (test.Data.Controller)
            {
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var choice = test.Data.Controller.PendingStartup;
                Assert.That(choice.Kind, Is.EqualTo(PrototypeProductController.StartupChoiceKind.PreviousNormal));
                Assert.That(choice.ReadVersion, Is.EqualTo(test.Port.Stored(StorageFileId.PreviousNormal).State.Version));
                Assert.That(test.Data.Target.Calls, Is.Zero);
                if (changeBackup) { test.Port.Put(StorageFileId.PreviousNormal, new byte[] { 248 }); }
                var applied = test.Data.Controller.ConfirmStartup(choice);
                if (changeBackup)
                {
                    Assert.That(applied.IsValid, Is.False);
                    Assert.That(test.Data.Controller.Current, Is.Null);
                    Assert.That(test.Data.Target.Calls, Is.Zero);
                }
                else
                {
                    var product = Valid(applied);
                    Assert.That(product.StartupProgress.Basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.BackupReady));
                    Assert.That(product.StartupProgress.Basis.WriteBlock, Is.Not.Null);
                    CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
                }
                CollectionAssert.AreEqual(corrupt, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PartialTemporaryAllowsOnlyVerifiedCurrentAndRetainsAllEvidence(bool damagedCurrent)
        {
            var test = new Fixture();
            test.PutSaves(1, damagedCurrent ? StorageFileId.PreviousNormal : StorageFileId.Current);
            if (damagedCurrent) { test.Port.Put(StorageFileId.Current, new byte[] { (byte)'{' }); }
            var temporary = StorageFileId.Temporary(Guid.NewGuid());
            test.Port.Put(temporary, new byte[] { (byte)'{' });
            var current = test.Port.Stored(StorageFileId.Current);
            var backup = test.Port.Stored(StorageFileId.PreviousNormal);
            var residual = test.Port.Stored(temporary);
            int publishes = 0;
            test.Port.PublishOverride = (_, _) =>
            {
                publishes++;
                return StorageMutationResult.NotApplied(new FeatureDiagnostic("UnexpectedPublication", "storage.publish"));
            };
            using (test.Data.Controller)
            {
                var inspection = test.Inspect();
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                if (damagedCurrent)
                {
                    ConfigurationTestData.Error(inspection, "StorageRecoveryEvidenceHeld");
                    Assert.That(inspection.Error.Field, Is.EqualTo("storage.temporary"));
                    Assert.That(test.Data.Controller.Current, Is.Null);
                    Assert.That(test.Data.Target.Calls, Is.Zero);
                }
                else
                {
                    var product = Valid(inspection);
                    var basis = product.StartupProgress.Basis;
                    Assert.That(basis.Status, Is.EqualTo(ProgressSaveRecovery.Decision.ReadReady));
                    Assert.That(basis.ReadVersion, Is.EqualTo(current.State.Version));
                    Assert.That(basis.Candidate.Payload.Ledger.GenerationSequence, Is.EqualTo(1));
                    Assert.That(product.Binding.Current.Gameplay.State.Balance, Is.EqualTo(N("3")));
                    Assert.That(test.Data.Target.Calls, Is.EqualTo(1));
                    Assert.That(basis.WriteBlock.Code, Is.EqualTo("StorageMaintenanceRequired"));
                    Assert.That(product.Binding.LastSaveDiagnostic.Code, Is.EqualTo("StorageMaintenanceRequired"));
                    test.Data.Clock.Counter = 30000;
                    GameSessionTestData.Success(product.Binding.Tick());
                    Assert.That(product.Binding.LastSaveOutcome, Is.Null);
                    Assert.That(product.Binding.LastOfflineSettlement, Is.Null);
                }
            }
            Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
            Assert.That(test.Port.Stored(temporary), Is.SameAs(residual));
            Assert.That(test.Port.CleanupCalls, Is.Zero);
            Assert.That(publishes, Is.Zero);
        }

        [Test]
        public void IndividuallyValidFilesFromDifferentBranchesNeverOpenAStartupChoice()
        {
            var test = new Fixture();
            test.PutSaves(2);
            test.PutSaves(1, StorageFileId.PreviousNormal);
            var current = test.Port.Stored(StorageFileId.Current);
            var backup = test.Port.Stored(StorageFileId.PreviousNormal);
            using (test.Data.Controller)
            {
                var inspection = test.Inspect();
                ConfigurationTestData.Error(inspection, "InconsistentSaveHistory");
                Assert.That(inspection.Error.Field, Is.EqualTo("storage.previousNormal"));
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                Assert.That(test.Data.Controller.Current, Is.Null);
                Assert.That(test.Data.Target.Calls, Is.Zero);
            }
            Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(current));
            Assert.That(test.Port.Stored(StorageFileId.PreviousNormal), Is.SameAs(backup));
        }

        [TestCase("corrupt")]
        [TestCase("temporary")]
        [TestCase("unavailable")]
        [TestCase("wrong-source")]
        [TestCase("missing-predecessor")]
        [TestCase("apply-clock")]
        [TestCase("no-atomic-create")]
        public void HeldSlotNeverOffersNewGameOrPublishes(string fault)
        {
            var test = new Fixture();
            if (fault == "corrupt") { test.Port.Put(StorageFileId.Current, new byte[] { 255 }); }
            if (fault == "temporary") { test.Port.Put(StorageFileId.Temporary(Guid.NewGuid()), new byte[] { 255 }); }
            if (fault == "unavailable") { test.Port.Fault = "directory"; }
            if (fault == "wrong-source")
            {
                test.PutSaves(1);
                test.Data.Configuration = test.Data.Configuration.Replace("\"contentRevision\": 3", "\"contentRevision\": 4");
            }
            if (fault == "missing-predecessor")
            {
                test.PutSaves(2);
                test.Port.Remove(StorageFileId.PreviousNormal);
            }
            if (fault == "apply-clock")
            {
                test.PutSaves(1);
                test.Data.Clock.OnRead = () =>
                {
                    if (test.Data.Clock.Reads == 2) { test.Data.Clock.MonotonicError = "InjectedRestoreAnchorFailure"; }
                };
            }
            if (fault == "no-atomic-create") { test.Port.Capabilities &= ~StorageGuarantees.AtomicCreate; }
            var before = test.Port.Stored(StorageFileId.Current);
            using (test.Data.Controller)
            {
                Assert.That(test.Inspect().IsValid, Is.False);
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                Assert.That(test.Data.Controller.Current, Is.Null);
                Assert.That(test.Data.Target.Calls, Is.Zero);
                Assert.That(test.Port.Stored(StorageFileId.Current), Is.SameAs(before));
            }
        }

        [Test]
        public void FileAppearanceInvalidatesEmptyOfferAndDisposalReleasesAdmission()
        {
            var test = new Fixture();
            var bytes = test.CreateSaves(1);
            using (test.Data.Controller)
            {
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var empty = test.Data.Controller.PendingStartup;
                test.Port.Put(StorageFileId.Current, bytes);
                Assert.That(test.Data.Controller.ConfirmStartup(empty).IsValid, Is.False);
                Assert.That(test.Data.Target.Calls, Is.Zero);
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(empty), "ProductStartupChoiceStale");
                Valid(test.Inspect());
                Assert.That(test.Data.Target.Calls, Is.EqualTo(1));
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [Test]
        public void FailedHostAttachmentPreservesFilesAndAllowsFreshRestore()
        {
            var test = new Fixture();
            var bytes = test.PutSaves(1);
            using (test.Data.Controller)
            {
                test.Data.Target.Failure = "HostNotReady";
                ConfigurationTestData.Error(test.Inspect(), "HostNotReady");
                Assert.That(test.Data.Target.Candidate.IsActive, Is.False);
                Assert.That(test.Data.Controller.Current, Is.Null);
                test.Data.Target.Failure = null;
                Assert.That(Valid(test.Inspect()).Binding.IsActive, Is.True);
                CollectionAssert.AreEqual(bytes, test.Port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        [Test]
        public void CancelledChoiceCannotApproveReplacementAndMissingPortCannotOfferNewGame()
        {
            var test = new Fixture();
            using (test.Data.Controller)
            {
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                var cancelled = test.Data.Controller.PendingStartup;
                Assert.That(test.Data.Controller.CancelStartup(cancelled), Is.True);
                ConfigurationTestData.Error(test.Inspect(), "ProductStartupChoiceRequired");
                ConfigurationTestData.Error(test.Data.Controller.ConfirmStartup(cancelled), "ProductStartupChoiceStale");
                Assert.That(test.Data.Target.Calls, Is.Zero);
                Assert.That(test.Data.Controller.CancelStartup(test.Data.Controller.PendingStartup), Is.True);
                test.Data.ProgressStorage = null;
                ConfigurationTestData.Error(test.Inspect(), "ProductStorageUnavailable");
                Assert.That(test.Data.Controller.PendingStartup, Is.Null);
            }
        }

        internal sealed class Fixture
        {
            internal readonly ProductCompositionTestData Data = new ProductCompositionTestData();
            internal readonly ProgressSaveStorageObservationTests.PortDouble Port;

            internal Fixture()
            {
                var owner = Valid(ProgressSaveKey.Create("game-0003", Data.SlotId));
                Port = new ProgressSaveStorageObservationTests.PortDouble(new StorageOperation(owner, Guid.NewGuid()))
                {
                    AcceptFreshOperation = true,
                    Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
                        | StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup
                };
                Data.ProgressStorage = Port;
            }

            internal FeatureValidationResult<PrototypeProductComposition> Inspect() =>
                Data.Controller.InspectStartup(Data.Profile, Data.Graph, Data.Registry, Data.Configuration, Data.Policy, Data.Clock,
                    Data.ProgressPolicies, Data.SlotId, Data.ProgressStorage);

            internal byte[] PutSaves(int generation, StorageFileId role = null)
            {
                var bytes = CreateSaves(generation);
                Port.Put(role ?? StorageFileId.Current, bytes);
                return bytes;
            }

            internal byte[] CreateSaves(int generation)
            {
                var source = new ProductCompositionTestData { ProgressStorage = Port };
                using (source.Controller)
                {
                    var product = Valid(source.Initialize());
                    GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
                    GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 1));
                    GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 2));
                    var binding = product.Progress.Binding;
                    var capture = Valid(binding.Session.CaptureProgress(binding.Owner, binding.Source));
                    var prior = new System.Collections.Generic.List<GenerationLink>();
                    byte[] bytes = null;
                    string last = null;
                    for (int index = 1; index <= generation; index++)
                    {
                        string id = Guid.NewGuid().ToString("N");
                        var ledger = new ProgressSaveLedger(new string('a', 32), id, index, last, 1,
                            new HistoryCheckpoint(0, ExactValue.Zero, Array.Empty<ProductionDelta>(), null), prior,
                            Array.Empty<Interval>(), Array.Empty<SettlementReceipt>());
                        var envelope = new ProgressSaveEnvelope(ProgressSaveEnvelopeHeader.ForWrite(capture.Owner, capture.ContentRevision),
                            new ProgressSavePayload(capture.Provenance, capture.State, capture.Facts, capture.Time, capture.Observation,
                                capture.Lifecycle, capture.Capture, ledger));
                        if (index == generation && bytes != null) { Port.Put(StorageFileId.PreviousNormal, bytes); }
                        bytes = Valid(new ProgressSaveDocumentWriter().Encode(envelope));
                        prior.Add(new GenerationLink(id, index, last));
                        last = id;
                    }
                    return bytes;
                }
            }
        }
    }
}
