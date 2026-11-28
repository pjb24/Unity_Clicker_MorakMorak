using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureConfigurationEditorModelTests
    {
        private ConfigurationTestData _data;
        private FeatureConfigurationEditorModel _model;
        [SetUp]
        public void SetUp()
        {
            _data = new ConfigurationTestData();
            _model = Create();
            Assert.That(_model.NewDocument(ConfigurationTestData.Definition(1, false, true, false)), Is.True);
        }

        private FeatureConfigurationEditorModel Create(bool testSupport = true)
        {
            return new FeatureConfigurationEditorModel(_data.Catalog, _data.Graph, _data.Support(1, testSupport), new ConfigurationJsonCodec(), new FeatureItemRequirement[0], 1, testSupport);
        }

        private FeatureConfigurationRow Row(string id)
        {
            foreach (FeatureConfigurationRow row in _model.Rows)
            {
                if (row.Definition.Id == id)
                {
                    return row;
                }
            }

            Assert.Fail("Missing row " + id);
            return null;
        }

        [Test]
        public void Rows_ExposeAllThirtyCatalogEntriesAndExactEvaluatorStates()
        {
            Assert.That(_model.Rows.Count, Is.EqualTo(30));
            int required = 0;
            foreach (FeatureConfigurationRow row in _model.Rows)
            {
                Assert.That(row.Definition, Is.SameAs(_data.Catalog.Definitions[row.Definition.Id]));
                Assert.That(row.State, Is.SameAs(_model.Preview.Preview.Features[row.Definition.Id]));
                if (row.Definition.IsRequiredFoundation)
                {
                    required++;
                    Assert.That(row.CanEdit, Is.False);
                    Assert.That(row.Classification, Is.EqualTo("필수 기반"));
                }
                else
                {
                    Assert.That(row.CanEdit, Is.True);
                    Assert.That(row.Classification, Is.EqualTo("선택 기능"));
                }
            }

            Assert.That(required, Is.EqualTo(2));
        }

        [Test]
        public void ProductSupport_IsNeverReplacedWithTestHandlersForDisplay()
        {
            _model = Create(false);
            Assert.That(_model.NewDocument(ConfigurationTestData.Definition()), Is.True);
            foreach (FeatureConfigurationRow row in _model.Rows)
            {
                Assert.That(row.State.IsImplementationSupported, Is.False);
                Assert.That(row.State.IsAvailable, Is.False);
                Assert.That(row.ReasonsText, Does.Contain("미구현"));
            }

            Assert.That(Row("feature-0007").State.Requested, Is.True);
        }

        [Test]
        public void BlockedChild_RemainsVisibleAndEditableWithParentOff()
        {
            FeatureConfigurationRow child = Row("feature-0007");
            Assert.That(child.State.Requested, Is.True);
            Assert.That(child.State.IsAvailable, Is.False);
            Assert.That(child.CanEdit, Is.True);
            Assert.That(_model.SetRequested("feature-0007", false), Is.True);
            Assert.That(_model.SetRequested("feature-0007", true), Is.True);
            Assert.That(Row("feature-0005").State.Requested, Is.False);
            Assert.That(Row("feature-0007").State.Requested, Is.True);
        }

        [Test]
        public void ParentOffOnRoundTrip_DoesNotRewriteChildSelections()
        {
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(Row("feature-0007").State.IsAvailable, Is.True);
            Assert.That(_model.SetRequested("feature-0005", false), Is.True);
            Assert.That(Row("feature-0007").State.Requested, Is.True);
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(Row("feature-0007").State.IsAvailable, Is.True);
        }

        [Test]
        public void MultipleActualCausesAndFullPaths_AreShownForAdditionalDependency()
        {
            string reasons = Row("feature-0003").ReasonsText;
            Assert.That(reasons, Does.Contain("(feature-0005) : 설정 Off"));
            Assert.That(reasons, Does.Contain("(feature-0030) : 설정 Off"));
            string target = _data.Catalog.Definitions["feature-0003"].DocumentName + " (feature-0003)";
            string parent = _data.Catalog.Definitions["feature-0007"].DocumentName + " (feature-0007)";
            string resource = _data.Catalog.Definitions["feature-0005"].DocumentName + " (feature-0005)";
            Assert.That(reasons, Does.Contain(target + " → " + parent + " → " + resource));
            Assert.That(reasons, Does.Not.Contain("(feature-0007) : 설정 Off"));
        }

        [Test]
        public void ReasonFormatter_IncludesEveryPathForOneCause()
        {
            FeatureBlockReason reason = new FeatureBlockReason("feature-0005", FeatureBlockReasonKind.RequestedOff, new[]{new[]{"feature-0003", "feature-0007", "feature-0005"}, new[]{"feature-0004", "feature-0005"}});
            string actual = FeatureConfigurationRow.Describe(new[]{reason}, _data.Catalog);
            Assert.That(actual.Split(new[]{'\n'}, StringSplitOptions.RemoveEmptyEntries).Length, Is.EqualTo(3));
            Assert.That(actual, Does.Contain(_data.Catalog.Definitions["feature-0004"].DocumentName + " (feature-0004) → "));
            Assert.That(FeatureConfigurationRow.Describe(new FeatureBlockReason[0], _data.Catalog), Is.EqualTo("차단 원인 없음"));
        }

        [Test]
        public void FoundationAndUnknownEdits_FailWithoutMutation()
        {
            string before = _model.Text;
            foreach (FeatureConfigurationRow row in _model.Rows)
            {
                if (!row.Definition.IsRequiredFoundation)
                {
                    continue;
                }

                Assert.That(_model.SetRequested(row.Definition.Id, false), Is.False);
                Assert.That(_model.Error.Code, Is.EqualTo("RequiredFoundationReadOnly"));
            }

            Assert.That(_model.SetRequested("feature-9999", true), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("UnknownFeature"));
            Assert.That(_model.Text, Is.EqualTo(before));
        }

        [Test]
        public void ResetDefault_RemovesExplicitFlagAndKeepsOptionalDefaultOff()
        {
            Assert.That(_model.SetRequested("feature-0007", true, true), Is.True);
            Assert.That(Row("feature-0007").State.IsExplicit, Is.False);
            Assert.That(Row("feature-0007").State.Requested, Is.False);
            Assert.That(_model.Text, Does.Not.Contain("\"id\":\"feature-0007\""));
            int revision = _model.Preview.Configuration.Revision.ContentRevision;
            Assert.That(_model.SetRequested("feature-0007", false, true), Is.True);
            Assert.That(_model.Preview.Configuration.Revision.ContentRevision, Is.EqualTo(revision));
        }

        [Test]
        public void IdenticalExplicitSelection_IsNoOpWithoutHistoryOrRevisionChange()
        {
            string before = _model.Text;
            Assert.That(_model.SetRequested("feature-0007", true), Is.True);
            Assert.That(_model.Text, Is.EqualTo(before));
            Assert.That(_model.CanUndo, Is.False);
        }

        [Test]
        public void ApplyIsExplicit_EditingAndValidationPreservePreviousAppliedObject()
        {
            Assert.That(_model.Applied, Is.Null);
            Assert.That(_model.HasUnappliedChanges, Is.True);
            Assert.That(_model.Apply(), Is.True);
            AppliedFeatureConfiguration before = _model.Applied;
            Assert.That(_model.HasUnappliedChanges, Is.False);
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(_model.Applied, Is.SameAs(before));
            Assert.That(_model.HasUnappliedChanges, Is.True);
            Assert.That(_model.Apply(), Is.True);
            Assert.That(_model.Applied, Is.Not.SameAs(before));
        }

        [Test]
        public void InvalidRawDraft_HasNoCurrentPreviewAndCannotApplyOrSave()
        {
            Assert.That(_model.Apply(), Is.True);
            AppliedFeatureConfiguration before = _model.Applied;
            MemoryStore store = new MemoryStore();
            Assert.That(_model.ReplaceText("{"), Is.True);
            Assert.That(_model.Preview, Is.Null);
            Assert.That(Row("feature-0007").State, Is.Null);
            Assert.That(Row("feature-0007").CanEdit, Is.False);
            Assert.That(_model.Validate(), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("InvalidJson"));
            Assert.That(_model.Apply(), Is.False);
            Assert.That(_model.Save(store, "game.json", true), Is.False);
            Assert.That(store.Writes, Is.Zero);
            Assert.That(_model.Applied, Is.SameAs(before));
        }

        [Test]
        public void PlayModeApply_IsRejectedUntilStopped_WithoutReplacingApplied()
        {
            Assert.That(_model.Apply(), Is.True);
            AppliedFeatureConfiguration before = _model.Applied;
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            _model.SetPlayMode(true);
            Assert.That(_model.CanApply, Is.False);
            Assert.That(_model.Apply(), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("LiveConfigurationChangeNotSupported"));
            Assert.That(_model.Applied, Is.SameAs(before));
            _model.SetPlayMode(false);
            Assert.That(_model.Apply(), Is.True);
        }

        [Test]
        public void UndoRedo_RestoreSelectionsWithIncreasingRevision_AfterApply()
        {
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(_model.Apply(), Is.True);
            int applied = _model.Applied.Candidate.Configuration.Revision.ContentRevision;
            Assert.That(_model.Undo(), Is.True);
            Assert.That(Row("feature-0005").State.Requested, Is.False);
            Assert.That(Row("feature-0007").State.Requested, Is.True);
            Assert.That(_model.Preview.Configuration.Revision.ContentRevision, Is.GreaterThan(applied));
            Assert.That(_model.Apply(), Is.True);
            int undone = _model.Preview.Configuration.Revision.ContentRevision;
            Assert.That(_model.Redo(), Is.True);
            Assert.That(Row("feature-0005").State.Requested, Is.True);
            Assert.That(_model.Preview.Configuration.Revision.ContentRevision, Is.GreaterThan(undone));
            Assert.That(_model.Apply(), Is.True);
        }

        [Test]
        public void InvalidRawUndoRedo_PreservesTextAndClearsRedoAfterNewEdit()
        {
            Assert.That(_model.ReplaceText("{"), Is.True);
            Assert.That(_model.Undo(), Is.True);
            Assert.That(_model.Preview, Is.Not.Null);
            Assert.That(_model.Redo(), Is.True);
            Assert.That(_model.Text, Is.EqualTo("{"));
            Assert.That(_model.Preview, Is.Null);
            Assert.That(_model.Undo(), Is.True);
            Assert.That(_model.ReplaceText("["), Is.True);
            Assert.That(_model.CanRedo, Is.False);
        }

        [Test]
        public void History_IsBoundedAndEmptyUndoDoesNotChangeDraft()
        {
            Assert.That(_model.Undo(), Is.False);
            for (int index = 0; index < 40; index++)
            {
                Assert.That(_model.ReplaceText("invalid" + index), Is.True);
            }

            int restored = 0;
            while (_model.Undo())
            {
                restored++;
            }

            Assert.That(restored, Is.EqualTo(FeatureConfigurationEditorModel.MaximumHistoryEntries));
            Assert.That(_model.Text, Is.EqualTo("invalid7"));
        }

        [Test]
        public void RevisionOverflow_RejectsCheckboxEditWithoutMutation()
        {
            Assert.That(_model.NewDocument(ConfigurationTestData.Definition(int.MaxValue)), Is.True);
            string before = _model.Text;
            Assert.That(_model.SetRequested("feature-0005", false), Is.False);
            Assert.That(_model.Text, Is.EqualTo(before));
            Assert.That(_model.CanUndo, Is.False);
        }

        [Test]
        public void SaveAndReopen_PreserveChildOnDefaultOmissionAndDoNotApply()
        {
            MemoryStore store = new MemoryStore();
            Assert.That(_model.Save(store, "game.json", true), Is.True);
            Assert.That(_model.IsDirty, Is.False);
            Assert.That(_model.Applied, Is.Null);
            FeatureConfigurationEditorModel reopened = Create();
            Assert.That(reopened.Load(store, "game.json"), Is.True);
            Assert.That(reopened.IsDirty, Is.False);
            Assert.That(reopened.Applied, Is.Null);
            Assert.That(reopened.Preview.Configuration.Features["feature-0007"].Requested, Is.True);
            Assert.That(reopened.Preview.Configuration.Features["feature-0005"].Requested, Is.False);
            Assert.That(reopened.Preview.Configuration.Features["feature-0008"].IsExplicit, Is.False);
            Assert.That(reopened.Text, Does.Not.Contain("\"id\":\"feature-0008\""));
            Assert.That(reopened.CanUndo, Is.False);
        }

        [Test]
        public void SavedDocumentEditedToEmpty_IsDirtyAndCannotOverwriteSavedVersion()
        {
            MemoryStore store = new MemoryStore();
            Assert.That(_model.Save(store, "game.json", true), Is.True);
            string saved = store.File.Text;
            Assert.That(_model.ReplaceText(""), Is.True);
            Assert.That(_model.IsDirty, Is.True);
            Assert.That(_model.Save(store, "game.json", false), Is.False);
            Assert.That(store.File.Text, Is.EqualTo(saved));
        }

        [Test]
        public void SaveConflict_PreservesDirtyDraftAppliedSnapshotAndVersion()
        {
            MemoryStore store = new MemoryStore();
            Assert.That(_model.Save(store, "game.json", true), Is.True);
            string version = _model.FileVersion;
            Assert.That(_model.Apply(), Is.True);
            AppliedFeatureConfiguration applied = _model.Applied;
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(store.Commit("game.json", ConfigurationTestData.Definition(3), version).IsValid, Is.True);
            string external = store.File.Text;
            Assert.That(_model.Save(store, "game.json", false), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("ConfigurationWriteConflict"));
            Assert.That(_model.IsDirty, Is.True);
            Assert.That(_model.FileVersion, Is.EqualTo(version));
            Assert.That(_model.Applied, Is.SameAs(applied));
            Assert.That(store.File.Text, Is.EqualTo(external));
            Assert.That(_model.Save(store, "game.json", true), Is.False);
        }

        [TestCase("{")]
        [TestCase("{}")]
        public void InvalidLoad_PreservesDraftAppliedHistoryAndBaseline(string invalid)
        {
            MemoryStore store = new MemoryStore();
            Assert.That(_model.Save(store, "game.json", true), Is.True);
            Assert.That(_model.Apply(), Is.True);
            AppliedFeatureConfiguration applied = _model.Applied;
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            string draft = _model.Text;
            string version = _model.FileVersion;
            store.File = new ConfigurationFileSnapshot(invalid, "bad-file");
            Assert.That(_model.Load(store, "game.json"), Is.False);
            Assert.That(_model.Text, Is.EqualTo(draft));
            Assert.That(_model.Applied, Is.SameAs(applied));
            Assert.That(_model.FileVersion, Is.EqualTo(version));
            Assert.That(_model.IsDirty, Is.True);
            Assert.That(_model.CanUndo, Is.True);
        }

        [Test]
        public void MissingStoreAndReadFailure_AreExplicitAndNonMutating()
        {
            string text = _model.Text;
            Assert.That(_model.Load(null, "game.json"), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("MissingConfigurationStore"));
            Assert.That(_model.Load(new MemoryStore(), "game.json"), Is.False);
            Assert.That(_model.Error.Code, Is.EqualTo("ConfigurationFileNotFound"));
            Assert.That(_model.Save(null, "game.json", true), Is.False);
            Assert.That(_model.Text, Is.EqualTo(text));
        }

        [Test]
        public void DomainReload_RestoresDraftBaselineAndVersionButNeverAppliedPermit()
        {
            MemoryStore store = new MemoryStore();
            Assert.That(_model.Save(store, "game.json", true), Is.True);
            Assert.That(_model.SetRequested("feature-0005", true), Is.True);
            Assert.That(_model.Apply(), Is.True);
            FeatureConfigurationEditorModel restored = Create();
            restored.RestoreEditorDraft(_model.Text, _model.SavedText, _model.HasSavedDocument, _model.FileVersion);
            Assert.That(restored.IsDirty, Is.True);
            Assert.That(restored.Applied, Is.Null);
            Assert.That(restored.FileVersion, Is.EqualTo(_model.FileVersion));
            Assert.That(restored.CanUndo, Is.False);
            Assert.That(restored.Preview.Configuration.Features["feature-0005"].Requested, Is.True);
        }

        [Test]
        public void EmptyNewDraft_HasNoValidationErrorOrDirtyFlag()
        {
            _model.RestoreEditorDraft("", null, false, null);
            Assert.That(_model.Error, Is.Null);
            Assert.That(_model.IsDirty, Is.False);
            Assert.That(_model.Preview, Is.Null);
            Assert.That(_model.Applied, Is.Null);
        }

        [Test]
        public void InvalidNewDocumentAndNullText_DoNotDiscardCurrentState()
        {
            string before = _model.Text;
            Assert.That(_model.NewDocument("{}"), Is.False);
            Assert.That(_model.ReplaceText(null), Is.False);
            Assert.That(_model.Text, Is.EqualTo(before));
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

                Writes++;
                File = new ConfigurationFileSnapshot(text, "version-" + Writes);
                return FeatureValidationResult<ConfigurationFileSnapshot>.Success(File);
            }
        }
    }
}
