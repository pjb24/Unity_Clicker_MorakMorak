using System;
using System.IO;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductStorageSelectionTests
    {
        [TestCase(25)]
        [TestCase(37)]
        public void AndroidSelectionUsesRuntimeApiAndTheSuppliedPublication(int apiLevel)
        {
            string root = UnusedRoot();
            var owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0002"));
            var publication = new PublicationDouble();
            int reads = 0;
            int factoryCalls = 0;
            var result = PrototypeGameBootstrap.CreateProgressStorage(root, () =>
            {
                reads++;
                return apiLevel;
            }, actualApi =>
            {
                factoryCalls++;
                Assert.That(actualApi, Is.EqualTo(apiLevel));
                return publication;
            });

            var storage = Valid(result);
            Assert.That(storage.GetCapabilities(owner), Is.EqualTo(StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
                | StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync));
            Assert.That(publication.Root, Is.EqualTo(root));
            Assert.That(publication.Slot, Is.EqualTo(Path.Combine(root, "saves", owner.GameId, owner.SlotId)));
            Assert.That(reads, Is.EqualTo(1));
            Assert.That(factoryCalls, Is.EqualTo(1));
            Assert.That(Directory.Exists(root), Is.False);
        }

        [Test]
        public void EditorEntryUsesTheExistingStoreEvenWhenAndroidIsTheActiveTarget()
        {
            string root = UnusedRoot();
            var owner = Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var storage = Valid(PrototypeGameBootstrap.CreatePlatformProgressStorage(root));
            Assert.That(storage, Is.TypeOf<ProgressSaveFileStore>());
            Assert.That(storage.GetCapabilities(owner), Is.EqualTo(new ProgressSaveFileStore(root).GetCapabilities(owner)));
            Assert.That(Directory.Exists(root), Is.False);
        }

        [TestCase(24)]
        [TestCase(37)]
        public void UnsupportedAndroidRuntimeReturnsACapabilityDiagnostic(int apiLevel)
        {
            string root = UnusedRoot();
            var result = PrototypeGameBootstrap.CreateProgressStorage(root, () => apiLevel, _ => null);

            ConfigurationTestData.Error(result, "StorageCapabilityUnavailable");
            Assert.That(result.Error.Field, Is.EqualTo("bootstrap.storage.androidPublication"));
            Assert.That(result.Error.Details, Is.EqualTo("AndroidApiOrAbiUnsupported/SDK_INT=" + apiLevel));
            Assert.That(Directory.Exists(root), Is.False);
        }

        [TestCase(true, "bootstrap.storage.androidApi", "InvalidOperationException")]
        [TestCase(false, "bootstrap.storage.androidPublication", "DllNotFoundException")]
        public void AndroidLookupFailuresIdentifyTheFailingBoundary(bool failApi, string field, string details)
        {
            int factoryCalls = 0;
            var result = PrototypeGameBootstrap.CreateProgressStorage(UnusedRoot(), () =>
            {
                if (failApi) { throw new InvalidOperationException(); }
                return 37;
            }, _ =>
            {
                factoryCalls++;
                throw new DllNotFoundException();
            });

            ConfigurationTestData.Error(result, "StorageCapabilityUnavailable");
            Assert.That(result.Error.Field, Is.EqualTo(field));
            Assert.That(result.Error.Details, Is.EqualTo(details));
            Assert.That(factoryCalls, Is.EqualTo(failApi ? 0 : 1));
        }

        [Test]
        public void InvalidRootDoesNotQueryAndroid()
        {
            var result = PrototypeGameBootstrap.CreateProgressStorage("relative", () => throw new AssertionException("Unexpected API query"),
                _ => throw new AssertionException("Unexpected publication selection"));

            ConfigurationTestData.Error(result, "ProductStorageUnavailable");
            Assert.That(result.Error.Details, Is.EqualTo("InvalidStorageRoot"));
        }

        [TestCase(null, false, "internal")]
        [TestCase("progress.lock", false, "internal")]
        [TestCase("progress.json", false, "legacy")]
        [TestCase("unknown-evidence", false, "legacy")]
        [TestCase("progress.json", true, "AndroidSaveRootsConflict")]
        [TestCase("unavailable", false, "ProductStorageUnavailable")]
        public void AndroidRootSelectionPreservesExistingSaveEvidence(string legacyFile, bool internalSave, string expected)
        {
            string root = UnusedRoot();
            string legacy = Path.Combine(root, "legacy");
            string internalRoot = Path.Combine(root, "internal");
            byte[] original = { 7, 9 };
            Directory.CreateDirectory(internalRoot);
            try
            {
                string legacySlot = Path.Combine(legacy, "saves", "game-0003", "slot-0001");
                string internalSlot = Path.Combine(internalRoot, "saves", "game-0003", "slot-0001");
                if (legacyFile != "unavailable") { Directory.CreateDirectory(legacySlot); }
                if (legacyFile != null && legacyFile != "unavailable")
                {
                    File.WriteAllBytes(Path.Combine(legacySlot, legacyFile), legacyFile == "progress.lock" ? Array.Empty<byte>() : original);
                }
                if (internalSave)
                {
                    Directory.CreateDirectory(internalSlot);
                    File.WriteAllBytes(Path.Combine(internalSlot, "progress.json"), original);
                }

                var selected = PrototypeGameBootstrap.SelectAndroidProgressRoot(legacy, internalRoot);

                if (expected == "legacy" || expected == "internal")
                {
                    Assert.That(Valid(selected), Is.EqualTo(Path.Combine(root, expected)));
                }
                else { ConfigurationTestData.Error(selected, expected); }

                if (legacyFile != null && legacyFile != "unavailable")
                {
                    CollectionAssert.AreEqual(legacyFile == "progress.lock" ? Array.Empty<byte>() : original,
                        File.ReadAllBytes(Path.Combine(legacySlot, legacyFile)));
                }
                Assert.That(Directory.Exists(internalSlot), Is.EqualTo(internalSave));
                if (internalSave) { CollectionAssert.AreEqual(original, File.ReadAllBytes(Path.Combine(internalSlot, "progress.json"))); }
            }
            finally
            {
                Assert.That(Path.GetDirectoryName(root), Is.EqualTo(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)));
                Directory.Delete(root, recursive: true);
            }
        }

        private static string UnusedRoot() => Path.GetFullPath(Path.Combine(Path.GetTempPath(), "MorakMorak-StorageSelection-" + Guid.NewGuid().ToString("N")));

        private sealed class PublicationDouble : IContextualProgressSaveFilePublication
        {
            internal string Root { get; private set; }
            internal string Slot { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory)
            {
                Root = rootDirectory;
                Slot = ownerDirectory;
                return StorageGuarantees.AtomicCreate | StorageGuarantees.DirectorySync;
            }

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context) =>
                throw new AssertionException("Unexpected publication");
        }
    }
}
