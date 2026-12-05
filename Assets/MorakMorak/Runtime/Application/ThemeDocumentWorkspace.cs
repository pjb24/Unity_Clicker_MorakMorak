using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Detached authoring only. No live Apply, Scene, media or game-command port.
    public sealed class ThemeDocumentWorkspace
    {
        private readonly FeatureCatalog _catalog;
        private readonly IPresentationDataCodec _codec;
        private ConfigurationFileSnapshot _source;
        private ThemeDefinitionSnapshot _sourceTheme;
        private int _highWater;
        private string _validatedText, _validatedCatalog;
        private readonly List<string> _undo = new List<string>(), _redo = new List<string>();
        public string Text { get; private set; } = "";
        public string CatalogText { get; private set; } = "";
        public ThemeDefinitionSnapshot Theme { get; private set; }
        public ThemeAssetCatalogSnapshot Catalog { get; private set; }
        public FeatureDiagnostic Error { get; private set; }
        public string FileVersion { get { return _source == null ? null : _source.Version; } }
        public ConfigurationFileSnapshot SavedSnapshot { get { return _source; } }
        public bool IsDirty { get { return _source == null || Text != _source.Text; } }
        public bool IsValidated { get { return _validatedText == Text && _validatedCatalog == CatalogText; } }
        public ThemeDocumentWorkspace(FeatureCatalog catalog, IPresentationDataCodec codec)
        { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); _codec = codec ?? throw new ArgumentNullException(nameof(codec)); }
        public bool Open(IConfigurationStore store, string key)
        {
            if (store == null) { return Fail("MissingConfigurationStore"); }
            var read = store.Read(key);
            if (!read.IsValid) { Error = read.Error; return false; }
            var theme = Read(read.Value.Text);
            if (!theme.IsValid) { Error = theme.Error; return false; }
            _source = read.Value; _sourceTheme = theme.Value; Text = read.Value.Text; Theme = theme.Value;
            _highWater = theme.Value.Revision;
            _validatedText = null; _undo.Clear(); _redo.Clear(); Error = null; return true;
        }
        public void SetText(string value)
        {
            if (value == null || value == Text) { return; }
            Push(_undo, Text); _redo.Clear(); Text = value; _validatedText = null;
        }
        public void SetCatalogText(string value) { CatalogText = value ?? ""; _validatedText = null; }
        public bool Undo() { return History(_undo, _redo); }
        public bool Redo() { return History(_redo, _undo); }
        private bool History(List<string> from, List<string> to)
        {
            if (from.Count == 0) { return false; }
            string text = from[from.Count - 1]; var value = Read(text);
            if (value.IsValid)
            {
                if (_highWater == int.MaxValue) { return Fail("ThemeRevisionExhausted"); }
                var encoded = EncodeChecked(new ThemeDefinitionSnapshot(value.Value.Schema, value.Value.ThemeId, _highWater + 1, value.Value.Roles.Values));
                if (!encoded.IsValid) { Error = encoded.Error; return false; }
                text = encoded.Value; _highWater++;
            }
            Push(to, Text); Text = text; from.RemoveAt(from.Count - 1); _validatedText = null; return true;
        }
        private static void Push(List<string> values, string text)
        {
            values.Add(text); long length = 0; foreach (var value in values) { length += value.Length; }
            while (values.Count > FeatureConfigurationEditorModel.MaximumHistoryEntries || length > FeatureConfigurationEditorModel.MaximumHistoryCharacters)
            { length -= values[0].Length; values.RemoveAt(0); }
        }
        public bool Validate()
        {
            var theme = Read(Text);
            if (!theme.IsValid) { Error = theme.Error; return false; }
            if (_sourceTheme != null)
            {
                if (theme.Value.ThemeId != _sourceTheme.ThemeId) { return Fail("PresentationDocumentIdentityMismatch"); }
                if (theme.Value.Schema != _sourceTheme.Schema) { return Fail("ExplicitThemeExportRequired"); }
                if (theme.Value.Revision < _sourceTheme.Revision) { return Fail("StaleThemeRevision"); }
                if (theme.Value.Revision == _sourceTheme.Revision && !SameTheme(theme.Value, _sourceTheme)) { return Fail("ThemeRevisionConflict"); }
            }
            ThemeAssetCatalogSnapshot descriptor;
            if (!ReadCatalog(theme.Value, out descriptor)) { return false; }
            Theme = theme.Value; Catalog = descriptor; _highWater = Math.Max(_highWater, Theme.Revision); _validatedText = Text; _validatedCatalog = CatalogText; Error = null; return true;
        }
        private bool ReadCatalog(ThemeDefinitionSnapshot theme, out ThemeAssetCatalogSnapshot result)
        {
            result = null;
            if (theme.Schema == 1) { return true; }
            if (string.IsNullOrWhiteSpace(CatalogText)) { return theme.AssetReferences.Count == 0 || Fail("MissingThemeAssetProvenance"); }
            var parsed = _codec.Parse(PresentationDocumentKind.ThemeAssets, CatalogText);
            if (!parsed.IsValid) { Error = parsed.Error; return false; }
            var descriptor = new ThemeAssetCatalogValidator().Validate(parsed.Value, theme);
            if (!descriptor.IsValid) { Error = descriptor.Error; return false; }
            result = descriptor.Value; return true;
        }
        public bool Save(IConfigurationStore store, string key, string expectedVersion)
        {
            if (store == null) { return Fail("MissingConfigurationStore"); }
            if (!IsValidated) { return Fail("UnvalidatedPresentationDocument"); }
            var raw = store as IRawConfigurationStore;
            byte[] bytes = _source == null || Text != _source.Text ? null : _source.CopyOriginalBytes();
            if (bytes != null && raw == null) { return Fail("MissingRawConfigurationStore"); }
            var saved = bytes == null ? store.Commit(key, Text, expectedVersion) : raw.CommitRaw(key, Text, bytes, expectedVersion);
            if (!saved.IsValid) { Error = saved.Error; return false; }
            _source = saved.Value; _sourceTheme = Theme; Error = null; return true;
        }
        public bool ExportV2(IConfigurationStore store, string key, bool explicitRequest, bool cancelled = false, bool running = false, int targetSchema = 2)
        {
            if (store == null) { return Fail("MissingConfigurationStore"); }
            if (running) { return Fail("LiveThemeApplyNotSupported"); }
            if (!explicitRequest) { return Fail("ExplicitThemeExportRequired"); }
            if (cancelled) { return Fail("ThemeExportCancelled"); }
            if (targetSchema != 2) { return Fail("UnsupportedThemeSchema"); }
            if (!Validate()) { return false; }
            if (Theme.Schema == 1 && Theme.Revision == int.MaxValue) { return Fail("ThemeRevisionExhausted"); }
            var candidate = Theme.Schema == 1 ? new ThemeDefinitionSnapshot(2, Theme.ThemeId, Theme.Revision + 1, Theme.Roles.Values) : Theme;
            ThemeAssetCatalogSnapshot descriptor;
            if (!ReadCatalog(candidate, out descriptor)) { return false; }
            var encoded = EncodeChecked(candidate, readable: true);
            if (!encoded.IsValid) { Error = encoded.Error; return false; }
            // null means create-only: existing targets and source aliases cannot be overwritten.
            var saved = store.Commit(key, encoded.Value, null);
            if (!saved.IsValid) { if (saved.Error.Code == "ConfigurationWriteConflict") { return Fail("ThemeExportTargetExists"); } Error = saved.Error; return false; }
            Error = null; return true; // Source text, accepted source and file stamp are unchanged.
        }
        private FeatureValidationResult<ThemeDefinitionSnapshot> Read(string text)
        {
            var parsed = _codec.Parse(PresentationDocumentKind.Theme, text);
            return parsed.IsValid ? new ThemeDefinitionValidator(_catalog).Validate(parsed.Value) : FeatureValidationResult<ThemeDefinitionSnapshot>.Failure(parsed.Error);
        }
        private FeatureValidationResult<string> EncodeChecked(ThemeDefinitionSnapshot theme, bool readable = false)
        {
            var encoded = _codec.EncodeTheme(theme, readable);
            if (!encoded.IsValid) { return encoded; }
            var reopened = Read(encoded.Value);
            return reopened.IsValid && SameTheme(theme, reopened.Value) ? encoded : FeatureValidationResult<string>.Failure(new FeatureDiagnostic("ThemeRoundTripMismatch", "theme.document"));
        }
        private static bool SameTheme(ThemeDefinitionSnapshot left, ThemeDefinitionSnapshot right)
        {
            if (left.Schema != right.Schema || left.ThemeId != right.ThemeId || left.Revision != right.Revision || left.Roles.Count != right.Roles.Count) { return false; }
            foreach (var pair in left.Roles)
            {
                ThemeRoleValue role;
                if (!right.Roles.TryGetValue(pair.Key, out role) || role.Kind != pair.Value.Kind || role.Value != pair.Value.Value) { return false; }
            }
            return true;
        }
        private bool Fail(string code) { Error = new FeatureDiagnostic(code, "theme.document"); return false; }
    }
}
