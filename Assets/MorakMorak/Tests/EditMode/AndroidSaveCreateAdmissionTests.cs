using System;
using System.IO;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class AndroidSaveCreateAdmissionTests
    {
        private const string RootPrefix = "MorakMorak-CreateAdmission-";
        private const string Current = "progress.json";
        private const string Backup = "progress.last-good.json";

        [TestCase("current", "StorageVersionChanged")]
        [TestCase("backup", "StorageVersionChanged")]
        [TestCase("changed-temporary", "StorageVersionChanged")]
        [TestCase("quarantine", "StorageObservationChanged")]
        [TestCase("foreign-temporary", "StorageObservationChanged")]
        [TestCase("history", "StorageRecoveryEvidenceHeld")]
        [TestCase("unclassified", "StorageUnclassifiedEntries")]
        [TestCase("unreadable-role", "StoragePathRejected")]
        [TestCase("unchanged", null)]
        public void Publish_FinalStoreCheck_RequiresUnchangedSlotAndCandidate(string fault, string expectedCode)
        {
            string parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string root = Path.Combine(parent, RootPrefix + Guid.NewGuid().ToString("N"));
            var owner = GameplayModelTestData.Valid(ProgressSaveKey.Create("game-0003", "slot-0001"));
            var operation = new StorageOperation(owner, Guid.NewGuid());
            const string Digest = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
            const string Evidence = "publication-v1." + Digest + "." + Digest + ".none";
            var adapter = new CreateDouble();
            var store = ProgressSaveFileStore.CreateWithPublicationContext(root, adapter);
            var lease = GameplayModelTestData.Valid(store.AcquireLease(operation));
            byte[] candidate = { 12 };
            byte[] changed = { 35 };
            try
            {
                var temporary = StorageFileId.Temporary(operation.OperationId);
                Assert.That(store.CreateTemporary(lease, candidate).Status, Is.EqualTo(StorageMutationStatus.Applied));
                var expected = GameplayModelTestData.Valid(store.Read(operation, temporary)).State;
                var request = new StoragePublishRequest(operation, StoragePublishMode.Create, StorageFileState.Absent, StorageFileState.Absent, expected);
                string changedPath = null;
                adapter.BeforeCheck = context =>
                {
                    string name;
                    switch (fault)
                    {
                        case "unchanged": return;
                        case "current": name = Current; break;
                        case "backup": name = Backup; break;
                        case "changed-temporary": name = context.TemporaryName; break;
                        case "quarantine": name = "progress." + operation.OperationId.ToString("N") + ".quarantine"; break;
                        case "foreign-temporary": name = "progress." + Guid.NewGuid().ToString("N") + ".tmp"; break;
                        case "history": name = Evidence; break;
                        case "unreadable-role": name = Current; break;
                        default: name = "unknown.dat"; break;
                    }

                    changedPath = Path.Combine(context.OwnerDirectory, name);
                    if (fault == "unreadable-role")
                    {
                        Directory.CreateDirectory(changedPath);
                    }
                    else
                    {
                        File.WriteAllBytes(changedPath, changed);
                    }
                };

                var result = store.Publish(lease, request);

                Assert.That(adapter.Checks, Is.EqualTo(1));
                if (expectedCode == null)
                {
                    Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.Applied));
                    Assert.That(adapter.Mutations, Is.EqualTo(1));
                }
                else
                {
                    AssertRejected(result, expectedCode);
                    Assert.That(adapter.Mutations, Is.Zero);
                    if (fault == "unreadable-role")
                    {
                        Assert.That(Directory.Exists(changedPath), Is.True);
                    }
                    else
                    {
                        CollectionAssert.AreEqual(changed, File.ReadAllBytes(changedPath));
                    }
                }
                Assert.That(adapter.CheckAfterDispatch().Code, Is.EqualTo("StorageLeaseNotOwned"));
            }
            finally
            {
                store.ReleaseLease(lease);
                if (Directory.Exists(root))
                {
                    Assert.That(Path.GetDirectoryName(Path.GetFullPath(root)), Is.EqualTo(parent).IgnoreCase);
                    Assert.That(Path.GetFileName(root), Does.StartWith(RootPrefix));
                    Directory.Delete(root, recursive: true);
                }
            }
        }

        [Test]
        public void Publish_AndroidFinalCheckRejectsBeforeEnteringMode()
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            var mode = new AndroidProgressSavePublicationTests.ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);
            int checkAtSync = 0;
            var context = AndroidProgressSavePublicationTests.Context(checkCreateBeforeMutation: () =>
            {
                checkAtSync = native.SlotSyncs;
                return new FeatureDiagnostic("StorageVersionChanged", "storage.temporary");
            });

            var result = publication.Publish(context);

            AssertRejected(result, "StorageVersionChanged");
            Assert.That(checkAtSync, Is.EqualTo(2));
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.OpenHandles, Is.Zero);
        }

        [Test]
        public void Publish_ReplacementDirectoryOnSameMount_PreventsNameMutation()
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            var mode = new AndroidProgressSavePublicationTests.ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);
            var context = AndroidProgressSavePublicationTests.Context(checkCreateBeforeMutation: () =>
            {
                native.ReplaceSlot();
                return null;
            });

            var result = publication.Publish(context);

            AssertRejected(result, "StorageLeaseUnavailable");
            Assert.That(mode.Calls, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(native.OpenHandles, Is.Zero);
        }

        [Test]
        public void Publish_AnotherOwnersSlotInSameRoot_IsRejectedBeforeOpening()
        {
            var native = new AndroidProgressSavePublicationTests.FileOperationsDouble();
            var mode = new AndroidProgressSavePublicationTests.ModeDouble();
            var publication = new AndroidProgressSavePublication(native, mode);

            var result = publication.Publish(AndroidProgressSavePublicationTests.Context("/app/saves/game-0003/slot-0002"));

            AssertRejected(result, "StorageCapabilityUnavailable");
            Assert.That(native.OpenCalls, Is.Zero);
            Assert.That(native.SlotChanges, Is.Empty);
            Assert.That(mode.Calls, Is.Zero);
        }

        private static void AssertRejected(StorageMutationResult result, string code)
        {
            Assert.That(result.Status, Is.EqualTo(StorageMutationStatus.NotApplied));
            Assert.That(result.ObservedGuarantees, Is.EqualTo(StorageGuarantees.None));
            Assert.That(result.Diagnostic.Code, Is.EqualTo(code));
        }

        private sealed class CreateDouble : IContextualProgressSaveFilePublication
        {
            internal Action<ProgressSaveFilePublicationContext> BeforeCheck { get; set; }
            internal Func<FeatureDiagnostic> CheckAfterDispatch { get; private set; }
            internal int Checks { get; private set; }
            internal int Mutations { get; private set; }

            public StorageGuarantees GetCapabilities(string rootDirectory, string ownerDirectory) => StorageGuarantees.AtomicCreate;

            public StorageMutationResult Publish(ProgressSaveFilePublicationContext context)
            {
                BeforeCheck(context);
                CheckAfterDispatch = context.CheckBeforeMutation;
                Checks++;
                var diagnostic = CheckAfterDispatch();
                if (diagnostic != null)
                {
                    return StorageMutationResult.NotApplied(diagnostic);
                }

                Mutations++;
                return StorageMutationResult.Applied(StorageGuarantees.AtomicCreate);
            }
        }
    }
}
