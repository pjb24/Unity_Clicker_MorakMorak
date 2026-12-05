using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class UnityThemeDecorationHostTests
    {
        private const string Fixtures = "Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/";
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<IDisposable> _leases = new List<IDisposable>();
        private VisualElement _root;
        private UnityThemeUiDecorationHost.Target[] _targets;
        private UnityThemeUiDecorationHost.Variant[] _uiVariants;
        private UnityThemeObjectDecorationHost.Variant[] _objectVariants;
        private GameObject _anchor, _warmObject, _coolObject, _warmSource, _coolSource;
        private UnityThemeDecorationHost _host;
        private ThemeDefinitionSnapshot _warm, _cool;
        private ThemeAssetCatalogV2 _warmCatalog;
        private Dictionary<string, ThemeAssetCatalogSnapshot> _descriptors;
        private VersionedUnityThemeAssetResolver _resolver;

        [SetUp]
        public void SetUp()
        {
            // Only tests clone authored UXML or create isolated synthetic Objects.
            var source = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Fixtures + "Host.uxml"); Assert.That(source != null, Is.True);
            _root = source.CloneTree();
            _targets = new[] { Target("tap", "tap-surface", ""), Target("row1", "automation-row", "automation-0001"), Target("row2", "automation-row", "automation-0002") };
            var variants = new List<UnityThemeUiDecorationHost.Variant>();
            for (int i = 0; i < _targets.Length; i++)
            {
                string slot = i == 0 ? "tap" : "row" + i;
                variants.Add(new UnityThemeUiDecorationHost.Variant("theme-0001", _targets[i], Instance(slot + "-Warm")));
                variants.Add(new UnityThemeUiDecorationHost.Variant("theme-0002", _targets[i], Instance(slot + "-Cool")));
            }
            _uiVariants = variants.ToArray();
            _anchor = Make("test-anchor"); _warmSource = Make("test-warm-source"); _coolSource = Make("test-cool-source");
            _warmObject = Make("test-warm-object", _anchor.transform); _coolObject = Make("test-cool-object", _anchor.transform);
            _objectVariants = new[] { new UnityThemeObjectDecorationHost.Variant("theme-0001", _warmSource, _warmObject),
                new UnityThemeObjectDecorationHost.Variant("theme-0002", _coolSource, _coolObject) };
            _host = Host(); _warm = Theme("theme-0001"); _cool = Theme("theme-0002");
            _descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot>();
            _warmCatalog = Catalog(_warm, "Warm", _warmSource); var coolCatalog = Catalog(_cool, "Cool", _coolSource);
            _resolver = new VersionedUnityThemeAssetResolver(null, new[] { _warmCatalog, coolCatalog }, _descriptors);
        }
        [TearDown]
        public void TearDown()
        {
            if (_host != null) { _host.Dispose(); }
            foreach (var lease in _leases) { lease.Dispose(); } _leases.Clear();
            for (int i = _owned.Count - 1; i >= 0; i--) { if (_owned[i] != null) { Object.DestroyImmediate(_owned[i]); } } _owned.Clear();
        }
        private UnityThemeDecorationHost Host(long generation = 0)
        { return new UnityThemeDecorationHost(_root, _targets, _uiVariants, _anchor.transform, _objectVariants, new Shader[0], generation); }
        private GameObject Make(string name, Transform parent = null)
        { var result = new GameObject(name); result.SetActive(false); if (parent != null) { result.transform.SetParent(parent, false); } _owned.Add(result); return result; }
        private UnityThemeUiDecorationHost.Target Target(string slot, string role, string content)
        { return new UnityThemeUiDecorationHost.Target(role, content, _root.Q<VisualElement>(slot + "-slot")); }
        private TemplateContainer Instance(string name) { return _root.Q<TemplateContainer>(name); }
        private static ThemeDefinitionSnapshot Theme(string id, string subset = "both")
        {
            var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
            if (subset == "both" || subset == "ui") { ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "ui-root"), ThemeTestData.Role("automation-row", "ui-template", "ui-root")); }
            if (subset == "both" || subset == "object") { ThemeTestData.AddRoles(raw, ThemeTestData.Role("scene-decoration", "object-prefab", "object-root")); }
            return Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
        }
        private ThemeAssetCatalogV2 Catalog(ThemeDefinitionSnapshot theme, string name, GameObject prefab)
        {
            // Synthetic runtime supply proof; this does not replace Editor export/import provenance checks.
            string guid = theme.ThemeId == "theme-0001" ? new string('1', 32) : new string('2', 32);
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Fixtures + name + ".uxml"); Assert.That(tree != null, Is.True);
            var ui = new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(VisualTreeAsset).FullName, new string('A', 64));
            var obj = new ThemeAssetCatalogSnapshot.Reference(guid, "2", typeof(GameObject).FullName, new string('B', 64));
            var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, 1, new[] {
                new ThemeAssetCatalogSnapshot.Entry("ui-root", ThemeRoleKind.UiTemplate, ui, new ThemeAssetCatalogSnapshot.Reference[0]),
                new ThemeAssetCatalogSnapshot.Entry("object-root", ThemeRoleKind.ObjectPrefab, obj, new ThemeAssetCatalogSnapshot.Reference[0]) },
                new ThemeAssetCatalogSnapshot.Effect[0], "test-combined-" + guid);
            _descriptors.Add(theme.ThemeId, descriptor);
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(catalog);
            catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", tree), new ThemeAssetCatalogV2.Binding(guid, "2", prefab) });
            catalog.RecordEditorValidation(descriptor.Fingerprint); return catalog;
        }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value; }
        private IPreparedThemeAssets Assets(ThemeDefinitionSnapshot theme)
        { var result = Valid(_resolver.Prepare(theme)); _leases.Add(result); return result; }
        private IPreparedThemeDecoration Prepare(ThemeDefinitionSnapshot theme, long generation)
        { var result = Valid(_host.Prepare(theme, theme == null ? null : Assets(theme), generation)); _leases.Add(result); return result; }
        private void Visible(string uiTheme, string objectTheme)
        {
            foreach (var variant in _uiVariants)
            {
                var inline = variant.Instance.style.display;
                var display = inline.keyword == StyleKeyword.Undefined ? inline.value : variant.Instance.resolvedStyle.display;
                Assert.That(display, Is.EqualTo(variant.ThemeId == uiTheme ? DisplayStyle.Flex : DisplayStyle.None), variant.Instance.name);
            }
            Assert.That(_warmObject.activeSelf, Is.EqualTo(objectTheme == _warm.ThemeId));
            Assert.That(_coolObject.activeSelf, Is.EqualTo(objectTheme == _cool.ThemeId));
        }
        private IPreparedThemeDecoration PublishCool()
        { var lease = Prepare(_cool, 1); Assert.That(_host.TryPublish(lease, 0), Is.True); Visible(_cool.ThemeId, _cool.ThemeId); return lease; }

        [Test]
        public void Coordinator_PublishesWarmCoolWarmOffTogetherWithoutReplacingAuthoredNodes()
        {
            var node = Instance("tap-Warm")[0]; var button = _root.Q<Button>("player-command"); var parent = button.parent;
            using (var coordinator = new ThemeDecorationCoordinator(new GameplayModelTestData().Stamp, _resolver, _host))
            {
                foreach (var theme in new[] { _warm, _cool, _warm, null })
                {
                    var pending = Valid(coordinator.Prepare(theme, new[] { "tap-surface", "automation-row", "scene-decoration" }, theme == null ? null : _descriptors[theme.ThemeId]));
                    Valid(coordinator.Publish(pending)); Visible(theme == null ? null : theme.ThemeId, theme == null ? null : theme.ThemeId);
                    Assert.That(Instance("tap-Warm")[0], Is.SameAs(node)); Assert.That(button.parent, Is.SameAs(parent)); Assert.That(button.enabledSelf, Is.True);
                    Assert.That(_warmObject.transform.parent, Is.EqualTo(_anchor.transform));
                }
            }
            Assert.That(_warmSource != null && _coolSource != null, Is.True);
        }
        [TestCase("ui")]
        [TestCase("object")]
        public void PreparationFailureInEitherPart_PreservesBothCurrentAndReleasesOtherPending(string part)
        {
            var current = PublishCool(); Component added = null; var node = Instance("tap-Warm")[0];
            if (part == "ui") { node.name = "invalid-root"; } else { added = _warmObject.AddComponent<AudioSource>(); }
            var failed = _host.Prepare(_warm, Assets(_warm), 2); Assert.That(failed.IsValid, Is.False);
            Visible(_cool.ThemeId, _cool.ThemeId); Assert.That(current.IsPublished, Is.True);
            if (part == "ui") { node.name = "theme-decoration-root"; } else { Object.DestroyImmediate(added); }
            var next = Prepare(_warm, 3); Assert.That(_host.TryPublish(next, 1), Is.True); Visible(_warm.ThemeId, _warm.ThemeId);
        }
        [TestCase("ui-name")]
        [TestCase("ui-node")]
        [TestCase("ui-picking")]
        [TestCase("object-component")]
        [TestCase("object-child")]
        [TestCase("object-source")]
        [TestCase("catalog")]
        public void CandidateTamperAfterPreparation_NeverPartiallyPublishesTheOtherPart(string change)
        {
            var current = PublishCool(); var candidate = Prepare(_warm, 2);
            if (change == "ui-name") { Instance("tap-Warm")[0].name = "renamed"; }
            if (change == "ui-node") { Instance("tap-Warm")[0].Add(new Label()); }
            if (change == "ui-picking") { Instance("tap-Warm").pickingMode = PickingMode.Position; }
            if (change == "object-component") { _warmObject.AddComponent<AudioSource>(); }
            if (change == "object-child") { Make("injected", _warmObject.transform); }
            if (change == "object-source") { Object.DestroyImmediate(_warmSource); }
            if (change == "catalog") { _warmCatalog.ClearValidation(); }
            Assert.That(candidate.IsValid, Is.False); Assert.That(_host.TryPublish(candidate, 1), Is.False);
            Visible(_cool.ThemeId, _cool.ThemeId); Assert.That(current.IsPublished, Is.True); Assert.That(_host.CurrentGeneration, Is.EqualTo(1));
        }
        [TestCase("ui")]
        [TestCase("object")]
        public void OutgoingTargetBecomesUnsafe_PreventsBothCommits(string part)
        {
            PublishCool(); var candidate = Prepare(_warm, 2);
            if (part == "ui") { _targets[0].Container.RemoveFromClassList("theme-decoration-slot"); }
            else { _coolObject.AddComponent<AudioSource>(); }
            Assert.That(_host.TryPublish(candidate, 1), Is.False); Visible(_cool.ThemeId, _cool.ThemeId);
        }
        [Test]
        public void CancelCloseLateDisposeAndBusy_DoNotReleaseAssetsOrHideNewGeneration()
        {
            var assets = Assets(_warm); var cancelled = Valid(_host.Prepare(_warm, assets, 1));
            ThemeTestData.Error(_host.Prepare(null, null, 2), "ThemeDecorationPreparationBusy"); cancelled.Dispose(); cancelled.Dispose(); Visible(null, null);
            var first = Prepare(_warm, 2); Assert.That(_host.TryPublish(first, 0), Is.True);
            var second = Prepare(_cool, 3); Assert.That(_host.TryPublish(second, 2), Is.True);
            var third = Prepare(_warm, 4); Assert.That(_host.TryPublish(third, 3), Is.True);
            first.Dispose(); second.Dispose(); Visible(_warm.ThemeId, _warm.ThemeId); Assert.That(third.IsValid, Is.True);
            var pending = Prepare(_cool, 5);
            _host.Dispose(); _host.Dispose(); Visible(null, null); Assert.That(assets.IsValid, Is.True); Assert.That(third.IsValid, Is.False); Assert.That(pending.IsValid, Is.False);
            ThemeTestData.Error(_host.Prepare(null, null, 6), "ThemeDecorationHostClosed");
        }
        [Test]
        public void WrongExpectedForeignStaleAndReusedCandidate_PreserveBothParts()
        {
            var first = Prepare(_warm, 1); Assert.That(_host.TryPublish(first, 1), Is.False); Visible(null, null);
            using (var other = new UnityThemeDecorationHost(new VisualElement(), new UnityThemeUiDecorationHost.Target[0],
                new UnityThemeUiDecorationHost.Variant[0], _anchor.transform, new UnityThemeObjectDecorationHost.Variant[0], new Shader[0]))
            {
                var foreign = Valid(other.Prepare(null, null, 1)); Assert.That(_host.TryPublish(foreign, 0), Is.False); foreign.Dispose();
            }
            Assert.That(_host.TryPublish(first, 0), Is.True); Assert.That(_host.TryPublish(first, 1), Is.False);
            ThemeTestData.Error(_host.Prepare(null, null, 1), "StaleThemeDecorationCandidate");
            var next = Prepare(_cool, 5); Assert.That(_host.TryPublish(next, 1), Is.True); Visible(_cool.ThemeId, _cool.ThemeId);
        }
        [TestCase("ui")]
        [TestCase("object")]
        [TestCase("none")]
        public void MissingOptionalPart_PublishesEmptyPartAndRetiresItsOldRepresentation(string subset)
        {
            PublishCool(); var theme = Theme(_warm.ThemeId, subset); var candidate = Prepare(theme, 2);
            Assert.That(_host.TryPublish(candidate, 1), Is.True); Visible(subset == "ui" ? _warm.ThemeId : null, subset == "object" ? _warm.ThemeId : null);
        }
        [Test]
        public void InitialGenerationAndFailureSkip_KeepBothPartsOnSamePublishedGeneration()
        {
            _host.Dispose(); _host = Host(7); var candidate = Prepare(_warm, 8);
            Assert.That(_host.TryPublish(candidate, 0), Is.False); Assert.That(_host.TryPublish(candidate, 7), Is.True);
            var failed = _host.Prepare(_warm, Assets(_warm), 9); Assert.That(failed.IsValid, Is.False);
            var next = Prepare(_cool, 10); Assert.That(_host.TryPublish(next, 8), Is.True); Assert.That(_host.CurrentGeneration, Is.EqualTo(10)); Visible(_cool.ThemeId, _cool.ThemeId);
        }
        [Test]
        public void CoordinatorPublicationFailure_DropsBothPendingPartsAndKeepsCurrentBinding()
        {
            using (var coordinator = new ThemeDecorationCoordinator(new GameplayModelTestData().Stamp, _resolver, _host))
            {
                var first = Valid(coordinator.Prepare(_cool, new[] { "tap-surface", "automation-row", "scene-decoration" }, _descriptors[_cool.ThemeId]));
                Valid(coordinator.Publish(first));
                var next = Valid(coordinator.Prepare(_warm, new[] { "tap-surface", "automation-row", "scene-decoration" }, _descriptors[_warm.ThemeId]));
                var added = _warmObject.AddComponent<AudioSource>(); Assert.That(coordinator.Publish(next).IsValid, Is.False);
                Assert.That(coordinator.Current, Is.SameAs(first)); Assert.That(coordinator.Pending, Is.Null); Visible(_cool.ThemeId, _cool.ThemeId);
                Object.DestroyImmediate(added);
                var retry = Valid(coordinator.Prepare(_warm, new[] { "tap-surface", "automation-row", "scene-decoration" }, _descriptors[_warm.ThemeId]));
                Valid(coordinator.Publish(retry)); Visible(_warm.ThemeId, _warm.ThemeId);
            }
        }
        [Test]
        public void AssetIdentityMismatch_DoesNotConsumeOrPublishEitherPart()
        {
            PublishCool(); ThemeTestData.Error(_host.Prepare(_warm, Assets(_cool), 2), "ThemeAssetIdentityMismatch");
            ThemeTestData.Error(_host.Prepare(null, Assets(_warm), 2), "ThemeAssetIdentityMismatch");
            var next = Prepare(_warm, 2); Assert.That(_host.TryPublish(next, 1), Is.True); Visible(_warm.ThemeId, _warm.ThemeId);
        }
    }
}
