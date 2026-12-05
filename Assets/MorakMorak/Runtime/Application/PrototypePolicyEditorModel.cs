using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class PrototypePolicyEditorModel : IDisposable
    {
        private readonly IConfigurationStore _store;
        private readonly IPrototypePolicyCodec _codec;
        private readonly PrototypePolicyValidator _validator;
        private readonly List<string> _undo = new List<string>(), _redo = new List<string>();
        private PrototypePolicySnapshot _savedPolicy;
        private bool _busy, _closed;
        public string Key { get; private set; }
        public string Text { get; private set; } = "";
        public string SavedText { get; private set; } = "";
        public string FileVersion { get; private set; }
        public int HighWaterRevision { get; private set; }
        public PrototypePolicySnapshot Validated { get; private set; }
        public FeatureDiagnostic Error { get; private set; }
        public IReadOnlyList<PrototypePolicyEditRow> Rows { get; private set; } = new PrototypePolicyEditRow[0];
        public bool IsDirty { get { return Text != SavedText; } }
        public bool IsValidated { get; private set; }
        public bool CanUndo { get { return _undo.Count > 0; } }
        public bool CanRedo { get { return _redo.Count > 0; } }

        public PrototypePolicyEditorModel(IConfigurationStore store, IPrototypePolicyCodec codec, PrototypePolicyValidator validator)
        {
            if (store == null || codec == null || validator == null)
            {
                throw new ArgumentNullException("policy editor dependencies");
            }
            _store = store; _codec = codec; _validator = validator;
        }

        public FeatureValidationResult<PrototypePolicySnapshot> Open(string key, bool discardChanges = false)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure(blocked);
            }
            if (IsDirty && !discardChanges)
            {
                return Fail("UnsavedPolicyEdits", "editor");
            }
            _busy = true;
            try
            {
                FeatureValidationResult<ConfigurationFileSnapshot> read = _store.Read(key);
                if (!read.IsValid)
                {
                    return Failure(read.Error);
                }
                FeatureValidationResult<PrototypePolicySnapshot> result = ReadPolicy(read.Value.Text);
                if (!result.IsValid)
                {
                    return Failure(result.Error);
                }
                if (key == Key && _savedPolicy != null && result.Value.Revision < _savedPolicy.Revision)
                {
                    return Fail("StalePrototypePolicyRevision", "policyRevision");
                }
                if (key == Key && _savedPolicy != null && result.Value.Revision == _savedPolicy.Revision
                    && PrototypePolicyIdentity.Compute(result.Value) != PrototypePolicyIdentity.Compute(_savedPolicy)) { return Fail("PrototypePolicyRevisionConflict", "policyRevision"); }
                bool same = key == Key;
                Key = key; Text = read.Value.Text; SavedText = Text; FileVersion = read.Value.Version;
                _savedPolicy = result.Value; Validated = result.Value; IsValidated = true;
                HighWaterRevision = same ? Math.Max(HighWaterRevision, result.Value.Revision) : result.Value.Revision;
                _undo.Clear(); _redo.Clear(); Error = null; RefreshRows();
                return result;
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<PrototypePolicySnapshot> Restore(string key, string text, string saved, string version, int highWater)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure(blocked);
            }
            FeatureValidationResult<PrototypePolicySnapshot> basis = ReadPolicy(saved);
            FeatureValidationResult<object> draft = _codec.Parse(text);
            if (!basis.IsValid)
            {
                return Failure(basis.Error);
            }
            if (!draft.IsValid)
            {
                return Failure(draft.Error);
            }
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(version))
            {
                return Fail("InvalidPrototypeSource", "restore");
            }
            // Restore only the draft and its original CAS baseline, never an Apply/execution permit.
            Key = key; Text = text; SavedText = saved; FileVersion = version; _savedPolicy = basis.Value;
            Dictionary<string, object> root = draft.Value as Dictionary<string, object>;
            object draftRevision;
            int observed = 0;
            if (root != null && root.TryGetValue("policyRevision", out draftRevision) && (draftRevision is int || draftRevision is long))
            {
                // JSON integer tokens are Int64; retain only revisions within the policy's Int32 range.
                long revision = Convert.ToInt64(draftRevision, System.Globalization.CultureInfo.InvariantCulture);
                if (revision >= 1 && revision <= int.MaxValue) { observed = (int)revision; }
            }
            HighWaterRevision = Math.Max(Math.Max(highWater, basis.Value.Revision), observed); Validated = basis.Value; IsValidated = false;
            _undo.Clear(); _redo.Clear(); RefreshRows(); Error = null;
            return basis;
        }

        public FeatureValidationResult<string> SetNumber(string id, string field, string value)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return FeatureValidationResult<string>.Failure(blocked);
            }
            if (_savedPolicy == null)
            {
                return TextFailure("MissingPrototypePolicy");
            }
            if (HighWaterRevision == int.MaxValue)
            {
                return TextFailure("PrototypePolicyRevisionExhausted");
            }
            FeatureValidationResult<string> edited = _codec.EditNumber(Text, id, field, value, HighWaterRevision + 1);
            if (!edited.IsValid)
            {
                Error = edited.Error;
                return edited;
            }
            Push(_undo, Text); _redo.Clear(); Text = edited.Value; HighWaterRevision++; IsValidated = false; Error = null; RefreshRows();
            return edited;
        }

        public FeatureValidationResult<string> Undo()
        {
            return Move(_undo, _redo);
        }
        public FeatureValidationResult<string> Redo()
        {
            return Move(_redo, _undo);
        }

        public FeatureValidationResult<PrototypePolicySnapshot> Validate()
        {
            FeatureDiagnostic blocked = RequestError();
            return blocked == null ? ValidateCore() : Failure(blocked);
        }

        public FeatureValidationResult<PrototypePolicySnapshot> Save()
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure(blocked);
            }
            _busy = true;
            try
            {
                FeatureValidationResult<PrototypePolicySnapshot> candidate = ValidateCore();
                if (!candidate.IsValid)
                {
                    return candidate;
                }
                FeatureValidationResult<string> encoded = _codec.Encode(candidate.Value);
                if (!encoded.IsValid)
                {
                    return Failure(encoded.Error);
                }
                FeatureValidationResult<PrototypePolicySnapshot> roundTrip = ReadPolicy(encoded.Value);
                if (!roundTrip.IsValid)
                {
                    return Failure(roundTrip.Error);
                }
                if (roundTrip.Value.Revision != candidate.Value.Revision || PrototypePolicyIdentity.Compute(roundTrip.Value) != PrototypePolicyIdentity.Compute(candidate.Value))
                {
                    return Fail("PrototypePolicyRoundTripMismatch", "prototype");
                }
                FeatureValidationResult<ConfigurationFileSnapshot> saved = _store.Commit(Key, encoded.Value, FileVersion);
                if (saved == null)
                {
                    return Fail("MissingPolicyStoreResult", "store");
                }
                if (!saved.IsValid)
                {
                    return Failure(saved.Error);
                }
                if (saved.Value.Text != encoded.Value || string.IsNullOrEmpty(saved.Value.Version))
                {
                    return Fail("PrototypePolicyRoundTripMismatch", "store");
                }
                Text = saved.Value.Text; SavedText = Text; FileVersion = saved.Value.Version; _savedPolicy = candidate.Value;
                IsValidated = true; Error = null; RefreshRows();
                return candidate;
            }
            finally
            {
                _busy = false;
            }
        }

        public void Dispose()
        {
            _closed = true;
        }

        private FeatureValidationResult<PrototypePolicySnapshot> ValidateCore()
        {
            FeatureValidationResult<PrototypePolicySnapshot> result = ReadPolicy(Text);
            if (!result.IsValid)
            {
                IsValidated = false;
                return Failure(result.Error);
            }
            if (_savedPolicy == null)
            {
                return Fail("MissingPrototypePolicy", "editor");
            }
            if (result.Value.Revision < _savedPolicy.Revision)
            {
                return Fail("StalePrototypePolicyRevision", "policyRevision");
            }
            if (PrototypePolicyIdentity.Compute(result.Value) != PrototypePolicyIdentity.Compute(_savedPolicy) && result.Value.Revision <= _savedPolicy.Revision)
            {
                return Fail("PrototypePolicyRevisionConflict", "policyRevision");
            }
            Validated = result.Value; HighWaterRevision = Math.Max(HighWaterRevision, result.Value.Revision); IsValidated = true; Error = null;
            return result;
        }

        private FeatureValidationResult<PrototypePolicySnapshot> ReadPolicy(string text)
        {
            FeatureValidationResult<object> parsed = _codec.Parse(text);
            return parsed.IsValid ? _validator.Validate(parsed.Value) : FeatureValidationResult<PrototypePolicySnapshot>.Failure(parsed.Error);
        }

        private FeatureValidationResult<string> Move(List<string> source, List<string> destination)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return FeatureValidationResult<string>.Failure(blocked);
            }
            if (source.Count == 0)
            {
                return TextFailure("NoPolicyHistory");
            }
            if (HighWaterRevision == int.MaxValue)
            {
                return TextFailure("PrototypePolicyRevisionExhausted");
            }
            FeatureValidationResult<string> edited = _codec.EditNumber(source[source.Count - 1], null, null, null, HighWaterRevision + 1);
            if (!edited.IsValid)
            {
                Error = edited.Error;
                return edited;
            }
            Push(destination, Text); source.RemoveAt(source.Count - 1); Text = edited.Value; HighWaterRevision++; IsValidated = false; Error = null; RefreshRows();
            return edited;
        }

        private void RefreshRows()
        {
            List<PrototypePolicyEditRow> rows = new List<PrototypePolicyEditRow>();
            FeatureValidationResult<object> parsed = _codec.Parse(Text);
            Dictionary<string, object> root = parsed.IsValid ? parsed.Value as Dictionary<string, object> : null;
            object value;
            object[] definitions = root != null && root.TryGetValue("automations", out value) ? value as object[] : null;
            if (definitions != null)
            {
                foreach (object definition in definitions)
                {
                    Dictionary<string, object> row = definition as Dictionary<string, object>;
                    if (row == null || !row.ContainsKey("id") || !row.ContainsKey("displayName"))
                    {
                        continue;
                    }
                    rows.Add(new PrototypePolicyEditRow(row["id"] as string, row["displayName"] as string,
                        Field(row, "basePrice"), Field(row, "growthRatio"), Field(row, "production"), Field(row, "periodSeconds")));
                }
            }
            Rows = rows.AsReadOnly();
        }

        private static string Field(Dictionary<string, object> row, string key)
        {
            object value;
            return row.TryGetValue(key, out value) ? value as string : "";
        }
        private static void Push(List<string> history, string text)
        {
            history.Add(text);
            while (history.Count > 32 || Characters(history) > 4194304)
            {
                history.RemoveAt(0);
            }
        }
        private static long Characters(List<string> history) { long total = 0; foreach (string text in history) { total += text.Length; } return total; }
        private FeatureDiagnostic RequestError()
        {
            return _closed ? new FeatureDiagnostic("PolicyEditorClosed", "editor") : _busy ? new FeatureDiagnostic("PolicyEditorRequestInProgress", "editor") : null;
        }
        private FeatureValidationResult<string> TextFailure(string code)
        {
            Error = new FeatureDiagnostic(code, "editor");
            return FeatureValidationResult<string>.Failure(Error);
        }
        private FeatureValidationResult<PrototypePolicySnapshot> Fail(string code, string field)
        {
            return Failure(new FeatureDiagnostic(code, field));
        }
        private FeatureValidationResult<PrototypePolicySnapshot> Failure(FeatureDiagnostic error)
        {
            Error = error;
            return FeatureValidationResult<PrototypePolicySnapshot>.Failure(error);
        }
    }
}
