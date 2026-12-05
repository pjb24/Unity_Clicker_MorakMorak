using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Only validates/binds existing authored instances. Never clones, adds or reparents a visual tree.
    public sealed class UnityThemeUiDecorationHost : IThemeDecorationHost, IDisposable
    {
        public sealed class Target
        {
            public string Role { get; }
            public string ContentId { get; }
            public VisualElement Container { get; }
            public Target(string role, string contentId, VisualElement container)
            { Role = role; ContentId = contentId ?? ""; Container = container; }
        }
        public sealed class Variant
        {
            public string ThemeId { get; }
            public Target Target { get; }
            public TemplateContainer Instance { get; }
            public Variant(string themeId, Target target, TemplateContainer instance)
            { ThemeId = themeId; Target = target; Instance = instance; }
        }
        private sealed class Node
        {
            internal VisualElement Element, Parent;
            internal int Children;
            internal string Name;
        }
        private sealed class Selection
        {
            internal Variant Variant;
            internal VisualTreeAsset Source;
            internal List<Node> Nodes;
        }
        private sealed class Lease : IPreparedThemeDecoration
        {
            internal UnityThemeUiDecorationHost Owner;
            internal IPreparedThemeAssets Assets;
            internal List<Selection> Selected;
            internal bool Released, Published;
            public string ThemeId { get; internal set; }
            public int ThemeRevision { get; internal set; }
            public long Generation { get; internal set; }
            public bool IsPublished { get { return Published && !Released; } }
            public bool IsValid { get { return Owner.Valid(this); } }
            public void Dispose() { Owner.Release(this); }
        }
        private readonly VisualElement _root;
        private readonly Target[] _targets;
        private readonly Variant[] _variants;
        private Lease _current, _pending;
        private long _generation, _lastPrepared;
        private bool _closed;
        public long CurrentGeneration { get { return _generation; } }

        // Each target is an explicitly marked host-owned decoration slot; contentId identifies a row.
        public UnityThemeUiDecorationHost(VisualElement root, Target[] targets, Variant[] variants, long initialGeneration = 0)
        {
            if (root == null || targets == null || variants == null) { throw new ArgumentNullException("authored UI slots"); }
            if (initialGeneration < 0) { throw new ArgumentOutOfRangeException(nameof(initialGeneration)); }
            _root = root; _targets = (Target[])targets.Clone(); _variants = (Variant[])variants.Clone();
            _generation = initialGeneration; _lastPrepared = initialGeneration;
            var containers = new HashSet<VisualElement>(); var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var target in _targets)
            {
                if (target == null || target.Role != "tap-surface" && target.Role != "automation-row"
                    || target.Role == "tap-surface" && target.ContentId.Length != 0 || target.Role == "automation-row" && string.IsNullOrWhiteSpace(target.ContentId)
                    || target.Container == null || target.Container.GetType() != typeof(VisualElement) || ReferenceEquals(target.Container, root)
                    || !root.Contains(target.Container) || !target.Container.ClassListContains("theme-decoration-slot")
                    || !containers.Add(target.Container) || !keys.Add(target.Role + ":" + target.ContentId))
                { throw new ArgumentException("InvalidPreparedDecorationTarget", nameof(targets)); }
            }
            var instances = new HashSet<TemplateContainer>(); var mappings = new HashSet<string>(StringComparer.Ordinal);
            foreach (var variant in _variants)
            {
                if (variant == null || string.IsNullOrWhiteSpace(variant.ThemeId) || Array.IndexOf(_targets, variant.Target) < 0
                    || variant.Instance == null || variant.Instance.GetType() != typeof(TemplateContainer) || !CanTouch(variant)
                    || !Hidden(variant.Instance) || !instances.Add(variant.Instance)
                    || !mappings.Add(variant.ThemeId + ":" + variant.Target.Role + ":" + variant.Target.ContentId))
                { throw new ArgumentException("InvalidPreparedDecorationVariant", nameof(variants)); }
            }
            // All structural checks finish before modifying the explicitly owned decoration containers.
            foreach (var target in _targets) { target.Container.pickingMode = PickingMode.Ignore; target.Container.focusable = false; target.Container.style.overflow = Overflow.Hidden; }
        }

        public FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
        { return Prepare(theme, assets, generation, false); }
        internal FeatureValidationResult<IPreparedThemeDecoration> PrepareForComposition(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
        { return Prepare(theme, assets, generation, true); }
        private FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation, bool composed)
        {
            if (_closed) { return Fail("ThemeDecorationHostClosed"); }
            if (_pending != null) { return Fail("ThemeDecorationPreparationBusy"); }
            if (generation <= _lastPrepared) { return Fail("StaleThemeDecorationCandidate"); }
            if (theme != null && (assets == null || !assets.IsValid || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision)) { return Fail("ThemeAssetIdentityMismatch"); }
            if (!composed && theme != null && theme.Roles.ContainsKey("scene-decoration")) { return Fail("UnsupportedThemeDecorationRole"); }
            var selected = new List<Selection>();
            if (theme != null)
            {
                foreach (string role in new[] { "tap-surface", "automation-row" })
                {
                    ThemeRoleValue value; if (!theme.Roles.TryGetValue(role, out value)) { continue; }
                    if (value.Kind != ThemeRoleKind.UiTemplate) { return Fail("ThemeRoleKindMismatch"); }
                    var typed = assets as PreparedUnityThemeAssets;
                    var source = typed == null ? null : typed.GetAsset(role) as VisualTreeAsset;
                    if (source == null) { return Fail("UnityThemeAssetTypeMismatch"); }
                    int matches = 0;
                    foreach (var target in _targets)
                    {
                        if (target.Role != role) { continue; }
                        matches++; Variant found = null;
                        foreach (var variant in _variants) { if (ReferenceEquals(variant.Target, target) && variant.ThemeId == theme.ThemeId) { found = variant; break; } }
                        if (found == null || !CanTouch(found) || found.Instance.templateSource != source) { return Fail("MissingPreparedDecorationSlot"); }
                        if (InUse(found.Instance)) { return Fail("ThemeDecorationSlotInUse"); }
                        if (!Hidden(found.Instance)) { return Fail("PreparedDecorationMustBeInactive"); }
                        List<Node> nodes; var error = Inspect(found.Instance, out nodes);
                        if (error != null) { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(error); }
                        selected.Add(new Selection { Variant = found, Source = source, Nodes = nodes });
                    }
                    if (matches == 0) { return Fail("MissingPreparedDecorationSlot"); }
                }
            }
            // Mutate only the selected hidden decoration subtrees, after every target has validated.
            foreach (var selection in selected)
            {
                selection.Variant.Instance.pickingMode = PickingMode.Ignore; selection.Variant.Instance.focusable = false; selection.Variant.Instance.style.overflow = Overflow.Hidden;
                foreach (var node in selection.Nodes)
                {
                    node.Element.pickingMode = PickingMode.Ignore; node.Element.focusable = false;
                    var label = node.Element as Label; if (label != null) { label.enableRichText = false; }
                }
            }
            _pending = new Lease { Owner = this, Assets = assets, ThemeId = theme == null ? null : theme.ThemeId,
                ThemeRevision = theme == null ? 0 : theme.Revision, Generation = generation, Selected = selected };
            _lastPrepared = generation;
            return FeatureValidationResult<IPreparedThemeDecoration>.Success(_pending);
        }

        public bool TryPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
        {
            if (!CanPublish(candidate, expectedGeneration)) { return false; }
            CommitPublication(candidate); return true;
        }
        // Only the sealed combined host may validate both parts before either commit. Main thread only.
        internal bool CanPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
        {
            var lease = candidate as Lease;
            if (_closed || lease == null || !ReferenceEquals(lease.Owner, this) || !ReferenceEquals(lease, _pending)
                || expectedGeneration != _generation || lease.Published || !Valid(lease)) { return false; }
            if (_current != null) { foreach (var selection in _current.Selected) { if (!CanTouch(selection.Variant)) { return false; } } }
            return true;
        }
        internal void CommitPublication(IPreparedThemeDecoration candidate)
        {
            var lease = (Lease)candidate;
            // Verified built-in VisualElements only. Display changes queue style/layout, not hierarchy changes.
            if (_current != null) { foreach (var selection in _current.Selected) { selection.Variant.Instance.style.display = DisplayStyle.None; } _current.Published = false; }
            foreach (var selection in lease.Selected) { selection.Variant.Instance.style.display = DisplayStyle.Flex; }
            lease.Published = true; _current = lease; _pending = null; _generation = lease.Generation;
        }

        private bool Valid(Lease lease)
        {
            if (_closed || lease.Released || lease.Assets != null && !lease.Assets.IsValid) { return false; }
            foreach (var selection in lease.Selected)
            {
                var variant = selection.Variant;
                if (!CanTouch(variant) || selection.Source == null || variant.Instance.templateSource != selection.Source
                    || variant.Instance.childCount != 1 || variant.Instance.pickingMode != PickingMode.Ignore || variant.Instance.focusable
                    || variant.Target.Container.pickingMode != PickingMode.Ignore || variant.Target.Container.focusable
                    || (lease.Published ? Hidden(variant.Instance) : !Hidden(variant.Instance))) { return false; }
                foreach (var node in selection.Nodes)
                {
                    if (!ReferenceEquals(node.Element.parent, node.Parent) || node.Element.childCount != node.Children
                        || node.Element.pickingMode != PickingMode.Ignore || node.Element.focusable || node.Element.name != node.Name) { return false; }
                    var label = node.Element as Label; if (label != null && label.enableRichText) { return false; }
                }
                var root = variant.Instance[0];
                if (root.name != "theme-decoration-root" || !root.ClassListContains("theme-decoration")) { return false; }
            }
            return true;
        }
        private static FeatureDiagnostic Inspect(TemplateContainer instance, out List<Node> nodes)
        {
            nodes = new List<Node>();
            if (instance.childCount != 1 || instance[0].GetType() != typeof(VisualElement) || instance[0].name != "theme-decoration-root" || !instance[0].ClassListContains("theme-decoration"))
            { return Error("MissingThemeDecorationRoot"); }
            var pending = new Stack<KeyValuePair<VisualElement, int>>(); pending.Push(new KeyValuePair<VisualElement, int>(instance[0], 1));
            var names = new HashSet<string>(StringComparer.Ordinal);
            while (pending.Count > 0)
            {
                var item = pending.Pop(); var element = item.Key; var type = element.GetType();
                if (nodes.Count >= ThemeV2Limits.UiNodes || item.Value > ThemeV2Limits.UiDepth || pending.Count + element.childCount > ThemeV2Limits.UiNodes) { return Error("ThemeUiBudgetExceeded"); }
                if (type != typeof(VisualElement) && type != typeof(Label) && type != typeof(Image)) { return Error("UnsupportedThemeUiElement"); }
                if (element.name.StartsWith("player-", StringComparison.Ordinal) || element.name.Length > 0 && !names.Add(element.name)) { return Error("ThemeBindingTypeMismatch"); }
                if (element.name == "theme-action-icon" && type != typeof(Image)
                    || (element.name == "theme-action-label" || element.name == "theme-content-name" || element.name == "theme-owned-text"
                        || element.name == "theme-price-text" || element.name == "theme-production-text" || element.name == "theme-reason-text") && type != typeof(Label)) { return Error("ThemeBindingTypeMismatch"); }
                nodes.Add(new Node { Element = element, Parent = element.parent, Children = element.childCount, Name = element.name });
                foreach (var child in element.Children()) { pending.Push(new KeyValuePair<VisualElement, int>(child, item.Value + 1)); }
            }
            return null;
        }
        internal static FeatureDiagnostic CheckAuthoredInstance(TemplateContainer instance)
        { List<Node> ignored; return Inspect(instance, out ignored); }
        internal static bool IsAuthoredInstanceHidden(TemplateContainer instance) { return Hidden(instance); }
        private bool CanTouch(Variant variant)
        { return variant.Target != null && variant.Instance != null && variant.Target.Container != null && _root.Contains(variant.Target.Container)
            && variant.Target.Container.ClassListContains("theme-decoration-slot") && ReferenceEquals(variant.Instance.parent, variant.Target.Container); }
        private bool InUse(TemplateContainer instance)
        { if (_current != null) { foreach (var selection in _current.Selected) { if (ReferenceEquals(selection.Variant.Instance, instance)) { return true; } } } return false; }
        private static bool Hidden(VisualElement element)
        { return element.style.display.keyword == StyleKeyword.Undefined ? element.style.display.value == DisplayStyle.None : element.resolvedStyle.display == DisplayStyle.None; }
        private void Release(Lease lease)
        {
            if (lease.Released) { return; }
            lease.Released = true;
            // Retired cleanup never changes roots currently used by a replacement.
            foreach (var selection in lease.Selected)
            {
                if (CanTouch(selection.Variant) && (!InUse(selection.Variant.Instance) || ReferenceEquals(_current, lease))) { selection.Variant.Instance.style.display = DisplayStyle.None; }
            }
            lease.Published = false;
            if (ReferenceEquals(_pending, lease)) { _pending = null; }
            if (ReferenceEquals(_current, lease)) { _current = null; }
        }
        public void Dispose()
        {
            if (_closed) { return; }
            if (_pending != null) { Release(_pending); }
            if (_current != null) { Release(_current); }
            _closed = true;
        }
        private static FeatureDiagnostic Error(string code) { return new FeatureDiagnostic(code, "theme.ui.slots"); }
        private static FeatureValidationResult<IPreparedThemeDecoration> Fail(string code) { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(Error(code)); }
    }
}
