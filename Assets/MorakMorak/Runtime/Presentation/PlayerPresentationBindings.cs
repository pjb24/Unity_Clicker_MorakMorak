using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Presentation
{
    // Serialized host wiring only. Resolve borrows references and never activates, reparents or creates visuals.
    [Serializable]
    public sealed class PlayerPresentationBindings
    {
        [Serializable]
        public struct Ui
        {
            [SerializeField] private string _themeId, _role, _contentId, _containerName, _instanceName;
            public string ThemeId { get { return _themeId; } }
            public string Role { get { return _role; } }
            public string ContentId { get { return _contentId ?? ""; } }
            public string ContainerName { get { return _containerName; } }
            public string InstanceName { get { return _instanceName; } }
            public Ui(string themeId, string role, string contentId, string containerName, string instanceName)
            { _themeId = themeId; _role = role; _contentId = contentId; _containerName = containerName; _instanceName = instanceName; }
        }
        [Serializable]
        public struct ObjectSlot
        {
            [SerializeField] private string _themeId;
            [SerializeField] private GameObject _sourcePrefab, _instance;
            public string ThemeId { get { return _themeId; } }
            public GameObject Source { get { return _sourcePrefab; } }
            public GameObject Instance { get { return _instance; } }
            public ObjectSlot(string themeId, GameObject source, GameObject instance) { _themeId = themeId; _sourcePrefab = source; _instance = instance; }
        }
        [Serializable]
        public struct EffectSlot
        {
            [SerializeField] private string _themeId, _key, _contentId, _space;
            [SerializeField] private GameObject _sourcePrefab, _instance;
            [SerializeField] private Transform _anchor;
            [SerializeField] private Rect _area;
            public string ThemeId { get { return _themeId; } }
            public string Key { get { return _key; } }
            // Inspector string fields represent an unassigned tap content as empty as well as null.
            public string ContentId { get { return string.IsNullOrEmpty(_contentId) ? null : _contentId; } }
            public string Space { get { return _space; } }
            public UnityAnchorThemeEffectOutput.Slot ToSlot()
            { return new UnityAnchorThemeEffectOutput.Slot(_key, ContentId, _sourcePrefab, _anchor, _instance, _area); }
            public EffectSlot(string themeId, string key, string contentId, string space, GameObject source, Transform anchor, GameObject instance, Rect area)
            { _themeId = themeId; _key = key; _contentId = contentId; _space = space; _sourcePrefab = source; _anchor = anchor; _instance = instance; _area = area; }
        }
        [Serializable]
        public struct Panel
        {
            [SerializeField] private string _themeId, _key;
            [SerializeField] private Camera _camera;
            [SerializeField] private Rect _viewport;
            public string ThemeId { get { return _themeId; } }
            public string Key { get { return _key; } }
            public UnityThemeEffectOutput.PanelFrame ToFrame() { return new UnityThemeEffectOutput.PanelFrame(_camera, _viewport); }
            public Panel(string themeId, string key, Camera camera, Rect viewport) { _themeId = themeId; _key = key; _camera = camera; _viewport = viewport; }
        }
        public sealed class Resolved
        {
            public Transform DecorationAnchor { get; }
            private readonly UnityThemeUiDecorationHost.Target[] _targets;
            private readonly UnityThemeUiDecorationHost.Variant[] _ui;
            private readonly UnityThemeObjectDecorationHost.Variant[] _objects;
            private readonly UnityAnchorThemeEffectOutput.Slot[] _effects;
            private readonly Dictionary<string, UnityThemeEffectOutput.PanelFrame> _panels;
            internal Resolved(Transform anchor, List<UnityThemeUiDecorationHost.Target> targets, List<UnityThemeUiDecorationHost.Variant> ui,
                List<UnityThemeObjectDecorationHost.Variant> objects, List<UnityAnchorThemeEffectOutput.Slot> effects, Dictionary<string, UnityThemeEffectOutput.PanelFrame> panels)
            { DecorationAnchor = anchor; _targets = targets.ToArray(); _ui = ui.ToArray(); _objects = objects.ToArray(); _effects = effects.ToArray(); _panels = panels; }
            public UnityThemeUiDecorationHost.Target[] CopyTargets() { return (UnityThemeUiDecorationHost.Target[])_targets.Clone(); }
            public UnityThemeUiDecorationHost.Variant[] CopyUi() { return (UnityThemeUiDecorationHost.Variant[])_ui.Clone(); }
            public UnityThemeObjectDecorationHost.Variant[] CopyObjects() { return (UnityThemeObjectDecorationHost.Variant[])_objects.Clone(); }
            public UnityAnchorThemeEffectOutput.Slot[] CopyEffects() { return (UnityAnchorThemeEffectOutput.Slot[])_effects.Clone(); }
            public Dictionary<string, UnityThemeEffectOutput.PanelFrame> CopyPanels() { return new Dictionary<string, UnityThemeEffectOutput.PanelFrame>(_panels, StringComparer.Ordinal); }
        }
        [SerializeField] private Transform _decorationAnchor;
        [SerializeField] private Ui[] _ui = new Ui[0];
        [SerializeField] private ObjectSlot[] _objects = new ObjectSlot[0];
        [SerializeField] private EffectSlot[] _effects = new EffectSlot[0];
        [SerializeField] private Panel[] _panels = new Panel[0];
        public PlayerPresentationBindings() { }
        public PlayerPresentationBindings(Transform anchor, Ui[] ui, ObjectSlot[] objects, EffectSlot[] effects, Panel[] panels)
        {
            _decorationAnchor = anchor; _ui = ui == null ? null : (Ui[])ui.Clone(); _objects = objects == null ? null : (ObjectSlot[])objects.Clone();
            _effects = effects == null ? null : (EffectSlot[])effects.Clone(); _panels = panels == null ? null : (Panel[])panels.Clone();
        }

        // Caller supplies already validated definitions/content IDs and a borrowed live asset lease.
        public FeatureValidationResult<Resolved> Resolve(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets, VisualElement root,
            GameplayStamp execution, string[] automationIds, Shader[] shaders)
        {
            if (execution == null || automationIds == null || shaders == null || _ui == null || _objects == null || _effects == null || _panels == null) { return Fail("MissingPlayerPresentationBindings"); }
            if (_ui.Length > PresentationDataLimits.MaximumEntries || _objects.Length > PresentationDataLimits.MaximumEntries
                || _effects.Length > PresentationDataLimits.MaximumEntries || _panels.Length > PresentationDataLimits.MaximumEntries) { return Fail("PlayerPresentationBindingBudgetExceeded"); }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in automationIds) { if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) { return Fail("InvalidPlayerPresentationContent"); } }
            var targets = new List<UnityThemeUiDecorationHost.Target>(); var ui = new List<UnityThemeUiDecorationHost.Variant>();
            var objects = new List<UnityThemeObjectDecorationHost.Variant>(); var effects = new List<UnityAnchorThemeEffectOutput.Slot>();
            var panels = new Dictionary<string, UnityThemeEffectOutput.PanelFrame>(StringComparer.Ordinal);
            if (theme == null)
            {
                if (assets != null) { return Fail("ThemeAssetIdentityMismatch"); }
                return FeatureValidationResult<Resolved>.Success(new Resolved(_decorationAnchor, targets, ui, objects, effects, panels));
            }
            if (assets == null || !assets.IsValid || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision) { return Fail("ThemeAssetIdentityMismatch"); }
            var targetKeys = new HashSet<string>(StringComparer.Ordinal); var containers = new HashSet<VisualElement>(); var instances = new HashSet<VisualElement>();
            foreach (var row in _ui)
            {
                if (row.ThemeId != theme.ThemeId) { continue; }
                ThemeRoleValue role;
                if (!theme.Roles.TryGetValue(row.Role ?? "", out role) || role.Kind != ThemeRoleKind.UiTemplate
                    || row.Role != "tap-surface" && row.Role != "automation-row") { return Fail("UnexpectedPlayerPresentationBinding"); }
                if (row.Role == "tap-surface" ? row.ContentId.Length != 0 : !ids.Contains(row.ContentId)) { return Fail("InvalidPlayerPresentationContent"); }
                var container = Unique(root, row.ContainerName); var instance = Unique(root, row.InstanceName) as TemplateContainer;
                if (container == null || container.GetType() != typeof(VisualElement) || ReferenceEquals(container, root)
                    || !container.ClassListContains("theme-decoration-slot") || instance == null || instance.GetType() != typeof(TemplateContainer)
                    || !ReferenceEquals(instance.parent, container) || instance.templateSource != assets.GetAsset(row.Role)
                    || !UnityThemeUiDecorationHost.IsAuthoredInstanceHidden(instance)) { return Fail("InvalidPlayerPresentationUiSlot"); }
                if (!targetKeys.Add(row.Role + ":" + row.ContentId) || !containers.Add(container) || !instances.Add(instance)) { return Fail("DuplicatePlayerPresentationBinding"); }
                var error = UnityThemeUiDecorationHost.CheckAuthoredInstance(instance); if (error != null) { return FeatureValidationResult<Resolved>.Failure(error); }
                var target = new UnityThemeUiDecorationHost.Target(row.Role, row.ContentId, container); targets.Add(target); ui.Add(new UnityThemeUiDecorationHost.Variant(theme.ThemeId, target, instance));
            }
            foreach (string role in new[] { "tap-surface", "automation-row" })
            {
                if (!theme.Roles.ContainsKey(role)) { continue; }
                if (role == "tap-surface" && !targetKeys.Contains(role + ":")) { return Fail("MissingPreparedDecorationSlot"); }
                if (role == "automation-row") { foreach (string id in ids) { if (!targetKeys.Contains(role + ":" + id)) { return Fail("MissingPreparedDecorationSlot"); } } }
            }
            var native = new HashSet<GameObject>();
            foreach (var row in _objects)
            {
                if (row.ThemeId != theme.ThemeId) { continue; }
                ThemeRoleValue role;
                if (!theme.Roles.TryGetValue("scene-decoration", out role) || role.Kind != ThemeRoleKind.ObjectPrefab) { return Fail("UnexpectedPlayerPresentationBinding"); }
                if (row.Instance == null) { return Fail("InvalidPlayerPresentationObjectSlot"); }
                if (objects.Count != 0 || !native.Add(row.Instance)) { return Fail("DuplicatePlayerPresentationBinding"); }
                if (_decorationAnchor == null || row.Source == null || row.Source != assets.GetAsset("scene-decoration")
                    || row.Instance.transform.parent != _decorationAnchor || row.Instance.activeSelf) { return Fail("InvalidPlayerPresentationObjectSlot"); }
                var error = ThemePrefabRules.Check(row.Source, shaders) ?? ThemePrefabRules.Check(row.Instance, shaders);
                if (error != null) { return FeatureValidationResult<Resolved>.Failure(error); }
                foreach (var particles in row.Instance.GetComponentsInChildren<ParticleSystem>(true))
                { if (particles.isPlaying || particles.particleCount != 0) { return Fail("PreparedDecorationMustBeInactive"); } }
                objects.Add(new UnityThemeObjectDecorationHost.Variant(theme.ThemeId, row.Source, row.Instance));
            }
            if (theme.Roles.ContainsKey("scene-decoration") && objects.Count == 0) { return Fail("MissingPreparedDecorationSlot"); }
            var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>(StringComparer.Ordinal);
            foreach (string role in new[] { "tap-success-effect", "purchase-success-effect" })
            {
                ThemeRoleValue declared; if (!theme.Roles.TryGetValue(role, out declared)) { continue; }
                if (declared.Kind != ThemeRoleKind.EffectPrefab || assets.Catalog == null) { return Fail("InvalidThemeEffectSettings"); }
                foreach (var item in assets.Catalog.Effects) { if (item.Key == declared.Value) { settings[item.Key] = item; } }
                if (!settings.ContainsKey(declared.Value)) { return Fail("InvalidThemeEffectSettings"); }
            }
            foreach (var row in _effects)
            {
                if (row.ThemeId != theme.ThemeId) { continue; }
                ThemeAssetCatalogSnapshot.Effect setting;
                if (row.Key == null || !settings.TryGetValue(row.Key, out setting)) { return Fail("UnexpectedPlayerPresentationBinding"); }
                if (row.Space != setting.Space) { return Fail("ThemeEffectSpaceMismatch"); }
                if (row.ContentId != null && !ids.Contains(row.ContentId)) { return Fail("InvalidPlayerPresentationContent"); }
                var slot = row.ToSlot(); if (slot.Instance == null) { return Fail("InvalidPreparedEffectSlot"); }
                if (!native.Add(slot.Instance)) { return Fail("DuplicatePlayerPresentationBinding"); }
                effects.Add(slot);
            }
            ThemeRoleValue purchase;
            if (theme.Roles.TryGetValue("purchase-success-effect", out purchase))
            { foreach (string id in ids) { if (!effects.Exists(item => item.EffectKey == purchase.Value && item.ContentId == id)) { return Fail("MissingPreparedEffectSlot"); } } }
            foreach (var row in _panels)
            {
                if (row.ThemeId != theme.ThemeId) { continue; }
                ThemeAssetCatalogSnapshot.Effect setting;
                if (row.Key == null || !settings.TryGetValue(row.Key, out setting) || setting.Space != "panel-local") { return Fail("UnexpectedPlayerPresentationBinding"); }
                if (panels.ContainsKey(row.Key)) { return Fail("DuplicatePlayerPresentationBinding"); } panels.Add(row.Key, row.ToFrame());
            }
            // These constructors are read-only. No Prepare/Play is called; disposal has no active leases.
            try
            {
                if (objects.Count > 0) { using (var check = new UnityThemeObjectDecorationHost(_decorationAnchor, objects.ToArray(), shaders)) { } }
                using (var check = new UnityThemeEffectOutput(theme, assets, execution, 0, effects.ToArray(), shaders, panels)) { }
            }
            catch (ArgumentException error) { return FeatureValidationResult<Resolved>.Failure(new FeatureDiagnostic("InvalidPlayerPresentationBinding", "player.presentation.bindings", details: error.Message)); }
            // Reject nested native ownership between Object roots and effect anchors, in either direction.
            foreach (var instance in native)
            { foreach (var other in native) { if (instance != other && instance.transform.IsChildOf(other.transform)) { return Fail("OverlappingPreparedEffectSlots"); } } }
            foreach (var obj in objects) { if (native.Contains(obj.SourcePrefab)) { return Fail("OverlappingPreparedEffectSlots"); } }
            foreach (var slot in effects)
            {
                if (native.Contains(slot.SourcePrefab)) { return Fail("OverlappingPreparedEffectSlots"); }
                foreach (var obj in objects) { if (slot.Anchor == obj.Instance.transform || slot.Anchor.IsChildOf(obj.Instance.transform)) { return Fail("OverlappingPreparedEffectSlots"); } }
            }
            return FeatureValidationResult<Resolved>.Success(new Resolved(_decorationAnchor, targets, ui, objects, effects, panels));
        }
        private static VisualElement Unique(VisualElement root, string name)
        { if (root == null || string.IsNullOrWhiteSpace(name)) { return null; } var found = root.Query<VisualElement>(name).ToList(); return found.Count == 1 ? found[0] : null; }
        private static FeatureValidationResult<Resolved> Fail(string code)
        { return FeatureValidationResult<Resolved>.Failure(new FeatureDiagnostic(code, "player.presentation.bindings")); }
    }
}
