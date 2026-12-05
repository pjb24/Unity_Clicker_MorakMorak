using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ConfigurationStorageTests
    {
        private string _root;
        private string _temporaryParent;
        [SetUp]
        public void SetUp()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            _temporaryParent = Path.GetFullPath(Path.Combine(project, ".utmp")) + Path.DirectorySeparatorChar;
            _root = Path.Combine(_temporaryParent, "ConfigurationStoreTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            string resolved = Path.GetFullPath(_root);
            Assert.That(resolved.StartsWith(_temporaryParent, StringComparison.OrdinalIgnoreCase), Is.True);
            Assert.That(Path.GetFileName(resolved), Does.StartWith("ConfigurationStoreTests-"));
            if (Directory.Exists(resolved))
            {
                Directory.Delete(resolved, true);
            }
        }

        [Test]
        public void FileStore_CreateReadReplaceAndReopen_ReturnsExactTextAndContentVersion()
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            string first = ConfigurationTestData.Definition(1, false);
            FeatureValidationResult<ConfigurationFileSnapshot> created = store.Commit("authoring/game.json", first, null);
            Assert.That(created.IsValid, Is.True, StoreFailure("Create", created.Error));
            var read = store.Read("authoring/game.json");
            Assert.That(read.IsValid, Is.True, StoreFailure("Read created file", read.Error));
            Assert.That(read.Value.Text, Is.EqualTo(first));
            string second = ConfigurationTestData.Definition(2);
            FeatureValidationResult<ConfigurationFileSnapshot> saved = store.Commit("authoring/game.json", second, created.Value.Version);
            Assert.That(saved.IsValid, Is.True, StoreFailure("Replace existing file", saved.Error));
            Assert.That(saved.Value.Version, Is.Not.EqualTo(created.Value.Version));
            var reopened = new ConfigurationFileStore(_root).Read("authoring/game.json");
            Assert.That(reopened.IsValid, Is.True, StoreFailure("Read replaced file", reopened.Error));
            Assert.That(reopened.Value.Text, Is.EqualTo(second));
            Assert.That(Directory.GetFiles(Path.Combine(_root, "authoring"), "*.tmp"), Is.Empty);
        }

        private static string StoreFailure(string operation, FeatureDiagnostic error)
        { return error == null ? operation : operation + ": " + error.Code + " | " + error.Field + " | " + error.Details; }

        [Test]
        public void FileStore_StaleVersionAndCreateOverExisting_RejectWithoutOverwrite()
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot original = store.Commit("game.json", ConfigurationTestData.Definition(), null).Value;
            ConfigurationFileSnapshot external = store.Commit("game.json", ConfigurationTestData.Definition(2, false), original.Version).Value;
            ConfigurationTestData.Error(store.Commit("game.json", ConfigurationTestData.Definition(3), original.Version), "ConfigurationWriteConflict");
            ConfigurationTestData.Error(store.Commit("game.json", ConfigurationTestData.Definition(3), null), "ConfigurationWriteConflict");
            Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(external.Text));
            Assert.That(store.Read("game.json").Value.Version, Is.EqualTo(external.Version));
        }

        [Test]
        public void FileStore_LegacyReleasedLock_IsRemovedAfterCreateAndVersionedOverwrite()
        {
            string leasePath = Path.Combine(_root, "game.json.lock");
            File.WriteAllText(leasePath, "");
            ConfigurationFileStore first = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot created = first.Commit("game.json", ConfigurationTestData.Definition(), null).Value;
            Assert.That(created, Is.Not.Null);
            Assert.That(File.Exists(leasePath), Is.False);
            ConfigurationFileStore reopened = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot observed = reopened.Read("game.json").Value;
            FeatureValidationResult<ConfigurationFileSnapshot> saved = reopened.Commit("game.json", ConfigurationTestData.Definition(2, false), observed.Version);
            Assert.That(saved.IsValid, Is.True);
            Assert.That(reopened.Read("game.json").Value.Text, Is.EqualTo(ConfigurationTestData.Definition(2, false)));
            Assert.That(File.Exists(leasePath), Is.False);
        }

        [Test]
        public void FileStore_ActivelyHeldLock_RejectsWithoutChangingTarget_ThenRecovers()
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot original = store.Commit("game.json", ConfigurationTestData.Definition(), null).Value;
            using (FileStream lease = new FileStream(Path.Combine(_root, "game.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                FeatureValidationResult<ConfigurationFileSnapshot> blocked = store.Commit("game.json", ConfigurationTestData.Definition(2), original.Version);
                ConfigurationTestData.Error(blocked, "ConfigurationLockUnavailable");
                Assert.That(blocked.Error.Details, Is.Not.Null.And.Not.Empty);
                Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(original.Text));
                Assert.That(File.Exists(Path.Combine(_root, "game.json.lock")), Is.True);
            }

            Assert.That(store.Commit("game.json", ConfigurationTestData.Definition(2), original.Version).IsValid, Is.True);
            Assert.That(File.Exists(Path.Combine(_root, "game.json.lock")), Is.False);
        }

        [TestCase("success")]
        [TestCase("conflict")]
        [TestCase("writeFailure")]
        public void FileStore_DeleteOnClose_CleansOwnedLockOnSuccessEarlyReturnAndWriteError(string outcome)
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            string path = Path.Combine(_root, "game.json");
            string original = ConfigurationTestData.Definition();
            if (outcome == "conflict")
            {
                Assert.That(store.Commit("game.json", original, null).IsValid, Is.True);
            }

            if (outcome == "writeFailure")
            {
                Directory.CreateDirectory(path);
            }

            FeatureValidationResult<ConfigurationFileSnapshot> result = store.Commit("game.json", ConfigurationTestData.Definition(2), null);
            if (outcome == "success")
            {
                Assert.That(result.IsValid, Is.True);
                Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(ConfigurationTestData.Definition(2)));
            }
            else
            {
                ConfigurationTestData.Error(result, outcome == "conflict" ? "ConfigurationWriteConflict" : "ConfigurationWriteFailed");
                if (outcome == "conflict")
                {
                    Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(original));
                }
                else
                {
                    Assert.That(Directory.Exists(path), Is.True);
                }
            }

            Assert.That(File.Exists(path + ".lock"), Is.False);
            Assert.That(Directory.GetFiles(_root, "*.tmp"), Is.Empty);
        }

        [Test]
        public void EditorSaveTo_ExplicitTargetVersion_RejectsInterveningChangeThenOverwritesObservedTarget()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationEditorModel model = new FeatureConfigurationEditorModel(data.Catalog, data.Graph, data.Support(), new ConfigurationJsonCodec(), new FeatureItemRequirement[0], 1, true);
            Assert.That(model.NewDocument(ConfigurationTestData.Definition(3, false)), Is.True);
            Assert.That(model.Apply(), Is.True);
            AppliedFeatureConfiguration applied = model.Applied;
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot first = store.Commit("destination.json", ConfigurationTestData.Definition(), null).Value;
            ConfigurationFileSnapshot external = store.Commit("destination.json", ConfigurationTestData.Definition(2), first.Version).Value;
            Assert.That(model.SaveTo(store, "destination.json", first.Version), Is.False);
            Assert.That(model.Error.Code, Is.EqualTo("ConfigurationWriteConflict"));
            Assert.That(model.Error.Details, Is.Not.Null.And.Not.Empty);
            Assert.That(store.Read("destination.json").Value.Text, Is.EqualTo(external.Text));
            Assert.That(model.IsDirty, Is.True);
            Assert.That(model.Applied, Is.SameAs(applied));
            Assert.That(model.SaveTo(store, "destination.json", external.Version), Is.True);
            FeatureConfigurationEditorModel reopened = new FeatureConfigurationEditorModel(data.Catalog, data.Graph, data.Support(), new ConfigurationJsonCodec(), new FeatureItemRequirement[0], 1, true);
            Assert.That(reopened.Load(store, "destination.json"), Is.True);
            Assert.That(reopened.Preview.Configuration.Revision.ContentRevision, Is.EqualTo(3));
            Assert.That(reopened.Preview.Configuration.Features["feature-0005"].Requested, Is.False);
            Assert.That(model.IsDirty, Is.False);
            Assert.That(model.Applied, Is.SameAs(applied));
        }

        [TestCase("../outside.json")]
        [TestCase("sub/../outside.json")]
        [TestCase("C:\\outside.json")]
        [TestCase("game.unity")]
        [TestCase("game.json.meta")]
        [TestCase("bad\0.json")]
        public void FileStore_InvalidOrNonConfigurationPath_IsRejected(string key)
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationTestData.Error(store.Read(key), "InvalidConfigurationPath");
            ConfigurationTestData.Error(store.Commit(key, "{}", null), "InvalidConfigurationPath");
            Assert.That(Directory.GetFiles(_root), Is.Empty);
        }

        [Test]
        public void FileStore_InvalidJsonWriteAndUnavailableParent_PreserveExistingFile()
        {
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationFileSnapshot original = store.Commit("game.json", ConfigurationTestData.Definition(), null).Value;
            ConfigurationTestData.Error(store.Commit("game.json", "{", original.Version), "InvalidJson");
            File.WriteAllText(Path.Combine(_root, "occupied"), "not a directory");
            ConfigurationTestData.Error(store.Commit("occupied/game.json", "{}", null), "ConfigurationWriteFailed");
            Assert.That(store.Read("game.json").Value.Text, Is.EqualTo(original.Text));
            ConfigurationTestData.Error(store.Read("missing.json"), "ConfigurationFileNotFound");
        }

        [Test]
        public void FileStore_InvalidUtf8_IsRejectedAndOriginalBytesRemain()
        {
            string path = Path.Combine(_root, "bad.json");
            byte[] bytes = {255, 254, 255};
            File.WriteAllBytes(path, bytes);
            ConfigurationTestData.Error(new ConfigurationFileStore(_root).Read("bad.json"), "InvalidConfigurationEncoding");
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
        }

        [Test]
        public void Repository_SaveAndReopen_PreserveChildOnAndMissingValuesWithoutApplying()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationRepository repository = new ConfigurationRepository(workspace, store);
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition(1, false, true, false));
            FeatureValidationResult<ConfigurationFileSnapshot> saved = repository.Save("game.json", candidate, null);
            Assert.That(saved.IsValid, Is.True);
            Assert.That(workspace.Applied, Is.Null);
            FeatureConfigurationWorkspace reopened = ConfigurationTestData.Workspace();
            ConfigurationRepository loader = new ConfigurationRepository(reopened, store);
            FeatureValidationResult<PreparedFeatureConfiguration> loaded = loader.Load("game.json", new FeatureItemRequirement[0], data.Catalog, data.Graph, data.Support(), 1);
            Assert.That(loaded.IsValid, Is.True);
            Assert.That(loaded.Value.Configuration.Features["feature-0007"].Requested, Is.True);
            Assert.That(loaded.Value.Configuration.Features["feature-0005"].Requested, Is.False);
            Assert.That(loaded.Value.Configuration.Features["feature-0006"].IsExplicit, Is.False);
            Assert.That(loader.LastLoadedFile.Version, Is.EqualTo(saved.Value.Version));
            Assert.That(reopened.Applied, Is.Null);
        }

        [Test]
        public void Repository_LoadOrSaveFailures_DoNotReplaceDraftCandidateAppliedOrSourceFile()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition());
            AppliedFeatureConfiguration applied = data.Apply(workspace, candidate);
            ConfigurationDraft draft = workspace.Draft;
            FailingStore store = new FailingStore();
            ConfigurationRepository repository = new ConfigurationRepository(workspace, store);
            ConfigurationTestData.Error(repository.Load("game.json", new FeatureItemRequirement[0], data.Catalog, data.Graph, data.Support(), 1), "ConfigurationReadFailed");
            ConfigurationTestData.Error(repository.Save("game.json", candidate, "known"), "ConfigurationWriteFailed");
            store.Text = "{\"definitionSchema\":99}";
            Assert.That(repository.Load("game.json", new FeatureItemRequirement[0], data.Catalog, data.Graph, data.Support(), 1).IsValid, Is.False);
            Assert.That(workspace.Draft, Is.SameAs(draft));
            Assert.That(workspace.Prepared, Is.SameAs(candidate));
            Assert.That(workspace.Applied, Is.SameAs(applied));
            Assert.That(store.Commits, Is.EqualTo(1));
        }

        [Test]
        public void Repository_StaleCandidateIsNeverWritten_AndRunningSaveDoesNotLiveApply()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = ConfigurationTestData.Workspace();
            PreparedFeatureConfiguration first = data.Open(workspace, ConfigurationTestData.Definition());
            AppliedFeatureConfiguration applied = data.Apply(workspace, first);
            ConfigurationTestData.Running(workspace);
            PreparedFeatureConfiguration next = data.Open(workspace, ConfigurationTestData.Definition(2, false));
            ConfigurationFileStore store = new ConfigurationFileStore(_root);
            ConfigurationRepository repository = new ConfigurationRepository(workspace, store);
            ConfigurationTestData.Error(repository.Save("stale.json", first, null), "StaleConfigurationCandidate");
            Assert.That(File.Exists(Path.Combine(_root, "stale.json")), Is.False);
            Assert.That(repository.Save("next.json", next, null).IsValid, Is.True);
            Assert.That(workspace.Applied, Is.SameAs(applied));
            Assert.That(applied.Candidate.Configuration.Features["feature-0005"].Requested, Is.True);
        }

        [Test]
        public void Repository_LossyCodecRoundTrip_IsRejectedBeforeWrite()
        {
            ConfigurationTestData data = new ConfigurationTestData();
            FeatureConfigurationWorkspace workspace = new FeatureConfigurationWorkspace(new LossyCodec(), true);
            PreparedFeatureConfiguration candidate = data.Open(workspace, ConfigurationTestData.Definition());
            FailingStore store = new FailingStore();
            ConfigurationRepository repository = new ConfigurationRepository(workspace, store);
            ConfigurationTestData.Error(repository.Save("game.json", candidate, null), "ConfigurationRoundTripMismatch");
            Assert.That(store.Commits, Is.Zero);
            Assert.That(workspace.Prepared, Is.SameAs(candidate));
        }

        private sealed class LossyCodec : IConfigurationCodec
        {
            public FeatureValidationResult<object> Parse(string text)
            {
                return new ConfigurationJsonCodec().Parse(text);
            }

            public FeatureValidationResult<string> Encode(FeatureConfigurationSnapshot configuration)
            {
                return FeatureValidationResult<string>.Success(ConfigurationTestData.Definition(1, false));
            }
        }

        private sealed class FailingStore : IConfigurationStore
        {
            internal string Text;
            internal int Commits;
            public FeatureValidationResult<ConfigurationFileSnapshot> Read(string key)
            {
                return Text == null ? Failure("ConfigurationReadFailed") : FeatureValidationResult<ConfigurationFileSnapshot>.Success(new ConfigurationFileSnapshot(Text, "known"));
            }

            public FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string text, string expected)
            {
                Commits++;
                return Failure("ConfigurationWriteFailed");
            }

            private static FeatureValidationResult<ConfigurationFileSnapshot> Failure(string code)
            {
                return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic(code, "file"));
            }
        }
    }
}
