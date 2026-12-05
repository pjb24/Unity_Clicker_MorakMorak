using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeDocumentWorkspaceTests
    {
        private string _root;
        private ConfigurationFileStore _store;
        private ThemeDocumentWorkspace NewWorkspace() { return new ThemeDocumentWorkspace(ThemeTestData.Catalog(), new PresentationDataCodec()); }
        private sealed class LossyCodec : IPresentationDataCodec
        {
            private readonly PresentationDataCodec _inner = new PresentationDataCodec();
            internal bool Lose = true;
            public FeatureValidationResult<object> Parse(PresentationDocumentKind kind, string text) { return _inner.Parse(kind, text); }
            public FeatureValidationResult<object> Decode(PresentationDocumentKind kind, byte[] bytes) { return _inner.Decode(kind, bytes); }
            public FeatureValidationResult<string> EncodeTheme(ThemeDefinitionSnapshot theme, bool readable = false)
            { var value = _inner.EncodeTheme(theme, readable); return Lose && value.IsValid ? FeatureValidationResult<string>.Success(value.Value.Replace("Title", "Lost")) : value; }
            public FeatureValidationResult<string> EncodeSelection(ThemeSelectionSnapshot selection) { return _inner.EncodeSelection(selection); }
            public string Hash(byte[] bytes) { return _inner.Hash(bytes); }
        }
        [SetUp] public void SetUp() { _root = Path.Combine(Path.GetTempPath(), "MorakMorak-ThemeV2-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root); _store = new ConfigurationFileStore(_root); }
        [TearDown] public void TearDown()
        {
            string full = Path.GetFullPath(_root);
            Assert.That(full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(full)) { Directory.Delete(full, true); }
        }
        [TestCase(0)] [TestCase(1)]
        public void DesignedRawSaveAndCancelledExport_PreserveExactOriginalBytes(int index)
        {
            var row = (Dictionary<string, object>)((object[])ThemeV2TestData.Fixtures()["rawRoundTripFixtures"])[index];
            byte[] bytes = Convert.FromBase64String((string)row["sourceBase64"]); File.WriteAllBytes(Path.Combine(_root, "source.json"), bytes);
            var work = NewWorkspace(); Assert.That(work.Open(_store, "source.json"), Is.True); string stamp = work.FileVersion;
            if (index == 0)
            {
                Assert.That(work.Validate(), Is.True); Assert.That(work.Save(_store, "source.json", stamp), Is.True);
                Assert.That(File.ReadAllBytes(Path.Combine(_root, "source.json")), Is.EqualTo(Convert.FromBase64String((string)row["expectedOutputBase64"])));
            }
            else
            {
                Assert.That(work.ExportV2(_store, "new.json", true, cancelled: true), Is.False);
                Assert.That(work.Error.Code, Is.EqualTo("ThemeExportCancelled")); Assert.That(File.Exists(Path.Combine(_root, "new.json")), Is.False);
            }
            Assert.That(File.ReadAllBytes(Path.Combine(_root, "source.json")), Is.EqualTo(bytes)); Assert.That(work.FileVersion, Is.EqualTo(stamp));
        }
        [Test]
        public void UnchangedV1_BomWhitespaceAndCrLfSurviveSaveAndByteCopiesAreDetached()
        {
            byte[] text = Encoding.UTF8.GetBytes(ThemeV2TestData.Text(1) + "\r\n  "); byte[] bytes = new byte[text.Length + 3];
            bytes[0] = 239; bytes[1] = 187; bytes[2] = 191; Array.Copy(text, 0, bytes, 3, text.Length);
            File.WriteAllBytes(Path.Combine(_root, "source.json"), bytes); var work = NewWorkspace();
            Assert.That(work.Open(_store, "source.json"), Is.True); byte[] detached = work.SavedSnapshot.CopyOriginalBytes(); detached[0] = 0;
            Assert.That(work.Validate(), Is.True); Assert.That(work.Save(_store, "source.json", work.FileVersion), Is.True);
            Assert.That(File.ReadAllBytes(Path.Combine(_root, "source.json")), Is.EqualTo(bytes));
        }
        [Test]
        public void ExplicitExport_IsNewV2WithHigherRevisionAndNeverChangesSourceOrDraft()
        {
            var original = _store.Commit("source.json", ThemeV2TestData.Text(1), null); var work = NewWorkspace(); work.Open(_store, "source.json");
            Assert.That(work.ExportV2(_store, "new.json", false), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ExplicitThemeExportRequired"));
            Assert.That(work.ExportV2(_store, "new.json", true), Is.True);
            string exported = _store.Read("new.json").Value.Text;
            Assert.That(exported, Does.StartWith("{\n  \"themeSchema\": 2,\n"));
            Assert.That(exported, Does.Contain("\n    {\n      \"key\": "));
            Assert.That(exported, Does.EndWith("\n}\n"));
            var reopened = NewWorkspace(); Assert.That(reopened.Open(_store, "new.json"), Is.True); Assert.That(reopened.Theme.Schema, Is.EqualTo(2)); Assert.That(reopened.Theme.Revision, Is.EqualTo(2));
            Assert.That(work.Text, Is.EqualTo(original.Value.Text)); Assert.That(work.FileVersion, Is.EqualTo(original.Value.Version));
            Assert.That(work.ExportV2(_store, "new.json", true), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ThemeExportTargetExists"));
            Assert.That(_store.Read("source.json").Value.Version, Is.EqualTo(original.Value.Version));
        }
        [TestCase("future")] [TestCase("running")] [TestCase("exhausted")]
        public void ExportFailures_DoNotWriteOrDropDraft(string mode)
        {
            var work = NewWorkspace(); work.SetText(ThemeV2TestData.Text(1, mode == "exhausted" ? int.MaxValue : 1)); string before = work.Text;
            Assert.That(work.ExportV2(_store, "new.json", true, targetSchema: mode == "future" ? 3 : 2, running: mode == "running"), Is.False);
            Assert.That(work.Error.Code, Is.EqualTo(mode == "future" ? "UnsupportedThemeSchema" : mode == "running" ? "LiveThemeApplyNotSupported" : "ThemeRevisionExhausted"));
            Assert.That(work.Text, Is.EqualTo(before)); Assert.That(File.Exists(Path.Combine(_root, "new.json")), Is.False);
        }
        [Test]
        public void V2_SaveReopenAndUndoRedo_UseFreshRevisionsAndCasPreservesConflictingDraft()
        {
            _store.Commit("source.json", ThemeV2TestData.Text(), null); var work = NewWorkspace(); work.Open(_store, "source.json");
            work.SetText(ThemeV2TestData.Text(2, 2, "Changed")); Assert.That(work.Validate(), Is.True);
            Assert.That(work.Undo(), Is.True); Assert.That(work.Validate(), Is.True); Assert.That(work.Theme.Revision, Is.EqualTo(3)); Assert.That(work.Theme.Roles["title"].Value, Is.EqualTo("Title"));
            Assert.That(work.Redo(), Is.True); Assert.That(work.Validate(), Is.True); Assert.That(work.Theme.Revision, Is.EqualTo(4)); Assert.That(work.Theme.Roles["title"].Value, Is.EqualTo("Changed"));
            Assert.That(work.Save(_store, "source.json", work.FileVersion), Is.True); var reopened = NewWorkspace(); Assert.That(reopened.Open(_store, "source.json"), Is.True);
            Assert.That(reopened.Theme.Revision, Is.EqualTo(4));
            string accepted = work.FileVersion; work.SetText(ThemeV2TestData.Text(2, 5, "Draft")); work.Validate();
            _store.Commit("source.json", ThemeV2TestData.Text(2, 5, "External"), accepted);
            Assert.That(work.Save(_store, "source.json", accepted), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ConfigurationWriteConflict")); Assert.That(work.Text, Does.Contain("Draft"));
        }
        [Test]
        public void FailedOpenAndImplicitSchemaChange_KeepOriginalAndCurrentDraft()
        {
            _store.Commit("source.json", ThemeV2TestData.Text(1), null); _store.Commit("future.json", ThemeV2TestData.Text().Replace("\"themeSchema\":2", "\"themeSchema\":3"), null);
            var work = NewWorkspace(); work.Open(_store, "source.json"); string stamp = work.FileVersion;
            work.SetText(ThemeV2TestData.Text(1, 2, "Draft")); string draft = work.Text;
            Assert.That(work.Open(_store, "future.json"), Is.False); Assert.That(work.Error.Code, Is.EqualTo("UnsupportedThemeSchema")); Assert.That(work.Text, Is.EqualTo(draft)); Assert.That(work.FileVersion, Is.EqualTo(stamp));
            work.SetText(ThemeV2TestData.Text(2, 2)); Assert.That(work.Validate(), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ExplicitThemeExportRequired"));
            Assert.That(_store.Read("source.json").Value.Version, Is.EqualTo(stamp));
        }
        [Test]
        public void LossyExport_IsRejectedBeforeAnyFileWrite()
        {
            var work = new ThemeDocumentWorkspace(ThemeTestData.Catalog(), new LossyCodec()); work.SetText(ThemeV2TestData.Text(1)); string draft = work.Text;
            Assert.That(work.ExportV2(_store, "new.json", true), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ThemeRoundTripMismatch"));
            Assert.That(work.Text, Is.EqualTo(draft)); Assert.That(File.Exists(Path.Combine(_root, "new.json")), Is.False);
        }
        [Test]
        public void FailedHistoryRoundTrip_DoesNotConsumeHistoryOrRevision()
        {
            var codec = new LossyCodec(); var work = new ThemeDocumentWorkspace(ThemeTestData.Catalog(), codec);
            work.SetText(ThemeV2TestData.Text()); work.Validate(); work.SetText(ThemeV2TestData.Text(2, 2, "Changed")); work.Validate(); string draft = work.Text;
            Assert.That(work.Undo(), Is.False); Assert.That(work.Error.Code, Is.EqualTo("ThemeRoundTripMismatch")); Assert.That(work.Text, Is.EqualTo(draft));
            codec.Lose = false; Assert.That(work.Undo(), Is.True); Assert.That(work.Validate(), Is.True); Assert.That(work.Theme.Revision, Is.EqualTo(3));
        }
    }
}
