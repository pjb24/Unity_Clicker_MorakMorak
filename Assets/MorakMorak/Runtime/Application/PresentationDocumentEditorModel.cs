using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Authoring document, never an execution permit. Apply remains the common composition's job.
    public sealed class PresentationDocumentEditorModel
    {
        private readonly PreparedPresentationPackage _package;
        private readonly IPresentationDataCodec _data;
        private readonly IConfigurationCodec _codec;
        private readonly FeatureConfigurationEditorModel _configuration;
        private readonly PreparedFeatureConfiguration _basis;
        private PreparedFeatureConfiguration _acceptedConfiguration;
        private ThemeDefinitionSnapshot _acceptedTheme;
        private readonly List<string> _undo = new List<string>(), _redo = new List<string>();
        private string _text = "", _saved, _validated;
        private int _themeHighWater;
        public PresentationDocumentKind Kind
        {
            get;
        }

        public string Key
        {
            get;
        }

        public string Text
        {
            get
            {
                return _configuration == null ? _text : _configuration.Text;
            }
        }

        public string SavedText
        {
            get
            {
                return _configuration == null ? _saved : _configuration.SavedText;
            }
        }

        public bool HasSaved
        {
            get;
            private set;
        }

        public string FileVersion
        {
            get;
            private set;
        }

        public bool IsDirty
        {
            get
            {
                return HasSaved ? Text != SavedText : Text.Length != 0;
            }
        }

        public bool IsValidated
        {
            get
            {
                return _validated != null && _validated == Text;
            }
        }

        public bool CanUndo
        {
            get
            {
                return _configuration == null ? _undo.Count != 0 : _configuration.CanUndo;
            }
        }

        public bool CanRedo
        {
            get
            {
                return _configuration == null ? _redo.Count != 0 : _configuration.CanRedo;
            }
        }

        public FeatureDiagnostic Error
        {
            get;
            private set;
        }

        public ThemeDefinitionSnapshot Theme
        {
            get;
            private set;
        }

        public ThemeSelectionSnapshot Selection
        {
            get;
            private set;
        }

        public IReadOnlyList<FeatureConfigurationRow> Rows
        {
            get
            {
                return _configuration == null ? new FeatureConfigurationRow[0] : _configuration.Rows;
            }
        }

        public PresentationDocumentEditorModel(PreparedPresentationPackage package, PresentationDocumentKind kind, string key, IConfigurationCodec configurationCodec, IPresentationDataCodec data)
        {
            if (package == null || configurationCodec == null || data == null || key == null)
            {
                throw new ArgumentNullException("document input");
            }

            _package = package;
            Kind = kind;
            Key = key;
            _data = data;
            _codec = configurationCodec;
            bool registered = false;
            foreach (PresentationPackageEntry entry in package.Manifest.Entries)
            {
                if (entry.Kind == kind && entry.Key == key)
                {
                    registered = true;
                }
            }

            if (!registered || kind != PresentationDocumentKind.Configuration && kind != PresentationDocumentKind.Theme && kind != PresentationDocumentKind.Selection)
            {
                throw new ArgumentException("Choose a registered configuration, theme or selection document.");
            }

            if (kind == PresentationDocumentKind.Configuration)
            {
                FeatureConfigurationSnapshot basis = package.Configurations[key];
                _configuration = new FeatureConfigurationEditorModel(package.Catalog, package.Graph, new FeatureSupportInput(basis.Revision.SupportRevision, false, basis.Support), configurationCodec, basis.Items, basis.Revision.PolicyRevision);
                _basis = new FeatureConfigurationWorkspace(configurationCodec).Open(configurationCodec.Encode(basis).Value, basis.Items, package.Catalog, package.Graph, new FeatureSupportInput(basis.Revision.SupportRevision, false, basis.Support), basis.Revision.PolicyRevision).Value;
            }
        }

        // Restores editing state only; validation and runtime Apply are always explicit after reload.
        public void Restore(string text, string savedText, bool hasSaved, string version)
        {
            if (_configuration != null)
            {
                _configuration.RestoreEditorDraft(text, savedText, hasSaved, version);
            }
            else
            {
                _text = text ?? "";
                _saved = savedText;
                _undo.Clear();
                _redo.Clear();
            }

            HasSaved = hasSaved;
            FileVersion = version;
            _validated = null;
            Theme = null;
            Selection = null;
            Error = null;
            _acceptedConfiguration = null;
            _acceptedTheme = null;
            if (hasSaved && savedText != null)
            {
                if (_configuration != null)
                {
                    FeatureConfigurationSnapshot basis = _basis.Configuration;
                    _acceptedConfiguration = new FeatureConfigurationWorkspace(_codec).Open(savedText, basis.Items, _package.Catalog, _package.Graph, new FeatureSupportInput(basis.Revision.SupportRevision, false, basis.Support), basis.Revision.PolicyRevision).Value;
                }
                else if (Kind == PresentationDocumentKind.Theme)
                {
                    FeatureValidationResult<object> saved = _data.Parse(Kind, savedText);
                    if (saved.IsValid)
                    {
                        FeatureValidationResult<ThemeDefinitionSnapshot> theme = new ThemeDefinitionValidator(_package.Catalog).Validate(saved.Value);
                        if (theme.IsValid && theme.Value.ThemeId == Key)
                        {
                            _acceptedTheme = theme.Value;
                        }
                    }
                }
            }

            // Preserve the highest observed theme revision even across a dirty domain reload.
            _themeHighWater = _package.Themes.Themes.ContainsKey(Key) ? _package.Themes.Themes[Key].Revision : 0;
            ObserveTheme(text);
            ObserveTheme(savedText);
        }

        public bool Edit(string text)
        {
            if (text == null || text.Length > FeatureConfigurationEditorModel.MaximumHistoryCharacters)
            {
                return Fail("PresentationDraftBudgetExceeded", "draft");
            }

            if (text == Text)
            {
                return true;
            }

            if (_configuration != null)
            {
                if (!_configuration.ReplaceText(text))
                {
                    Error = _configuration.Error;
                    return false;
                }
            }
            else
            {
                Push(_undo, Text);
                _redo.Clear();
                _text = text;
            }

            _validated = null;
            Theme = null;
            Selection = null;
            Error = null;
            ObserveTheme(text);
            return true;
        }

        public bool Validate()
        {
            _validated = null;
            Theme = null;
            Selection = null;
            if (_configuration != null)
            {
                if (!_configuration.Validate())
                {
                    Error = _configuration.Error;
                    return false;
                }

                if (_configuration.Preview.Configuration.Revision.GameId != Key)
                {
                    return Fail("ConfigurationOwnerMismatch", "configuration.gameId");
                }

                FeatureDiagnostic conflict = FeatureConfigurationWorkspace.Compare(_acceptedConfiguration ?? _basis, _configuration.Preview, false);
                if (conflict != null)
                {
                    Error = conflict;
                    return false;
                }

                _acceptedConfiguration = _configuration.Preview;
            }
            else
            {
                FeatureValidationResult<object> parsed = _data.Parse(Kind, Text);
                if (!parsed.IsValid)
                {
                    Error = parsed.Error;
                    return false;
                }

                if (Kind == PresentationDocumentKind.Theme)
                {
                    FeatureValidationResult<ThemeDefinitionSnapshot> theme = new ThemeDefinitionValidator(_package.Catalog).Validate(parsed.Value);
                    if (!theme.IsValid)
                    {
                        Error = theme.Error;
                        return false;
                    }

                    if (theme.Value.ThemeId != Key)
                    {
                        return Fail("PresentationDocumentIdentityMismatch", "theme.themeId");
                    }

                    ThemeDefinitionSnapshot before = _acceptedTheme ?? _package.Themes.Themes[Key];
                    if (theme.Value.Schema != before.Schema) { return Fail("ExplicitThemeExportRequired", "theme.themeSchema"); }
                    if (theme.Value.Schema == 2) { return Fail("UseThemeV2AuthoringWorkspace", "theme.themeSchema"); }
                    if (theme.Value.Revision < before.Revision)
                    {
                        return Fail("StaleThemeRevision", "theme.themeRevision");
                    }

                    if (theme.Value.Revision == before.Revision && _data.EncodeTheme(theme.Value).Value != _data.EncodeTheme(before).Value)
                    {
                        return Fail("ThemeRevisionConflict", "theme.themeRevision");
                    }

                    HashSet<string> assets = new HashSet<string>(StringComparer.Ordinal);
                    foreach (PresentationPackageEntry entry in _package.Manifest.Entries)
                    {
                        if (entry.Kind == PresentationDocumentKind.ThemeAssets)
                        {
                            assets.Add(entry.Key);
                        }
                    }

                    foreach (ThemeRoleValue reference in theme.Value.AssetReferences)
                    {
                        if (!assets.Contains(Key) || !assets.Contains(Key + "/" + reference.Value))
                        {
                            return Fail("MissingThemeAssetProvenance", reference.Key);
                        }
                    }

                    _acceptedTheme = theme.Value;
                    Theme = theme.Value;
                    _themeHighWater = Math.Max(_themeHighWater, Theme.Revision);
                }
                else
                {
                    FeatureValidationResult<ThemeSelectionSnapshot> selection = new ThemeSelectionValidator(_package.Catalog).Validate(parsed.Value);
                    if (!selection.IsValid)
                    {
                        Error = selection.Error;
                        return false;
                    }

                    if (selection.Value.Mode == ThemeSelectionMode.Explicit && !_package.Themes.Themes.ContainsKey(selection.Value.ThemeId))
                    {
                        return Fail("MissingExplicitTheme", "selection.themeId");
                    }

                    Selection = selection.Value;
                }
            }

            _validated = Text;
            Error = null;
            return true;
        }

        public bool SetRequested(string id, bool requested, bool useDefault = false)
        {
            if (_configuration == null)
            {
                return Fail("NotConfigurationDocument", "document");
            }

            if (!_configuration.SetRequested(id, requested, useDefault))
            {
                Error = _configuration.Error;
                return false;
            }

            _validated = null;
            return Validate();
        }

        public bool Undo()
        {
            return History(false);
        }

        public bool Redo()
        {
            return History(true);
        }

        private bool History(bool redo)
        {
            _validated = null;
            Theme = null;
            Selection = null;
            if (_configuration != null)
            {
                bool changed = redo ? _configuration.Redo() : _configuration.Undo();
                Error = _configuration.Error;
                return changed;
            }

            List<string> from = redo ? _redo : _undo, to = redo ? _undo : _redo;
            if (from.Count == 0)
            {
                return false;
            }

            string text = from[from.Count - 1];
            if (Kind == PresentationDocumentKind.Theme)
            {
                FeatureValidationResult<object> parsed = _data.Parse(Kind, text);
                if (parsed.IsValid)
                {
                    FeatureValidationResult<ThemeDefinitionSnapshot> value = new ThemeDefinitionValidator(_package.Catalog).Validate(parsed.Value);
                    if (value.IsValid)
                    {
                        if (_themeHighWater == int.MaxValue)
                        {
                            return Fail("ConfigurationRevisionExhausted", "theme.themeRevision");
                        }

                        FeatureValidationResult<string> encoded = _data.EncodeTheme(new ThemeDefinitionSnapshot(value.Value.Schema, value.Value.ThemeId, _themeHighWater + 1, value.Value.Roles.Values));
                        if (!encoded.IsValid)
                        {
                            Error = encoded.Error;
                            return false;
                        }

                        text = encoded.Value;
                        _themeHighWater++;
                    }
                }
            }

            Push(to, Text);
            from.RemoveAt(from.Count - 1);
            _text = text;
            Error = null;
            return true;
        }

        public bool Load(IConfigurationStore store, string path)
        {
            if (store == null)
            {
                return Fail("MissingConfigurationStore", "store");
            }

            FeatureValidationResult<ConfigurationFileSnapshot> read = store.Read(path);
            if (!read.IsValid)
            {
                Error = read.Error;
                return false;
            }

            // Validate in a separate model so rejected input does not destroy the current editor document.
            PresentationDocumentEditorModel candidate = new PresentationDocumentEditorModel(_package, Kind, Key, _codec, _data);
            candidate.Restore(read.Value.Text, read.Value.Text, true, read.Value.Version);
            if (!candidate.Validate())
            {
                Error = candidate.Error;
                return false;
            }

            Restore(read.Value.Text, read.Value.Text, true, read.Value.Version);
            return Validate();
        }

        public bool SaveTo(IConfigurationStore store, string path, string expectedVersion)
        {
            if (store == null)
            {
                return Fail("MissingConfigurationStore", "store");
            }

            if (!IsValidated)
            {
                return Fail("UnvalidatedPresentationDocument", "document");
            }

            if (_configuration != null)
            {
                if (!_configuration.SaveTo(store, path, expectedVersion))
                {
                    Error = _configuration.Error;
                    return false;
                }

                FileVersion = _configuration.FileVersion;
            }
            else
            {
                FeatureValidationResult<ConfigurationFileSnapshot> result = store.Commit(path, Text, expectedVersion);
                if (!result.IsValid)
                {
                    Error = result.Error;
                    return false;
                }

                FileVersion = result.Value.Version;
                _saved = Text;
            }

            HasSaved = true;
            Error = null;
            return true;
        }

        private void ObserveTheme(string text)
        {
            if (Kind != PresentationDocumentKind.Theme || text == null)
            {
                return;
            }

            FeatureValidationResult<object> parsed = _data.Parse(Kind, text);
            if (!parsed.IsValid)
            {
                return;
            }

            FeatureValidationResult<ThemeDefinitionSnapshot> value = new ThemeDefinitionValidator(_package.Catalog).Validate(parsed.Value);
            if (value.IsValid && value.Value.ThemeId == Key)
            {
                _themeHighWater = Math.Max(_themeHighWater, value.Value.Revision);
            }
        }

        private static void Push(List<string> history, string text)
        {
            history.Add(text);
            int total = 0;
            foreach (string item in history)
            {
                total += item.Length;
            }

            while (history.Count > FeatureConfigurationEditorModel.MaximumHistoryEntries || total > FeatureConfigurationEditorModel.MaximumHistoryCharacters)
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
