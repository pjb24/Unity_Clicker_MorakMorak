using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Pure authoring model. No Unity objects, file paths, player state or alternate availability logic.
    public sealed class FeatureConfigurationEditorModel
    {
        public const int MaximumHistoryEntries = 32;
        public const int MaximumHistoryCharacters = 4194304;
        private readonly FeatureCatalog _catalog;
        private readonly FeatureDependencyGraph _graph;
        private readonly FeatureSupportInput _support;
        private readonly IConfigurationCodec _codec;
        private readonly IReadOnlyList<FeatureItemRequirement> _items;
        private readonly int _policyRevision;
        private readonly bool _allowTestSupport;
        private FeatureConfigurationWorkspace _workspace;
        private readonly List<string> _undo = new List<string>();
        private readonly List<string> _redo = new List<string>();
        private string _savedText;
        private bool _hasSaved;
        private int _contentHighWater;
        public FeatureDiagnostic Error
        {
            get;
            private set;
        }

        public bool IsPlaying
        {
            get;
            private set;
        }

        public bool IsDirty
        {
            get
            {
                return _hasSaved ? Text != _savedText : Text.Length > 0;
            }
        }

        public string Text
        {
            get
            {
                return _workspace.Draft == null ? "" : _workspace.Draft.Text;
            }
        }

        public string SavedText
        {
            get
            {
                return _savedText;
            }
        }

        public bool HasSavedDocument
        {
            get
            {
                return _hasSaved;
            }
        }

        public string FileVersion
        {
            get;
            private set;
        }

        public IReadOnlyList<FeatureConfigurationRow> Rows
        {
            get;
            private set;
        }

        public PreparedFeatureConfiguration Preview
        {
            get
            {
                return _workspace.CheckCandidate(_workspace.Prepared).IsValid ? _workspace.Prepared : null;
            }
        }

        public AppliedFeatureConfiguration Applied
        {
            get
            {
                return _workspace.Applied;
            }
        }

        public bool CanUndo
        {
            get
            {
                return _undo.Count > 0;
            }
        }

        public bool CanRedo
        {
            get
            {
                return _redo.Count > 0;
            }
        }

        public bool CanApply
        {
            get
            {
                return Preview != null && !IsPlaying;
            }
        }

        public bool HasUnappliedChanges
        {
            get
            {
                return Applied == null || !ReferenceEquals(Applied.Candidate, Preview);
            }
        }

        public FeatureConfigurationEditorModel(FeatureCatalog catalog, FeatureDependencyGraph graph, FeatureSupportInput support, IConfigurationCodec codec, IEnumerable<FeatureItemRequirement> items, int policyRevision = 1, bool allowTestSupport = false)
        {
            if (catalog == null || graph == null || support == null || codec == null || items == null)
            {
                throw new ArgumentNullException("editor model input");
            }

            _catalog = catalog;
            _graph = graph;
            _support = support;
            _codec = codec;
            _items = new List<FeatureItemRequirement>(items).AsReadOnly();
            _policyRevision = policyRevision;
            _allowTestSupport = allowTestSupport;
            _workspace = NewWorkspace();
            RefreshRows();
        }

        public void SetPlayMode(bool playing)
        {
            IsPlaying = playing;
        }

        public bool ReplaceText(string text)
        {
            if (text == null)
            {
                return Fail("InvalidShape", "draft");
            }

            if (text == Text)
            {
                return true;
            }

            FeatureValidationResult<ConfigurationDraft> result = _workspace.Edit(text, _items);
            if (!result.IsValid)
            {
                Error = result.Error;
                return false;
            }

            Push(_undo, _lastText);
            _redo.Clear();
            _lastText = text;
            Error = null;
            RefreshRows();
            return true;
        }

        private string _lastText = "";
        public bool Validate()
        {
            FeatureValidationResult<PreparedFeatureConfiguration> result = _workspace.Prepare(_catalog, _graph, _support, _policyRevision);
            Error = result.Error;
            if (result.IsValid)
            {
                _contentHighWater = Math.Max(_contentHighWater, result.Value.Configuration.Revision.ContentRevision);
            }

            RefreshRows();
            return result.IsValid;
        }

        public bool NewDocument(string text)
        {
            FeatureConfigurationWorkspace next = NewWorkspace();
            FeatureValidationResult<PreparedFeatureConfiguration> result = next.Open(text, _items, _catalog, _graph, _support, _policyRevision);
            if (!result.IsValid)
            {
                Error = result.Error;
                return false;
            }

            Adopt(next, null, false, null);
            return true;
        }

        public bool Load(IConfigurationStore store, string key)
        {
            if (store == null)
            {
                return Fail("MissingConfigurationStore", "store");
            }

            FeatureConfigurationWorkspace next = NewWorkspace();
            ConfigurationRepository repository = new ConfigurationRepository(next, store);
            FeatureValidationResult<PreparedFeatureConfiguration> result = repository.Load(key, _items, _catalog, _graph, _support, _policyRevision);
            if (!result.IsValid)
            {
                Error = result.Error;
                return false;
            }

            Adopt(next, next.Draft.Text, true, repository.LastLoadedFile.Version);
            return true;
        }

        public bool Save(IConfigurationStore store, string key, bool createNew)
        {
            return SaveTo(store, key, createNew ? null : FileVersion);
        }

        // The editor supplies a freshly observed destination version after explicit overwrite consent.
        public bool SaveTo(IConfigurationStore store, string key, string expectedVersion)
        {
            if (store == null)
            {
                return Fail("MissingConfigurationStore", "store");
            }

            PreparedFeatureConfiguration candidate = Preview;
            if (candidate == null)
            {
                return Fail("StaleConfigurationCandidate", "candidate");
            }

            FeatureValidationResult<ConfigurationFileSnapshot> result = new ConfigurationRepository(_workspace, store).Save(key, candidate, expectedVersion);
            if (!result.IsValid)
            {
                Error = result.Error;
                return false;
            }

            FileVersion = result.Value.Version;
            _savedText = Text;
            _hasSaved = true;
            Error = null;
            return true;
        }

        public bool Apply()
        {
            if (IsPlaying)
            {
                return Fail("LiveConfigurationChangeNotSupported", "editor.playMode");
            }

            FeatureValidationResult<AppliedFeatureConfiguration> result = _workspace.Apply(Preview, ConfigurationRestoreContext.NewGame());
            Error = result.Error;
            return result.IsValid;
        }

        // Creation-time reset is authoring-only; no gameplay/progress is loaded by this model.
        public bool SetRequested(string featureId, bool requested, bool useDefault = false)
        {
            PreparedFeatureConfiguration candidate = Preview;
            if (candidate == null)
            {
                return Fail("StaleConfigurationCandidate", "candidate");
            }

            FeatureDefinition definition;
            if (featureId == null || !_catalog.Definitions.TryGetValue(featureId, out definition))
            {
                return Fail("UnknownFeature", "featureId");
            }

            if (definition.IsRequiredFoundation)
            {
                return Fail("RequiredFoundationReadOnly", "featureId");
            }

            FeatureSelection before = candidate.Configuration.Features[featureId];
            if (useDefault ? !before.IsExplicit : before.IsExplicit && before.Requested == requested)
            {
                return true;
            }

            FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(_contentHighWater);
            if (!next.IsValid)
            {
                Error = next.Error;
                return false;
            }

            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>(candidate.Configuration.Features, StringComparer.Ordinal);
            features[featureId] = new FeatureSelection(featureId, useDefault ? false : requested, !useDefault, before.IsImplementationSupported);
            FeatureConfigurationSnapshot changed = Reversion(candidate.Configuration, next.Value.Value, features);
            FeatureValidationResult<string> encoded = _codec.Encode(changed);
            if (!encoded.IsValid)
            {
                Error = encoded.Error;
                return false;
            }

            return ReplaceText(encoded.Value) && Validate();
        }

        public bool Undo()
        {
            return RestoreHistory(_undo, _redo);
        }

        public bool Redo()
        {
            return RestoreHistory(_redo, _undo);
        }

        private bool RestoreHistory(List<string> from, List<string> to)
        {
            if (from.Count == 0)
            {
                return false;
            }

            string text = from[from.Count - 1];
            FeatureValidationResult<object> parsed = _codec.Parse(text);
            if (parsed.IsValid)
            {
                FeatureValidationResult<FeatureConfigurationSnapshot> validated = new FeatureConfigurationValidator(_catalog).Validate(parsed.Value, _support, _items, _graph.Revision, _policyRevision);
                if (validated.IsValid)
                {
                    FeatureValidationResult<ConfigurationRevisionRules.ConfigurationRevision> next = ConfigurationRevisionRules.Next(_contentHighWater);
                    if (!next.IsValid)
                    {
                        Error = next.Error;
                        return false;
                    }

                    FeatureValidationResult<string> encoded = _codec.Encode(Reversion(validated.Value, next.Value.Value, null));
                    if (!encoded.IsValid)
                    {
                        Error = encoded.Error;
                        return false;
                    }

                    text = encoded.Value;
                }
            }

            FeatureValidationResult<ConfigurationDraft> edit = _workspace.Edit(text, _items);
            if (!edit.IsValid)
            {
                Error = edit.Error;
                return false;
            }

            Push(to, _lastText);
            from.RemoveAt(from.Count - 1);
            _lastText = text;
            Validate();
            return true;
        }

        // Domain reload restores only the editor draft/baseline, never a persisted execution permit.
        public void RestoreEditorDraft(string text, string savedText, bool hasSaved, string version)
        {
            if (text == null)
            {
                text = "";
            }

            _workspace = NewWorkspace();
            _workspace.Edit(text, _items);
            _lastText = text;
            _savedText = savedText;
            _hasSaved = hasSaved;
            FileVersion = version;
            _undo.Clear();
            _redo.Clear();
            _contentHighWater = 0;
            if (text.Length > 0)
            {
                Validate();
            }
            else
            {
                Error = null;
                RefreshRows();
            }
        }

        private FeatureConfigurationWorkspace NewWorkspace()
        {
            return new FeatureConfigurationWorkspace(_codec, _allowTestSupport);
        }

        private void Adopt(FeatureConfigurationWorkspace workspace, string savedText, bool saved, string version)
        {
            _workspace = workspace;
            _lastText = Text;
            _savedText = savedText;
            _hasSaved = saved;
            FileVersion = version;
            _contentHighWater = workspace.Prepared.Configuration.Revision.ContentRevision;
            _undo.Clear();
            _redo.Clear();
            Error = null;
            RefreshRows();
        }

        private static FeatureConfigurationSnapshot Reversion(FeatureConfigurationSnapshot value, int revision, IDictionary<string, FeatureSelection> features)
        {
            FeatureRevisionStamp before = value.Revision;
            return new FeatureConfigurationSnapshot(new FeatureRevisionStamp(before.GameId, before.DefinitionSchema, revision, before.GraphRevision, before.SupportRevision, before.PolicyRevision), value.ThemeId, value.IsTestSupport, features ?? new Dictionary<string, FeatureSelection>(value.Features, StringComparer.Ordinal), value.Support, value.Items, value.Contents);
        }

        private void RefreshRows()
        {
            PreparedFeatureConfiguration preview = Preview;
            List<string> ids = new List<string>(_catalog.Definitions.Keys);
            ids.Sort(StringComparer.Ordinal);
            List<FeatureConfigurationRow> rows = new List<FeatureConfigurationRow>();
            foreach (string id in ids)
            {
                rows.Add(new FeatureConfigurationRow(_catalog.Definitions[id], preview == null ? null : preview.Preview.Features[id], _catalog));
            }

            Rows = rows.AsReadOnly();
        }

        private static void Push(List<string> history, string text)
        {
            history.Add(text);
            int total = 0;
            foreach (string entry in history)
            {
                total += entry.Length;
            }

            while (history.Count > 0 && (history.Count > MaximumHistoryEntries || total > MaximumHistoryCharacters))
            {
                total -= history[0].Length;
                history.RemoveAt(0);
            }
        }

        private bool Fail(string code, string field)
        {
            Error = new FeatureDiagnostic(code, field);
            return false;
        }
    }
}
