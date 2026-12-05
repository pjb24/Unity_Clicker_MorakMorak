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
    public sealed class UnityThemeUiDecorationHostTests
    {
        private const string Fixtures = "Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/";
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<IDisposable> _leases = new List<IDisposable>();
        private VisualElement _root;
        private UnityThemeUiDecorationHost.Target[] _targets;
        private UnityThemeUiDecorationHost.Variant[] _variants;
        private UnityThemeUiDecorationHost _host;
        private ThemeDefinitionSnapshot _warm, _cool;
        private ThemeAssetCatalogV2 _warmCatalog;
        private VersionedUnityThemeAssetResolver _resolver;
        private Dictionary<string, ThemeAssetCatalogSnapshot> _descriptors;

        [SetUp]
        public void SetUp()
        {
            // Test-only cloning of an authored fixture. Production code never creates UI nodes.
            var source = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Fixtures + "Host.uxml");
            Assert.That(source != null, Is.True, "Import authored fixture UXML first.");
            _root = source.CloneTree();
            _targets = new[] { Target("tap", "tap-surface", ""), Target("row1", "automation-row", "automation-0001"), Target("row2", "automation-row", "automation-0002") };
            var variants = new List<UnityThemeUiDecorationHost.Variant>();
            for (int index = 0; index < _targets.Length; index++)
            {
                string slot = index == 0 ? "tap" : "row" + index;
                variants.Add(new UnityThemeUiDecorationHost.Variant("theme-0001", _targets[index], Instance(slot + "-Warm")));
                variants.Add(new UnityThemeUiDecorationHost.Variant("theme-0002", _targets[index], Instance(slot + "-Cool")));
            }
            _variants = variants.ToArray();
            _host = new UnityThemeUiDecorationHost(_root, _targets, _variants);
            _warm = Theme("theme-0001"); _cool = Theme("theme-0002");
            _descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot>();
            _warmCatalog = Catalog(_warm, "Warm"); var coolCatalog = Catalog(_cool, "Cool");
            _resolver = new VersionedUnityThemeAssetResolver(null, new[] { _warmCatalog, coolCatalog }, _descriptors);
        }
        [TearDown]
        public void TearDown()
        {
            if (_host != null) { _host.Dispose(); }
            foreach (var lease in _leases) { lease.Dispose(); } _leases.Clear();
            foreach (var asset in _owned) { Object.DestroyImmediate(asset); } _owned.Clear();
        }
        private UnityThemeUiDecorationHost.Target Target(string slot, string role, string content)
        { return new UnityThemeUiDecorationHost.Target(role, content, _root.Q<VisualElement>(slot + "-slot")); }
        private TemplateContainer Instance(string name) { return _root.Q<TemplateContainer>(name); }
        private static ThemeDefinitionSnapshot Theme(string id)
        {
            var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "ui-root"), ThemeTestData.Role("automation-row", "ui-template", "ui-root"));
            return Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
        }
        private ThemeAssetCatalogV2 Catalog(ThemeDefinitionSnapshot theme, string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Fixtures + name + ".uxml"); Assert.That(source != null, Is.True);
            // Synthetic sealed descriptor isolates runtime binding from Editor hash/import validation (Step13).
            string guid = theme.ThemeId == "theme-0001" ? new string('1', 32) : new string('2', 32);
            var reference = new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(VisualTreeAsset).FullName, new string('A', 64));
            var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision,
                new[] { new ThemeAssetCatalogSnapshot.Entry("ui-root", ThemeRoleKind.UiTemplate, reference, new ThemeAssetCatalogSnapshot.Reference[0]) },
                new ThemeAssetCatalogSnapshot.Effect[0], "test-ui-" + name);
            _descriptors.Add(theme.ThemeId, descriptor);
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(catalog);
            catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", source) }); catalog.RecordEditorValidation(descriptor.Fingerprint);
            return catalog;
        }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + " " + result.Error.Field); return result.Value; }
        private IPreparedThemeAssets Assets(ThemeDefinitionSnapshot theme)
        { var assets = Valid(_resolver.Prepare(theme)); _leases.Add(assets); return assets; }
        private IPreparedThemeDecoration Prepare(ThemeDefinitionSnapshot theme, long generation)
        { var lease = Valid(_host.Prepare(theme, theme == null ? null : Assets(theme), generation)); _leases.Add(lease); return lease; }
        private void Visible(string theme)
        {
            foreach (var variant in _variants)
            {
                var inline = variant.Instance.style.display;
                // UXML-authored styles need not have a C# inline value. Its unset value is Flex.
                // Prefer a concrete override after publication; detached fixtures may not resolve it yet.
                var display = inline.keyword == StyleKeyword.Undefined ? inline.value : variant.Instance.resolvedStyle.display;
                Assert.That(display, Is.EqualTo(variant.ThemeId == theme ? DisplayStyle.Flex : DisplayStyle.None), variant.Instance.name);
            }
        }

        [Test]
        public void Preparation_BindsEveryAuthoredRowWithoutPublishingOrChangingCommands()
        {
            var command = _root.Q<Button>("player-command"); var parent = command.parent; int count = _root.childCount;
            var authored = Instance("tap-Warm");
            Assert.That(authored.style.display.keyword, Is.Not.EqualTo(StyleKeyword.Undefined));
            Assert.That(authored.style.display.value, Is.EqualTo(DisplayStyle.Flex), "An unset inline getter is not the authored display.");
            Assert.That(authored.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Visible(null);
            var lease = Prepare(_warm, 1); Assert.That(lease.IsValid, Is.True); Assert.That(lease.IsPublished, Is.False); Visible(null);
            Assert.That(command.parent, Is.SameAs(parent)); Assert.That(command.enabledSelf, Is.True); Assert.That(command.pickingMode, Is.EqualTo(PickingMode.Position)); Assert.That(_root.childCount, Is.EqualTo(count));
            foreach (var variant in _variants)
            {
                Assert.That(variant.Instance.parent, Is.SameAs(variant.Target.Container));
                if (variant.ThemeId != _warm.ThemeId) { continue; }
                Assert.That(variant.Instance[0].pickingMode, Is.EqualTo(PickingMode.Ignore));
                Assert.That(variant.Instance.Q<Label>("theme-action-label").enableRichText, Is.False);
            }
            Assert.That(_host.TryPublish(lease, 0), Is.True);
            Assert.That(authored.style.display.keyword, Is.EqualTo(StyleKeyword.Undefined));
            Assert.That(authored.style.display.value, Is.EqualTo(DisplayStyle.Flex)); Visible(_warm.ThemeId);
            lease.Dispose();
            Assert.That(authored.style.display.value, Is.EqualTo(DisplayStyle.None)); Visible(null);
        }
        [Test]
        public void Coordinator_WarmCoolWarmOffKeepsNodeIdentityAndBorrowedSources()
        {
            var instance = Instance("tap-Warm"); var root = instance[0]; var parent = instance.parent;
            using (var coordinator = new ThemeDecorationCoordinator(new GameplayModelTestData().Stamp, _resolver, _host))
            {
                foreach (var theme in new[] { _warm, _cool, _warm, null })
                {
                    var candidate = Valid(coordinator.Prepare(theme, new[] { "tap-surface", "automation-row" }, theme == null ? null : _descriptors[theme.ThemeId]));
                    Valid(coordinator.Publish(candidate)); Visible(theme == null ? null : theme.ThemeId);
                    Assert.That(instance[0], Is.SameAs(root)); Assert.That(instance.parent, Is.SameAs(parent));
                }
            }
            Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Fixtures + "Warm.uxml") != null, Is.True);
        }
        [Test]
        public void CancelAndClose_AreIdempotentAndNeverOwnBorrowedAssets()
        {
            var assets = Assets(_warm); var pending = Valid(_host.Prepare(_warm, assets, 1)); pending.Dispose(); pending.Dispose(); Visible(null);
            var current = Prepare(_cool, 2); Assert.That(_host.TryPublish(current, 0), Is.True);
            _host.Dispose(); _host.Dispose(); Visible(null); Assert.That(current.IsValid, Is.False); Assert.That(assets.IsValid, Is.True);
            ThemeTestData.Error(_host.Prepare(null, null, 3), "ThemeDecorationHostClosed");
        }
        [Test]
        public void MissingRowVariant_FailsBeforeNormalizingAnyCandidateAndPreservesCurrent()
        {
            _host.Dispose(); var variants = new List<UnityThemeUiDecorationHost.Variant>(_variants); variants.RemoveAt(5);
            _host = new UnityThemeUiDecorationHost(_root, _targets, variants.ToArray());
            var current = Prepare(_warm, 1); Assert.That(_host.TryPublish(current, 0), Is.True);
            var coolLabel = Instance("tap-Cool").Q<Label>(); coolLabel.enableRichText = true;
            ThemeTestData.Error(_host.Prepare(_cool, Assets(_cool), 2), "MissingPreparedDecorationSlot");
            Assert.That(coolLabel.enableRichText, Is.True); Visible(_warm.ThemeId); Assert.That(current.IsPublished, Is.True);
        }
        [Test]
        public void WrongTemplateSource_RejectsMatchingNameWithoutMatchingSource()
        {
            _host.Dispose(); var variants = (UnityThemeUiDecorationHost.Variant[])_variants.Clone();
            variants[0] = new UnityThemeUiDecorationHost.Variant(_warm.ThemeId, _targets[0], Instance("tap-Cool"));
            variants[1] = new UnityThemeUiDecorationHost.Variant(_cool.ThemeId, _targets[0], Instance("tap-Warm"));
            _host = new UnityThemeUiDecorationHost(_root, _targets, variants);
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 1), "MissingPreparedDecorationSlot"); Visible(null);
        }
        [TestCase("interactive", "UnsupportedThemeUiElement")]
        [TestCase("reserved", "ThemeBindingTypeMismatch")]
        [TestCase("duplicate", "ThemeBindingTypeMismatch")]
        [TestCase("binding", "ThemeBindingTypeMismatch")]
        [TestCase("root", "MissingThemeDecorationRoot")]
        [TestCase("nodes", "ThemeUiBudgetExceeded")]
        [TestCase("depth", "ThemeUiBudgetExceeded")]
        public void InvalidAuthoredSubtree_RejectsWithoutPublication(string change, string diagnostic)
        {
            var root = Instance("tap-Warm")[0];
            if (change == "interactive") { root.Add(new Button()); }
            if (change == "reserved") { root[0].name = "player-action"; }
            if (change == "duplicate") { root[0].name = root[1].name; }
            if (change == "binding") { root[1].name = "theme-action-icon"; }
            if (change == "root") { root.RemoveFromClassList("theme-decoration"); }
            if (change == "nodes") { for (int i = 0; i < ThemeV2Limits.UiNodes; i++) { root.Add(new Label()); } }
            if (change == "depth") { for (int i = 0; i < ThemeV2Limits.UiDepth; i++) { var child = new VisualElement(); root.Add(child); root = child; } }
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 1), diagnostic); Visible(null);
        }
        [TestCase("add")]
        [TestCase("remove")]
        [TestCase("rename")]
        [TestCase("rich")]
        [TestCase("focus")]
        [TestCase("picking")]
        [TestCase("visible")]
        [TestCase("catalog")]
        public void CandidateChangedAfterPreparation_RejectsSwapAndKeepsCurrent(string change)
        {
            var current = Prepare(_cool, 1); Assert.That(_host.TryPublish(current, 0), Is.True);
            var candidate = Prepare(_warm, 2); var instance = Instance("tap-Warm"); var label = instance.Q<Label>();
            if (change == "add") { instance[0].Add(new Label()); }
            if (change == "remove") { instance[0].RemoveFromHierarchy(); }
            if (change == "rename") { label.name = "changed"; }
            if (change == "rich") { label.enableRichText = true; }
            if (change == "focus") { label.focusable = true; }
            if (change == "picking") { instance.pickingMode = PickingMode.Position; }
            if (change == "visible") { instance.style.display = DisplayStyle.Flex; }
            if (change == "catalog") { _warmCatalog.ClearValidation(); }
            Assert.That(candidate.IsValid, Is.False); Assert.That(_host.TryPublish(candidate, 1), Is.False);
            Assert.That(current.IsPublished, Is.True); Assert.That(Instance("tap-Cool").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            candidate.Dispose(); Visible(_cool.ThemeId);
        }
        [Test]
        public void GenerationBusyAndForeignCandidateFailures_DoNotChangeVisibility()
        {
            var first = Prepare(_warm, 1);
            ThemeTestData.Error(_host.Prepare(null, null, 2), "ThemeDecorationPreparationBusy");
            Assert.That(_host.TryPublish(first, 1), Is.False); Visible(null);
            Assert.That(_host.TryPublish(first, 0), Is.True);
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 2), "ThemeDecorationSlotInUse");
            ThemeTestData.Error(_host.Prepare(null, null, 1), "StaleThemeDecorationCandidate");
            using (var foreign = new UnityThemeUiDecorationHost(new VisualElement(), new UnityThemeUiDecorationHost.Target[0], new UnityThemeUiDecorationHost.Variant[0]))
            {
                var neutral = Valid(foreign.Prepare(null, null, 1)); Assert.That(_host.TryPublish(neutral, 1), Is.False); neutral.Dispose();
            }
            Visible(_warm.ThemeId); var next = Prepare(_cool, 5); Assert.That(_host.TryPublish(next, 1), Is.True); Visible(_cool.ThemeId);
        }
        [Test]
        public void RetiredLeaseLateDispose_DoesNotHideReusedWarmInstance()
        {
            var first = Prepare(_warm, 1); Assert.That(_host.TryPublish(first, 0), Is.True);
            var second = Prepare(_cool, 2); Assert.That(_host.TryPublish(second, 1), Is.True);
            var third = Prepare(_warm, 3); Assert.That(_host.TryPublish(third, 2), Is.True);
            first.Dispose(); first.Dispose(); second.Dispose(); Visible(_warm.ThemeId); Assert.That(third.IsValid, Is.True);
        }
        [TestCase("marker")]
        [TestCase("duplicate")]
        [TestCase("active")]
        public void InvalidSlotConfiguration_RejectsBeforeContainerNormalization(string change)
        {
            _host.Dispose(); _targets[0].Container.pickingMode = PickingMode.Position;
            var targets = _targets;
            if (change == "marker") { _targets[1].Container.RemoveFromClassList("theme-decoration-slot"); }
            if (change == "duplicate") { targets = new[] { _targets[0], _targets[0] }; }
            if (change == "active") { Instance("tap-Warm").style.display = DisplayStyle.Flex; }
            Assert.Throws<ArgumentException>(() => new UnityThemeUiDecorationHost(_root, targets, _variants));
            Assert.That(_targets[0].Container.pickingMode, Is.EqualTo(PickingMode.Position));
        }
        [Test]
        public void InitialGenerationAndOff_AcceptOnlyNewGenerations()
        {
            _host.Dispose(); _host = new UnityThemeUiDecorationHost(_root, _targets, _variants, 7);
            ThemeTestData.Error(_host.Prepare(null, null, 7), "StaleThemeDecorationCandidate");
            var candidate = Prepare(null, 8); Assert.That(_host.TryPublish(candidate, 0), Is.False); Assert.That(_host.TryPublish(candidate, 7), Is.True);
            Assert.That(_host.CurrentGeneration, Is.EqualTo(8)); Visible(null);
        }
        [Test]
        public void ObjectDeclaration_IsExplicitlyDeferredRatherThanSilentlyIgnored()
        {
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("scene-decoration", "object-prefab", "scene-root"));
            var theme = Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            ThemeTestData.Error(_host.Prepare(theme, Assets(_warm), 1), "UnsupportedThemeDecorationRole"); Visible(null);
        }
    }
}
