using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // Borrows explicitly preplaced instances. Never instantiates, reparents or destroys objects.
    public sealed class UnityThemeObjectDecorationHost : IThemeDecorationHost, IDisposable
    {
        public sealed class Variant
        {
            public string ThemeId { get; }
            public GameObject SourcePrefab { get; }
            public GameObject Instance { get; }
            // Trusted host composition supplies this source/instance mapping before Play.
            // Runtime checks typed source identity, not an Editor prefab-connection certificate.
            public Variant(string themeId, GameObject sourcePrefab, GameObject instance)
            { ThemeId = themeId; SourcePrefab = sourcePrefab; Instance = instance; }
        }
        private sealed class Node
        {
            internal Transform Transform, Parent;
            internal Component[] Components;
            internal int Children;
            internal bool Active;
        }
        private sealed class Lease : IPreparedThemeDecoration
        {
            internal UnityThemeObjectDecorationHost Owner;
            internal IPreparedThemeAssets Assets;
            internal Variant Variant;
            internal List<Node> Nodes;
            internal bool Released, Published;
            public string ThemeId { get; internal set; }
            public int ThemeRevision { get; internal set; }
            public long Generation { get; internal set; }
            public bool IsValid { get { return Owner.Valid(this); } }
            public bool IsPublished { get { return Published && !Released; } }
            public void Dispose() { Owner.Release(this); }
        }
        private readonly Transform _anchor;
        private readonly Variant[] _variants;
        private readonly Shader[] _shaders;
        private Lease _current, _pending;
        private long _generation, _lastPrepared;
        private bool _closed;
        public long CurrentGeneration { get { return _generation; } }
        public FeatureDiagnostic CleanupError { get; private set; }

        public UnityThemeObjectDecorationHost(Transform anchor, Variant[] variants, Shader[] hostShaders, long initialGeneration = 0)
        {
            if (anchor == null || variants == null || hostShaders == null) { throw new ArgumentNullException("preplaced object slots"); }
            if (initialGeneration < 0) { throw new ArgumentOutOfRangeException(nameof(initialGeneration)); }
            _anchor = anchor; _variants = (Variant[])variants.Clone(); _shaders = (Shader[])hostShaders.Clone();
            _generation = initialGeneration; _lastPrepared = initialGeneration;
            var ids = new HashSet<string>(StringComparer.Ordinal); var instances = new HashSet<GameObject>();
            foreach (var variant in _variants)
            {
                if (variant == null || string.IsNullOrWhiteSpace(variant.ThemeId) || variant.SourcePrefab == null
                    || variant.Instance == null || variant.SourcePrefab == variant.Instance || !CanTouch(variant)
                    || variant.SourcePrefab.transform == anchor || variant.SourcePrefab.transform.IsChildOf(anchor) || anchor.IsChildOf(variant.SourcePrefab.transform)
                    || variant.Instance.activeSelf || !ids.Add(variant.ThemeId) || !instances.Add(variant.Instance))
                { throw new ArgumentException("InvalidPreparedDecorationVariant", nameof(variants)); }
                foreach (var other in _variants)
                {
                    if (other != null && other.Instance != null && variant.SourcePrefab == other.Instance)
                    { throw new ArgumentException("DecorationSourceIsOwnedInstance", nameof(variants)); }
                }
            }
        }

        public FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
        { return Prepare(theme, assets, generation, false); }
        internal FeatureValidationResult<IPreparedThemeDecoration> PrepareForComposition(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
        { return Prepare(theme, assets, generation, true); }
        private FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation, bool composed)
        {
            if (_closed) { return Fail("ThemeDecorationHostClosed"); }
            if (_anchor == null) { return Fail("MissingPreparedDecorationSlot"); }
            if (_pending != null) { return Fail("ThemeDecorationPreparationBusy"); }
            if (generation <= _lastPrepared) { return Fail("StaleThemeDecorationCandidate"); }
            if (theme != null && (assets == null || !assets.IsValid || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision))
            { return Fail("ThemeAssetIdentityMismatch"); }
            if (!composed && theme != null && (theme.Roles.ContainsKey("tap-surface") || theme.Roles.ContainsKey("automation-row")))
            { return Fail("UnsupportedThemeDecorationRole"); }
            Variant selected = null; var nodes = new List<Node>(); ThemeRoleValue role;
            if (theme != null && theme.Roles.TryGetValue("scene-decoration", out role))
            {
                if (role.Kind != ThemeRoleKind.ObjectPrefab) { return Fail("ThemeRoleKindMismatch"); }
                var typed = assets as PreparedUnityThemeAssets;
                var source = typed == null ? null : typed.GetAsset("scene-decoration") as GameObject;
                if (source == null) { return Fail("UnityThemeAssetTypeMismatch"); }
                foreach (var variant in _variants) { if (variant.ThemeId == theme.ThemeId) { selected = variant; break; } }
                if (selected == null || !CanTouch(selected) || selected.SourcePrefab != source) { return Fail("MissingPreparedDecorationSlot"); }
                if (InUse(selected.Instance)) { return Fail("ThemeDecorationSlotInUse"); }
                if (selected.Instance.activeSelf) { return Fail("PreparedDecorationMustBeInactive"); }
                var error = ThemePrefabRules.Check(source, _shaders) ?? ThemePrefabRules.Check(selected.Instance, _shaders);
                if (error != null) { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(error); }
                var stack = new Stack<Transform>(); stack.Push(selected.Instance.transform);
                while (stack.Count != 0)
                {
                    var item = stack.Pop(); nodes.Add(new Node { Transform = item, Parent = item.parent, Children = item.childCount,
                        Components = item.GetComponents<Component>(), Active = item.gameObject.activeSelf });
                    for (int index = 0; index < item.childCount; index++) { stack.Push(item.GetChild(index)); }
                }
                if (!ParticlesStopped(nodes)) { return Fail("PreparedDecorationMustBeInactive"); }
            }
            _pending = new Lease { Owner = this, Assets = assets, Variant = selected, Nodes = nodes,
                ThemeId = theme == null ? null : theme.ThemeId, ThemeRevision = theme == null ? 0 : theme.Revision, Generation = generation };
            _lastPrepared = generation;
            return FeatureValidationResult<IPreparedThemeDecoration>.Success(_pending);
        }

        public bool TryPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
        {
            if (!CanPublish(candidate, expectedGeneration)) { return false; }
            CommitPublication(candidate); return true;
        }
        internal bool CanPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
        {
            var lease = candidate as Lease;
            if (_closed || lease == null || !ReferenceEquals(lease.Owner, this) || !ReferenceEquals(lease, _pending)
                || lease.Published || expectedGeneration != _generation || !Valid(lease)) { return false; }
            // SetActive must not invoke user scripts injected into the outgoing subtree, either.
            if (_current != null && !SafeInstance(_current)) { return false; }
            return true;
        }
        internal void CommitPublication(IPreparedThemeDecoration candidate)
        {
            var lease = (Lease)candidate;
            if (_current != null) { if (_current.Variant != null) { _current.Variant.Instance.SetActive(false); } _current.Published = false; }
            if (lease.Variant != null) { lease.Variant.Instance.SetActive(true); }
            lease.Published = true; _current = lease; _pending = null; _generation = lease.Generation;
        }
        private bool Valid(Lease lease)
        {
            if (_closed || lease.Released || lease.Assets != null && !lease.Assets.IsValid || !SafeInstance(lease)) { return false; }
            if (lease.Variant == null) { return true; }
            var variant = lease.Variant;
            if (variant.SourcePrefab == null || ThemePrefabRules.Check(variant.SourcePrefab, _shaders) != null
                || variant.Instance.activeSelf != lease.Published) { return false; }
            var typed = lease.Assets as PreparedUnityThemeAssets;
            return typed != null && typed.GetAsset("scene-decoration") == variant.SourcePrefab;
        }
        private bool SafeInstance(Lease lease)
        {
            if (lease.Variant == null) { return _anchor != null; }
            if (!CanTouch(lease.Variant) || ThemePrefabRules.Check(lease.Variant.Instance, _shaders) != null) { return false; }
            foreach (var node in lease.Nodes)
            {
                if (node.Transform == null || node.Transform.parent != node.Parent || node.Transform.childCount != node.Children
                    || node.Transform != lease.Variant.Instance.transform && node.Transform.gameObject.activeSelf != node.Active) { return false; }
                var components = node.Transform.GetComponents<Component>(); if (components.Length != node.Components.Length) { return false; }
                for (int index = 0; index < components.Length; index++) { if (components[index] == null || components[index] != node.Components[index]) { return false; } }
            }
            return ParticlesStopped(lease.Nodes);
        }
        private static bool ParticlesStopped(List<Node> nodes)
        {
            foreach (var node in nodes)
            {
                foreach (var component in node.Components)
                {
                    var particles = component as ParticleSystem;
                    if (particles != null && (particles.isPlaying || particles.particleCount != 0)) { return false; }
                }
            }
            return true;
        }
        private bool CanTouch(Variant variant)
        { return _anchor != null && variant.Instance != null && variant.Instance.transform.parent == _anchor; }
        private bool InUse(GameObject instance)
        { return _current != null && _current.Variant != null && _current.Variant.Instance == instance; }
        private void Release(Lease lease)
        {
            if (lease.Released) { return; } lease.Released = true;
            if (lease.Variant != null && (!InUse(lease.Variant.Instance) || ReferenceEquals(_current, lease)))
            {
                if (SafeInstance(lease)) { lease.Variant.Instance.SetActive(false); }
                else { CleanupError = Error("UnsafeDecorationCleanupSkipped"); }
            }
            lease.Published = false;
            if (ReferenceEquals(_current, lease)) { _current = null; }
            if (ReferenceEquals(_pending, lease)) { _pending = null; }
        }
        public void Dispose()
        {
            if (_closed) { return; }
            if (_pending != null) { Release(_pending); } if (_current != null) { Release(_current); } _closed = true;
        }
        private static FeatureDiagnostic Error(string code) { return new FeatureDiagnostic(code, "theme.object.slots"); }
        private static FeatureValidationResult<IPreparedThemeDecoration> Fail(string code)
        { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(Error(code)); }
    }
}
