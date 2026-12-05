using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // One published generation, borrowing a fixed set of authored anchor-local instances.
    public sealed class UnityAnchorThemeEffectOutput : IThemeEffectOutput, IDisposable
    {
        private const int NormalizedPrecision = 1 << 24;
        public sealed class Slot
        {
            public string EffectKey { get; }
            public string ContentId { get; }
            public GameObject SourcePrefab { get; }
            public Transform Anchor { get; }
            public GameObject Instance { get; }
            public Rect Area { get; }
            // Trusted host composition supplies original/instance correspondence, outside the prefab.
            public Slot(string key, string contentId, GameObject source, Transform anchor, GameObject instance, Rect area)
            { EffectKey = key; ContentId = contentId; SourcePrefab = source; Anchor = anchor; Instance = instance; Area = area; }
        }
        private sealed class Node
        {
            internal Transform Transform, Parent;
            internal int Children;
            internal bool Active;
            internal Component[] Components;
        }
        private sealed class Entry
        {
            internal Slot Slot;
            internal Vector3 Position;
            internal List<Node> Nodes = new List<Node>();
            internal List<ParticleSystem> Particles = new List<ParticleSystem>();
            internal Lease Current;
            internal bool Quarantined;
            internal UnityThemeEffectOutput.PanelFrame Frame;
        }
        private sealed class Lease : IThemeEffectLease
        {
            internal UnityAnchorThemeEffectOutput Owner;
            internal Entry Entry;
            internal bool Ended;
            internal Matrix4x4 CameraToWorld, Projection, AnchorToWorld;
            internal Rect CameraPixels, CameraViewport;
            public long Generation { get { return Owner.Generation; } }
            public bool IsActive { get { return Owner.Active(this); } }
            public void Cancel() { Owner.End(this); }
            public void Dispose() { Cancel(); }
        }
        private sealed class Role
        {
            internal ThemeAssetCatalogSnapshot.Effect Settings;
            internal GameObject Source;
            internal UnityThemeEffectOutput.PanelFrame Frame;
        }
        private readonly Dictionary<string, Role> _roles = new Dictionary<string, Role>(StringComparer.Ordinal);
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<Lease> _active = new List<Lease>();
        private readonly PreparedUnityThemeAssets _assets;
        private readonly GameplayStamp _execution;
        private readonly Shader[] _shaders;
        private long _lastRevision, _lastSequence = -1;
        public long Generation { get; }
        public bool IsClosed { get; private set; }
        public int PoolSize { get { return _entries.Count; } }
        public int ActiveCount { get { return _active.Count; } }
        public FeatureDiagnostic CleanupError { get; private set; }

        public UnityAnchorThemeEffectOutput(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets,
            GameplayStamp execution, long generation, Slot[] slots, Shader[] hostShaders)
            : this(theme, assets, execution, generation, slots, hostShaders, null) { }
        internal UnityAnchorThemeEffectOutput(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets,
            GameplayStamp execution, long generation, Slot[] slots, Shader[] hostShaders, IDictionary<string, UnityThemeEffectOutput.PanelFrame> panelFrames)
        {
            if (execution == null || slots == null || hostShaders == null) { throw new ArgumentNullException("effect output ports"); }
            if (generation < 0) { throw new ArgumentOutOfRangeException(nameof(generation)); }
            if (slots.Length > ThemeV2Limits.ConcurrentPerView) { throw new ArgumentException("ThemeEffectPoolBudgetExceeded", nameof(slots)); }
            _assets = assets; _execution = execution; _lastRevision = execution.Revision; Generation = generation; _shaders = (Shader[])hostShaders.Clone();
            if (theme != null)
            {
                if (assets == null || !assets.IsValid || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision)
                { throw new ArgumentException("ThemeAssetIdentityMismatch", nameof(assets)); }
                foreach (string name in new[] { "tap-success-effect", "purchase-success-effect" })
                {
                    ThemeRoleValue value; if (!theme.Roles.TryGetValue(name, out value)) { continue; }
                    if (value.Kind != ThemeRoleKind.EffectPrefab || assets.Catalog == null) { throw new ArgumentException("InvalidThemeEffectSettings"); }
                    var source = assets.GetAsset(name) as GameObject; ThemeAssetCatalogSnapshot.Effect settings = null;
                    foreach (var item in assets.Catalog.Effects) { if (item.Key == value.Value) { settings = item; break; } }
                    if (source == null || settings == null || settings.DurationMs < 1 || settings.DurationMs > ThemeV2Limits.EffectDurationMs
                        || settings.MaxConcurrent < 1 || settings.MaxConcurrent > ThemeV2Limits.ConcurrentPerRole) { throw new ArgumentException("InvalidThemeEffectSettings"); }
                    UnityThemeEffectOutput.PanelFrame frame = null;
                    if (settings.Space == "panel-local" && panelFrames != null)
                    { if (!panelFrames.TryGetValue(settings.Key, out frame) || frame == null || !frame.IsValid) { throw new ArgumentException("InvalidThemePanelFrame"); } }
                    else if (settings.Space != "anchor-local") { throw new ArgumentException("UnsupportedThemeEffectSpace"); }
                    var error = ThemePrefabRules.Check(source, _shaders); if (error != null) { throw new ArgumentException(error.Code); }
                    _roles.Add(name, new Role { Source = source, Settings = settings, Frame = frame });
                }
            }
            else if (assets != null) { throw new ArgumentException("ThemeAssetIdentityMismatch", nameof(assets)); }
            if (panelFrames != null)
            { foreach (var key in panelFrames.Keys) { if (!HasPanelKey(key)) { throw new ArgumentException("UnexpectedThemePanelFrame"); } } }
            var instances = new HashSet<GameObject>();
            foreach (var slot in slots)
            {
                Role role = null;
                if (slot != null) { foreach (var item in _roles.Values) { if (item.Settings.Key == slot.EffectKey) { role = item; break; } } }
                if (slot == null || role == null || slot.SourcePrefab == null || slot.SourcePrefab != role.Source || slot.Anchor == null || slot.Instance == null
                    || slot.Instance == slot.SourcePrefab || slot.Instance.transform.parent != slot.Anchor || slot.Instance.activeSelf || !instances.Add(slot.Instance)
                    || slot.SourcePrefab.transform == slot.Anchor || slot.SourcePrefab.transform.IsChildOf(slot.Anchor) || slot.Anchor.IsChildOf(slot.SourcePrefab.transform)
                    || slot.ContentId != null && string.IsNullOrWhiteSpace(slot.ContentId)
                    || !ValidArea(slot.Area)) { throw new ArgumentException("InvalidPreparedEffectSlot", nameof(slots)); }
                var error = ThemePrefabRules.Check(slot.Instance, _shaders); if (error != null) { throw new ArgumentException(error.Code); }
                var entry = new Entry { Slot = slot, Position = slot.Instance.transform.localPosition, Frame = role.Frame };
                if (!Finite(entry.Position.x) || !Finite(entry.Position.y) || !Finite(entry.Position.z)) { throw new ArgumentException("InvalidEffectPosition"); }
                var stack = new Stack<Transform>(); stack.Push(slot.Instance.transform);
                while (stack.Count > 0)
                {
                    var node = stack.Pop(); var components = node.GetComponents<Component>();
                    entry.Nodes.Add(new Node { Transform = node, Parent = node.parent, Children = node.childCount, Active = node.gameObject.activeSelf, Components = components });
                    foreach (var component in components) { var particles = component as ParticleSystem; if (particles != null) { entry.Particles.Add(particles); } }
                    for (int i = 0; i < node.childCount; i++) { stack.Push(node.GetChild(i)); }
                }
                foreach (var particles in entry.Particles) { if (particles.isPlaying || particles.particleCount != 0) { throw new ArgumentException("PreparedEffectMustBeInactive"); } }
                _entries.Add(entry);
            }
            foreach (var entry in _entries)
            {
                foreach (var other in _entries)
                {
                    if (entry.Slot.SourcePrefab == other.Slot.Instance || entry.Slot.Anchor == other.Slot.Instance.transform || entry.Slot.Anchor.IsChildOf(other.Slot.Instance.transform))
                    { throw new ArgumentException("OverlappingPreparedEffectSlots"); }
                    if (entry.Slot.EffectKey == other.Slot.EffectKey && entry.Slot.ContentId == other.Slot.ContentId
                        && (entry.Slot.Anchor != other.Slot.Anchor || entry.Slot.Area != other.Slot.Area)) { throw new ArgumentException("ConflictingEffectPlacement"); }
                }
            }
            foreach (var role in _roles)
            { if (!_entries.Exists(item => item.Slot.EffectKey == role.Value.Settings.Key && (role.Key == "tap-success-effect" ? item.Slot.ContentId == null : item.Slot.ContentId != null)))
                { throw new ArgumentException("MissingPreparedEffectSlot"); } }
        }

        public FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request)
        {
            if (IsClosed) { return Fail("ThemeEffectOutputClosed"); }
            if (request == null || request.Generation != Generation || !_execution.SameExecution(request.Stamp)) { return Fail("StaleThemeEffectRequest"); }
            if (request.Stamp.Revision <= _lastRevision || request.Sequence <= _lastSequence) { return Fail("DuplicateThemeEffectRequest"); }
            _lastRevision = request.Stamp.Revision; _lastSequence = request.Sequence;
            foreach (var lease in _active.ToArray()) { if (!Active(lease)) { End(lease); } }
            Role role; if (!_roles.TryGetValue(request.Action == "tap" ? "tap-success-effect" : "purchase-success-effect", out role)) { return Fail("ThemeEffectNotConfigured"); }
            if (_assets == null || !_assets.IsValid || role.Source == null) { return Fail("InvalidThemeEffectAssets"); }
            var sourceError = ThemePrefabRules.Check(role.Source, _shaders); if (sourceError != null) { return FeatureValidationResult<IThemeEffectLease>.Failure(sourceError); }
            int sameKey = 0; foreach (var active in _active) { if (active.Entry.Slot.EffectKey == role.Settings.Key) { sameKey++; } }
            if (_active.Count >= ThemeV2Limits.ConcurrentPerView || sameKey >= role.Settings.MaxConcurrent) { return Fail("PresentationEffectCapacityExceeded"); }
            Entry selected = null;
            foreach (var entry in _entries)
            {
                if (entry.Slot.EffectKey == role.Settings.Key && entry.Slot.ContentId == request.ContentId && entry.Current == null && !entry.Quarantined) { selected = entry; break; }
            }
            if (selected == null) { return Fail("PresentationEffectCapacityExceeded"); }
            if (!Safe(selected) || selected.Slot.Instance.activeSelf) { return Fail("InvalidPreparedEffectSlot"); }
            if (!selected.Slot.Anchor.gameObject.activeInHierarchy) { return Fail("ThemeEffectAnchorInactive"); }
            foreach (var particles in selected.Particles) { if (particles.isPlaying || particles.particleCount != 0) { return Fail("PreparedEffectMustBeInactive"); } }
            var area = selected.Slot.Area;
            var position = new Vector3(area.x + Unit(request.LocalX) * area.width, area.y + Unit(request.LocalY) * area.height, selected.Position.z);
            if (selected.Frame != null && !selected.Frame.TryProject(request, selected.Slot, selected.Position.z, out position)) { return Fail("ThemeEffectPanelProjectionFailed"); }
            var binding = new Lease { Owner = this, Entry = selected }; selected.Current = binding; _active.Add(binding);
            try
            {
                if (selected.Frame != null)
                {
                    binding.CameraToWorld = selected.Frame.Camera.cameraToWorldMatrix; binding.Projection = selected.Frame.Camera.projectionMatrix;
                    binding.CameraPixels = selected.Frame.Camera.pixelRect; binding.CameraViewport = selected.Frame.Camera.rect;
                    binding.AnchorToWorld = selected.Slot.Anchor.localToWorldMatrix;
                }
                selected.Slot.Instance.transform.localPosition = position;
                selected.Slot.Instance.SetActive(true);
                foreach (var particles in selected.Particles) { if (particles.gameObject.activeInHierarchy) { particles.Play(false); } }
                if (!Active(binding)) { End(binding); return Fail("ThemeEffectPlaybackInactive"); }
                return FeatureValidationResult<IThemeEffectLease>.Success(binding);
            }
            catch (Exception error)
            {
                End(binding); return FeatureValidationResult<IThemeEffectLease>.Failure(new FeatureDiagnostic("ThemeEffectPlaybackFailed", "theme.effect.output", details: error.GetType().Name));
            }
        }
        private bool Active(Lease lease)
        {
            if (lease.Ended || IsClosed || !ReferenceEquals(lease.Entry.Current, lease) || _assets == null || !_assets.IsValid
                || !Safe(lease.Entry) || !lease.Entry.Slot.Instance.activeInHierarchy) { return false; }
            var frame = lease.Entry.Frame;
            if (frame != null && (!frame.IsValid || !frame.Camera.cameraToWorldMatrix.Equals(lease.CameraToWorld) || !frame.Camera.projectionMatrix.Equals(lease.Projection)
                || !frame.Camera.pixelRect.Equals(lease.CameraPixels) || !frame.Camera.rect.Equals(lease.CameraViewport)
                || !lease.Entry.Slot.Anchor.localToWorldMatrix.Equals(lease.AnchorToWorld))) { return false; }
            if (lease.Entry.Particles.Count == 0) { return true; }
            foreach (var particles in lease.Entry.Particles) { if (particles.isPlaying || particles.particleCount > 0) { return true; } }
            return false;
        }
        private bool Safe(Entry entry)
        {
            var slot = entry.Slot;
            if (slot.Anchor == null || slot.Instance == null || slot.Instance.transform.parent != slot.Anchor || ThemePrefabRules.Check(slot.Instance, _shaders) != null) { return false; }
            foreach (var node in entry.Nodes)
            {
                if (node.Transform == null || node.Transform.parent != node.Parent || node.Transform.childCount != node.Children
                    || node.Transform != slot.Instance.transform && node.Transform.gameObject.activeSelf != node.Active) { return false; }
                var components = node.Transform.GetComponents<Component>(); if (components.Length != node.Components.Length) { return false; }
                for (int i = 0; i < components.Length; i++) { if (components[i] == null || components[i] != node.Components[i]) { return false; } }
            }
            return true;
        }
        private void End(Lease lease)
        {
            if (lease.Ended) { return; } lease.Ended = true; _active.Remove(lease);
            if (!ReferenceEquals(lease.Entry.Current, lease)) { return; }
            var entry = lease.Entry; entry.Current = null;
            if (!Safe(entry)) { entry.Quarantined = true; CleanupError = new FeatureDiagnostic("UnsafeEffectCleanupSkipped", "theme.effect.output"); return; }
            foreach (var particles in entry.Particles)
            {
                try { particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); }
                catch (Exception error) { CleanupFailed(entry, error); }
            }
            try { entry.Slot.Instance.SetActive(false); entry.Slot.Instance.transform.localPosition = entry.Position; }
            catch (Exception error) { CleanupFailed(entry, error); }
        }
        private void CleanupFailed(Entry entry, Exception error)
        { entry.Quarantined = true; CleanupError = new FeatureDiagnostic("ThemeEffectCleanupFailed", "theme.effect.output", details: error.GetType().Name); }
        public void CancelAll() { foreach (var lease in _active.ToArray()) { End(lease); } }
        public void Dispose() { if (IsClosed) { return; } CancelAll(); IsClosed = true; }
        private static bool ValidArea(Rect area)
        { return Finite(area.x) && Finite(area.y) && Finite(area.width) && Finite(area.height) && Finite(area.xMax) && Finite(area.yMax) && area.width > 0 && area.height > 0; }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private bool HasPanelKey(string key)
        { foreach (var role in _roles.Values) { if (role.Settings.Key == key && role.Frame != null) { return true; } } return false; }
        // Presentation-only binary fraction: bounded conversion also handles arbitrarily large exact inputs.
        internal static float Unit(ExactValue value) { return (int)(value.Numerator * NormalizedPrecision / value.Denominator) / (float)NormalizedPrecision; }
        private static FeatureValidationResult<IThemeEffectLease> Fail(string code)
        { return FeatureValidationResult<IThemeEffectLease>.Failure(new FeatureDiagnostic(code, "theme.effect.output")); }
    }
}
