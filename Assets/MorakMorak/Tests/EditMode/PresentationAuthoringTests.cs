using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationAuthoringTests
    {
        [TestCase("Configuration")]
        [TestCase("Theme")]
        [TestCase("Selection")]
        public void ActualTemplate_IsDirtyAndRequiresExplicitValidationBeforeSave(string type)
        {
            Fixture f = new Fixture(type);
            MemoryStore store = new MemoryStore();
            Assert.That(f.Model.IsDirty, Is.True);
            Assert.That(f.Model.IsValidated, Is.False);
            Assert.That(f.Model.SaveTo(store, "draft.json", null), Is.False);
            Assert.That(store.Writes, Is.Zero);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.SaveTo(store, "draft.json", null), Is.True);
            Assert.That(f.Model.IsDirty, Is.False);
            Assert.That(store.Writes, Is.EqualTo(1));
        }

        [TestCase("Configuration")]
        [TestCase("Theme")]
        [TestCase("Selection")]
        public void SaveAndReopen_PreserveIdentityAndExplicitValuesWithoutRuntimeApply(string type)
        {
            Fixture f = new Fixture(type);
            MemoryStore store = new MemoryStore();
            f.Change();
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.SaveTo(store, "copy.json", null), Is.True);
            PresentationDocumentEditorModel reopened = f.NewModel();
            Assert.That(reopened.Load(store, "copy.json"), Is.True);
            Assert.That(reopened.IsDirty, Is.False);
            Assert.That(reopened.FileVersion, Is.EqualTo(store.File.Version));
            Assert.That(reopened.Text, Is.EqualTo(store.File.Text));
            if (f.Kind == PresentationDocumentKind.Configuration)
            {
                FeatureConfigurationRow tap = reopened.Rows.Single(row => row.Definition.Id == "feature-0006");
                FeatureConfigurationRow resource = reopened.Rows.Single(row => row.Definition.Id == "feature-0005");
                Assert.That(tap.State.Requested, Is.True);
                Assert.That(tap.State.IsExplicit, Is.True);
                Assert.That(resource.State.Requested, Is.False);
                Assert.That(reopened.Rows.Single(row => row.Definition.Id == "feature-0007").State.IsExplicit, Is.False);
            }

            if (f.Kind == PresentationDocumentKind.Theme)
            {
                Assert.That(reopened.Theme.Roles["title"].Value, Is.EqualTo("Edited"));
            }

            if (f.Kind == PresentationDocumentKind.Selection)
            {
                Assert.That(reopened.Selection.Mode, Is.EqualTo(ThemeSelectionMode.Off));
            }
        }

        [TestCase("Configuration")]
        [TestCase("Theme")]
        [TestCase("Selection")]
        public void ExternalWriteConflict_PreservesDirtyDraftAndSavedVersion(string type)
        {
            Fixture f = new Fixture(type);
            MemoryStore store = new MemoryStore();
            f.Model.Validate();
            f.Model.SaveTo(store, "doc.json", null);
            string version = f.Model.FileVersion;
            f.Change();
            Assert.That(f.Model.Validate(), Is.True);
            string draft = f.Model.Text;
            store.File = new ConfigurationFileSnapshot("external", "external-version");
            Assert.That(f.Model.SaveTo(store, "doc.json", version), Is.False);
            Assert.That(f.Model.Error.Code, Is.EqualTo("ConfigurationWriteConflict"));
            Assert.That(f.Model.FileVersion, Is.EqualTo(version));
            Assert.That(f.Model.Text, Is.EqualTo(draft));
            Assert.That(f.Model.IsDirty, Is.True);
            Assert.That(store.File.Text, Is.EqualTo("external"));
        }

        [TestCase("Configuration")]
        [TestCase("Theme")]
        [TestCase("Selection")]
        public void RejectedOpenAndMalformedEdit_DoNotOverwriteExistingDocumentOrStore(string type)
        {
            Fixture f = new Fixture(type);
            f.Change();
            f.Model.Validate();
            string before = f.Model.Text;
            MemoryStore store = new MemoryStore{File = new ConfigurationFileSnapshot("{", "bad")};
            Assert.That(f.Model.Load(store, "bad.json"), Is.False);
            Assert.That(f.Model.Text, Is.EqualTo(before));
            Assert.That(f.Model.CanUndo, Is.True);
            f.Model.Edit("{");
            Assert.That(f.Model.Validate(), Is.False);
            Assert.That(f.Model.SaveTo(store, "bad.json", "bad"), Is.False);
            Assert.That(store.Writes, Is.Zero);
            Assert.That(f.Model.Text, Is.EqualTo("{"));
        }

        [Test]
        public void ConfigurationUndoRedo_IncrementsRevisionAndKeepsChildOnAndMissingFlags()
        {
            Fixture f = new Fixture("Configuration");
            f.Model.Validate();
            f.Model.SetRequested("feature-0005", false);
            Assert.That(f.Model.Rows.Single(row => row.Definition.Id == "feature-0006").State.Requested, Is.True);
            Assert.That(f.Model.Undo(), Is.True);
            Assert.That(f.Model.IsValidated, Is.False);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Rows.Single(row => row.Definition.Id == "feature-0005").State.Requested, Is.True);
            Assert.That(f.Model.Redo(), Is.True);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Rows.Single(row => row.Definition.Id == "feature-0005").State.Requested, Is.False);
            Assert.That(f.Model.Rows.Single(row => row.Definition.Id == "feature-0006").State.Requested, Is.True);
            Assert.That(f.Model.Text, Does.Contain("\"contentRevision\":4"));
        }

        [Test]
        public void ThemeSameRevisionChange_IsRejectedAndUndoRedoRebasesAboveAcceptedRevision()
        {
            Fixture f = new Fixture("Theme");
            f.Model.Validate();
            f.Model.Edit(f.Model.Text.Replace("Warm", "Wrong"));
            Assert.That(f.Model.Validate(), Is.False);
            Assert.That(f.Model.Error.Code, Is.EqualTo("ThemeRevisionConflict"));
            f.Model.Restore(f.Template, null, false, null);
            f.Model.Validate();
            f.Change();
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Theme.Revision, Is.EqualTo(2));
            Assert.That(f.Model.Undo(), Is.True);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Theme.Revision, Is.EqualTo(3));
            Assert.That(f.Model.Theme.Roles["title"].Value, Is.EqualTo("Warm"));
            Assert.That(f.Model.Redo(), Is.True);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Theme.Revision, Is.EqualTo(4));
            Assert.That(f.Model.Theme.Roles["title"].Value, Is.EqualTo("Edited"));
        }

        [TestCase("Theme")]
        [TestCase("Configuration")]
        public void Reload_RestoresDirtyTextAndBaselineButRequiresValidationAndRejectsRevisionReuse(string type)
        {
            Fixture f = new Fixture(type);
            MemoryStore store = new MemoryStore();
            f.Change();
            f.Model.Validate();
            f.Model.SaveTo(store, "saved.json", null);
            string saved = f.Model.SavedText;
            string edited = f.Kind == PresentationDocumentKind.Theme ? saved.Replace("Edited", "Other") : saved.Replace("\"requested\":false", "\"requested\":true");
            PresentationDocumentEditorModel restored = f.NewModel();
            restored.Restore(edited, saved, true, f.Model.FileVersion);
            Assert.That(restored.IsDirty, Is.True);
            Assert.That(restored.IsValidated, Is.False);
            Assert.That(restored.CanUndo, Is.False);
            Assert.That(restored.CanRedo, Is.False);
            Assert.That(restored.SaveTo(store, "saved.json", restored.FileVersion), Is.False);
            Assert.That(restored.Validate(), Is.False);
            Assert.That(restored.Error.Code, Is.EqualTo(f.Kind == PresentationDocumentKind.Theme ? "ThemeRevisionConflict" : "ConfigurationRevisionConflict"));
        }

        [TestCase("warm", "theme-0001")]
        [TestCase("cool", "theme-0002")]
        [TestCase("off", null)]
        public void SelectionOverlay_UsesCommonLoaderAndKeepsIndependentConfigurationTruth(string choice, string theme)
        {
            Fixture f = new Fixture("Selection");
            ThemeSelectionSnapshot selection = f.Package.Selections[choice];
            f.Model.Edit(new PresentationDataCodec().EncodeSelection(selection).Value);
            Assert.That(f.Model.Validate(), Is.True);
            PreparedPresentationPackage overlay = f.LoadOverlay();
            DerivedPresentationSnapshot resolved = overlay.Resolve("game-0001", f.Entry.Key).Value;
            Assert.That(resolved.Theme == null ? null : resolved.Theme.ThemeId, Is.EqualTo(theme));
            Assert.That(resolved.Configuration.Features["feature-0005"].Requested, Is.True);
            Assert.That(resolved.Configuration.Features["feature-0006"].Requested, Is.True);
            Assert.That(resolved.Configuration.Support, Is.Empty);
            Assert.That(f.Model.Undo(), Is.True);
            Assert.That(f.Model.Validate(), Is.True);
        }

        [Test]
        public void EditedThemeOverlay_CommonApplyCancelAndUndo_DoNotMutateSourceOrPriorApplied()
        {
            Fixture f = new Fixture("Theme");
            PresentationPreviewController controller = null;
            VisualElement host = new VisualElement();
            using (UnityPresentationViewFactory views = new UnityPresentationViewFactory(host, (p, a) => false, (p, a) => controller.Request(p, a)))
                using (controller = new PresentationPreviewController(new ConfigurationJsonCodec(), new PresentationDataCodec(), new UnityThemeAssetResolver(new ThemeAssetCatalog[0]), views))
                {
                    controller.Workspace.Select(f.Package, "game-0001", "warm");
                    AppliedPresentationComposition before = controller.ApplyDraft().Value;
                    f.Change();
                    Assert.That(f.Model.Validate(), Is.True);
                    controller.Workspace.Select(f.LoadOverlay(), "game-0001", "warm");
                    Assert.That(controller.Workspace.Prepare(ConfigurationRestoreContext.NewGame()).IsValid, Is.True);
                    controller.Workspace.Cancel();
                    Assert.That(controller.Workspace.Current, Is.SameAs(before));
                    Assert.That(host.Q<Label>("morak-title").text, Is.EqualTo("Warm"));
                    Assert.That(controller.ApplyDraft().IsValid, Is.True);
                    Assert.That(host.Q<Label>("morak-title").text, Is.EqualTo("Edited"));
                    f.Model.Undo();
                    f.Model.Validate();
                    controller.Workspace.Select(f.LoadOverlay(), "game-0001", "warm");
                    Assert.That(controller.ApplyDraft().IsValid, Is.True);
                    Assert.That(host.Q<Label>("morak-title").text, Is.EqualTo("Warm"));
                    Assert.That(Encoding.UTF8.GetString(f.Source.Read(f.Entry.PayloadPath).Value.CopyBytes()), Is.EqualTo(f.Template));
                }
        }

        [Test]
        public void OverlayCopiesReplacementAndRejectsUnknownOrPrivilegedPayloads()
        {
            Fixture f = new Fixture("Theme");
            f.Change();
            f.Model.Validate();
            Dictionary<string, string> replacements = new Dictionary<string, string>{{f.Entry.PayloadPath, f.Model.Text}};
            PresentationPackageOverlaySource source = new PresentationPackageOverlaySource(f.Source, f.Package.Manifest, replacements);
            replacements[f.Entry.PayloadPath] = "{";
            Assert.That(new PresentationPackageLoader(new PresentationDataCodec()).Load(source).IsValid, Is.True);
            Assert.Throws<ArgumentException>(() => new PresentationPackageOverlaySource(f.Source, f.Package.Manifest, new Dictionary<string, string>{{"missing.json", "{}"}}));
            string profile = f.Package.Manifest.Entries.Single(entry => entry.Kind == PresentationDocumentKind.IdentifierProfile).PayloadPath;
            Assert.Throws<ArgumentException>(() => new PresentationPackageOverlaySource(f.Source, f.Package.Manifest, new Dictionary<string, string>{{profile, "{}"}}));
        }

        [Test]
        public void UnknownExplicitSelectionAndMissingAssetProvenance_AreNotSavedAsFallbacks()
        {
            Fixture selection = new Fixture("Selection");
            selection.Model.Edit("{\"selectionSchema\":1,\"mode\":\"Explicit\",\"themeId\":\"theme-9999\"}");
            Assert.That(selection.Model.Validate(), Is.False);
            Fixture theme = new Fixture("Theme");
            ThemeDefinitionSnapshot before = theme.Package.Themes.Themes["theme-0001"];
            List<ThemeRoleValue> roles = new List<ThemeRoleValue>(before.Roles.Values)
            {new ThemeRoleValue("action-icon", ThemeRoleKind.Sprite, "new-icon")};
            theme.Model.Edit(new PresentationDataCodec().EncodeTheme(new ThemeDefinitionSnapshot(1, before.ThemeId, 2, roles)).Value);
            Assert.That(theme.Model.Validate(), Is.False);
            Assert.That(theme.Model.Error.Code, Is.EqualTo("MissingThemeAssetProvenance"));
            Assert.That(theme.Model.SaveTo(new MemoryStore(), "bad.json", null), Is.False);
        }

        [Test]
        public void ThemeUndoAtMaxRevision_RejectsWithoutConsumingHistoryOrWrapping()
        {
            Fixture f = new Fixture("Theme");
            string text = Regex.Replace(f.Template, "\"themeRevision\"\\s*:\\s*1", "\"themeRevision\":2147483647");
            f.Model.Edit(text);
            Assert.That(f.Model.Validate(), Is.True);
            Assert.That(f.Model.Undo(), Is.False);
            Assert.That(f.Model.Text, Is.EqualTo(text));
            Assert.That(f.Model.CanUndo, Is.True);
        }

        private sealed class Fixture
        {
            internal readonly PresentationPackageFileSource Source = new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot());
            internal readonly PreparedPresentationPackage Package;
            internal readonly PresentationDocumentKind Kind;
            internal readonly PresentationPackageEntry Entry;
            internal readonly string Template;
            internal readonly PresentationDocumentEditorModel Model;
            internal Fixture(string type)
            {
                Kind = (PresentationDocumentKind)Enum.Parse(typeof(PresentationDocumentKind), type);
                Package = new PresentationPackageLoader(new PresentationDataCodec()).Load(Source).Value;
                string key = Kind == PresentationDocumentKind.Configuration ? "game-0001" : Kind == PresentationDocumentKind.Theme ? "theme-0001" : "warm";
                Entry = Package.Manifest.Entries.Single(entry => entry.Kind == Kind && entry.Key == key);
                Template = Encoding.UTF8.GetString(Source.Read(Entry.PayloadPath).Value.CopyBytes());
                Model = NewModel();
                Model.Restore(Template, null, false, null);
            }

            internal PresentationDocumentEditorModel NewModel()
            {
                return new PresentationDocumentEditorModel(Package, Kind, Entry.Key, new ConfigurationJsonCodec(), new PresentationDataCodec());
            }

            internal void Change()
            {
                if (Kind == PresentationDocumentKind.Configuration)
                {
                    Model.Validate();
                    Assert.That(Model.SetRequested("feature-0005", false), Is.True);
                }
                else if (Kind == PresentationDocumentKind.Selection)
                {
                    Model.Edit("{\"selectionSchema\":1,\"mode\":\"Off\"}");
                }
                else
                {
                    Model.Edit(Regex.Replace(Template, "\"themeRevision\"\\s*:\\s*1", "\"themeRevision\":2").Replace("Warm", "Edited"));
                }
            }

            internal PreparedPresentationPackage LoadOverlay()
            {
                FeatureValidationResult<PreparedPresentationPackage> result = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageOverlaySource(Source, Package.Manifest, new Dictionary<string, string>{{Entry.PayloadPath, Model.Text}}));
                Assert.That(result.IsValid, Is.True);
                return result.Value;
            }
        }

        private sealed class MemoryStore : IConfigurationStore
        {
            internal ConfigurationFileSnapshot File;
            internal int Writes;
            public FeatureValidationResult<ConfigurationFileSnapshot> Read(string key)
            {
                return File == null ? FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic("ConfigurationFileNotFound", key)) : FeatureValidationResult<ConfigurationFileSnapshot>.Success(File);
            }

            public FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string text, string expectedVersion)
            {
                if (File == null ? expectedVersion != null : File.Version != expectedVersion)
                {
                    return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(new FeatureDiagnostic("ConfigurationWriteConflict", key));
                }

                File = new ConfigurationFileSnapshot(text, "version-" + (++Writes));
                return FeatureValidationResult<ConfigurationFileSnapshot>.Success(File);
            }
        }
    }
}
