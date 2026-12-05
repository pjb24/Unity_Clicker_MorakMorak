using System;
using MorakMorak.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Serialized main-thread owner. Concrete parts stay private; arbitrary host ports cannot join a commit.
    public sealed class UnityThemeDecorationHost : IThemeDecorationHost, IDisposable
    {
        private sealed class Lease : IPreparedThemeDecoration
        {
            internal UnityThemeDecorationHost Owner;
            internal IPreparedThemeDecoration Ui, Objects;
            internal bool Published, Released;
            public string ThemeId { get; internal set; }
            public int ThemeRevision { get; internal set; }
            public long Generation { get; internal set; }
            public bool IsPublished { get { return Published && !Released; } }
            public bool IsValid { get { return !Owner._closed && !Released && Ui.IsValid && Objects.IsValid; } }
            public void Dispose() { Owner.Release(this); }
        }
        private readonly UnityThemeUiDecorationHost _ui;
        private readonly UnityThemeObjectDecorationHost _objects;
        private Lease _current, _pending;
        private long _generation, _lastPrepared;
        private bool _closed;
        public long CurrentGeneration { get { return _generation; } }
        public FeatureDiagnostic CleanupError { get { return _objects.CleanupError; } }

        public UnityThemeDecorationHost(VisualElement root, UnityThemeUiDecorationHost.Target[] targets,
            UnityThemeUiDecorationHost.Variant[] uiVariants, Transform anchor,
            UnityThemeObjectDecorationHost.Variant[] objectVariants, Shader[] hostShaders, long initialGeneration = 0)
        {
            // Object construction is read-only; UI construction normalizes only validated slot containers.
            _objects = new UnityThemeObjectDecorationHost(anchor, objectVariants, hostShaders, initialGeneration);
            _ui = new UnityThemeUiDecorationHost(root, targets, uiVariants, initialGeneration);
            _generation = initialGeneration; _lastPrepared = initialGeneration;
        }
        public FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
        {
            if (_closed) { return Fail("ThemeDecorationHostClosed"); }
            if (_pending != null) { return Fail("ThemeDecorationPreparationBusy"); }
            if (generation <= _lastPrepared) { return Fail("StaleThemeDecorationCandidate"); }
            // Keeps validation getters inside the concrete Unity supply, without external callbacks.
            if (theme != null && (!(assets is PreparedUnityThemeAssets) || !assets.IsValid
                || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision)) { return Fail("ThemeAssetIdentityMismatch"); }
            if (theme == null && assets != null) { return Fail("ThemeAssetIdentityMismatch"); }
            _lastPrepared = generation;
            IPreparedThemeDecoration ui = null, objects = null;
            try
            {
                var first = _ui.PrepareForComposition(theme, assets, generation);
                if (!first.IsValid) { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(first.Error); } ui = first.Value;
                var second = _objects.PrepareForComposition(theme, assets, generation);
                if (!second.IsValid) { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(second.Error); } objects = second.Value;
                if (!ui.IsValid || !objects.IsValid) { return Fail("InvalidPreparedThemeDecoration"); }
                _pending = new Lease { Owner = this, Ui = ui, Objects = objects, ThemeId = theme == null ? null : theme.ThemeId,
                    ThemeRevision = theme == null ? 0 : theme.Revision, Generation = generation };
                ui = null; objects = null;
                return FeatureValidationResult<IPreparedThemeDecoration>.Success(_pending);
            }
            finally
            {
                try { if (objects != null) { objects.Dispose(); } }
                finally { if (ui != null) { ui.Dispose(); } }
            }
        }
        public bool TryPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
        {
            var lease = candidate as Lease;
            if (_closed || lease == null || !ReferenceEquals(lease.Owner, this) || !ReferenceEquals(lease, _pending)
                || lease.Released || lease.Published || expectedGeneration != _generation) { return false; }
            // Finish ALL fallible checks on both outgoing and incoming parts before touching visibility.
            if (!_ui.CanPublish(lease.Ui, expectedGeneration) || !_objects.CanPublish(lease.Objects, expectedGeneration)) { return false; }
            // No validation/getters, callbacks, resource loading or hierarchy changes between these commits.
            // Concrete UI nodes and allowed native-only Object subtrees were checked synchronously above.
            _ui.CommitPublication(lease.Ui); _objects.CommitPublication(lease.Objects);
            if (_current != null) { _current.Published = false; }
            lease.Published = true; _current = lease; _pending = null; _generation = lease.Generation;
            return true;
        }
        private void Release(Lease lease)
        {
            if (lease.Released) { return; } lease.Released = true;
            try { try { lease.Ui.Dispose(); } finally { lease.Objects.Dispose(); } }
            finally
            {
                lease.Published = false;
                if (ReferenceEquals(_pending, lease)) { _pending = null; }
                if (ReferenceEquals(_current, lease)) { _current = null; }
            }
        }
        public void Dispose()
        {
            if (_closed) { return; }
            _closed = true;
            try { if (_pending != null) { Release(_pending); } }
            finally
            {
                try { if (_current != null) { Release(_current); } }
                finally { try { _ui.Dispose(); } finally { _objects.Dispose(); } }
            }
        }
        private static FeatureValidationResult<IPreparedThemeDecoration> Fail(string code)
        { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(new FeatureDiagnostic(code, "theme.slots")); }
    }
}
