using System;
using System.Collections.Generic;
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
    public sealed class PlayerThemeDecorationAssetsTests
    {
        private const string ThemeRoot = "Assets/MorakMorak/UI/Themes/";
        private static TemplateContainer Instance(VisualElement root, string theme)
        { return root.Q<TemplateContainer>("theme-tap-" + theme.ToLowerInvariant()); }
        private static void Display(TemplateContainer instance, DisplayStyle expected)
        { Assert.That(instance.resolvedStyle.display, Is.EqualTo(expected), instance.name); }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ProductUxml_ContainsHiddenNonInteractiveInstancesOfTheActualThemeSource(string theme)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var slot = f.Root.Q<VisualElement>("theme-tap-slot"); var instance = Instance(f.Root, theme);
                Assert.That(slot.ClassListContains("theme-decoration-slot"), Is.True);
                Assert.That(slot.parent.name, Is.EqualTo("player-decoration"));
                Assert.That(slot.pickingMode, Is.EqualTo(PickingMode.Ignore)); Assert.That(slot.focusable, Is.False);
                Assert.That(instance, Is.Not.Null); Assert.That(instance.parent, Is.SameAs(slot));
                Assert.That(instance.templateSource, Is.SameAs(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ThemeRoot + theme + "TapDecoration.uxml")));
                Display(instance, DisplayStyle.None); Assert.That(instance.childCount, Is.EqualTo(1));
                Assert.That(instance[0].name, Is.EqualTo("theme-decoration-root")); Assert.That(instance[0].ClassListContains("theme-decoration"), Is.True);
                Assert.That(instance[0].ClassListContains("theme-" + theme.ToLowerInvariant()), Is.True);
                var nodes = instance.Query<VisualElement>().ToList(); nodes.Add(instance);
                foreach (var node in nodes)
                {
                    Assert.That(node.pickingMode, Is.EqualTo(PickingMode.Ignore), node.name); Assert.That(node.focusable, Is.False, node.name);
                    Assert.That(node is Button, Is.False); Assert.That(node.name.StartsWith("player-", StringComparison.Ordinal), Is.False);
                    var label = node as Label; if (label != null) { Assert.That(label.enableRichText, Is.False); }
                }
                Assert.That(instance.Q<Label>("theme-variant-name").text, Is.EqualTo(theme));
                Assert.That(f.Root.Query<Image>("player-action-icon").ToList().Count, Is.EqualTo(1));
                Assert.That(f.Root.Query<Button>(className: "player-buy").ToList().Count, Is.EqualTo(3));
            }
        }
        [TestCase("idle")]
        [TestCase("pressed")]
        [TestCase("success")]
        public void AuthoredBackgrounds_LeaveNativeStageVisibleAndInformationRegionsOpaque(string state)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var player = f.Root.Q<VisualElement>("morak-player"); var tap = f.Root.Q<VisualElement>("player-tap");
                if (state != "idle") { tap.AddToClassList("player-" + state); }
                // Show an existing authored instance to resolve its decoration style as well as its ancestors.
                var instance = Instance(f.Root, "Warm"); instance.style.display = DisplayStyle.Flex; f.Layout();
                Assert.That(player.resolvedStyle.backgroundColor.a, Is.EqualTo(0));
                Assert.That(tap.resolvedStyle.backgroundColor.a, Is.InRange(0.01f, 0.99f));
                Assert.That(instance[0].resolvedStyle.backgroundColor.a, Is.EqualTo(0));
                Assert.That(f.Root.Q<VisualElement>("player-top").resolvedStyle.backgroundColor.a, Is.EqualTo(1));
                Assert.That(f.Root.Q<ScrollView>("player-bottom").resolvedStyle.backgroundColor.a, Is.EqualTo(1));
                Assert.That(tap.pickingMode, Is.EqualTo(PickingMode.Position));
                Assert.That(f.Root.Q<VisualElement>("player-overlay").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            }
        }
        private static PlayerThemeSource UiSource(string theme, List<Object> owned)
        {
            string id = theme == "Warm" ? "theme-0001" : "theme-0002";
            var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "tap-decoration"));
            var definition = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ThemeRoot + theme + "TapDecoration.uxml");
            // Isolate the real UXML binding from the production catalog integration scheduled for15-5.
            string guid = theme == "Warm" ? new string('1', 32) : new string('2', 32);
            var descriptor = new ThemeAssetCatalogSnapshot(id, definition.Revision,
                new[] { new ThemeAssetCatalogSnapshot.Entry("tap-decoration", ThemeRoleKind.UiTemplate,
                    new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(VisualTreeAsset).FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]) },
                new ThemeAssetCatalogSnapshot.Effect[0], "product-ui-" + theme);
            var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}"); owned.Add(catalog); owned.Add(text);
            catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", tree) }); catalog.RecordEditorValidation(descriptor.Fingerprint);
            return new PlayerThemeSource(definition, new VersionedUnityThemeAssetResolver(null, new[] { catalog },
                new Dictionary<string, ThemeAssetCatalogSnapshot> { { id, descriptor } }), descriptor);
        }
        private static PlayerPresentationBindings Bindings(string theme)
        {
            return new PlayerPresentationBindings(null, new[] { new PlayerPresentationBindings.Ui(theme == "Warm" ? "theme-0001" : "theme-0002",
                "tap-surface", "", "theme-tap-slot", "theme-tap-" + theme.ToLowerInvariant()) },
                new PlayerPresentationBindings.ObjectSlot[0], new PlayerPresentationBindings.EffectSlot[0], new PlayerPresentationBindings.Panel[0]);
        }
        [Test]
        public void ActualUiSources_WarmCoolWarmOffPreserveCommandNodesAndSingleTapPublication()
        {
            var owned = new List<Object>();
            try
            {
                using (var f = new PlayerGameplayPresentationTests.Fixture())
                {
                    var warm = Instance(f.Root, "Warm"); var cool = Instance(f.Root, "Cool");
                    var nodes = f.Root.Query<VisualElement>().ToList(); var parents = new Dictionary<VisualElement, VisualElement>();
                    foreach (var node in nodes) { parents.Add(node, node.parent); }
                    var button = f.Root.Q<Button>("buy-automation-0001"); int count = 0;
                    foreach (string selection in new[] { "Warm", "Cool", "Warm", "Off" })
                    {
                        var source = selection == "Off" ? new PlayerThemeSource(null, null) : UiSource(selection, owned);
                        var bindings = selection == "Off" ? new PlayerPresentationBindings() : Bindings(selection);
                        var owner = GameplayModelTestData.Valid(f.Prepare(source, bindings, count + 1));
                        Display(warm, DisplayStyle.None); Display(cool, DisplayStyle.None);
                        Assert.That(owner.TryPublish(), Is.True); f.Layout();
                        Display(warm, selection == "Warm" ? DisplayStyle.Flex : DisplayStyle.None);
                        Display(cool, selection == "Cool" ? DisplayStyle.Flex : DisplayStyle.None);
                        owner.Controller.Down(1, 10, 10, "tap");
                        var result = owner.Controller.Up(1, 10, 10, "tap"); GameSessionTestData.Success(result);
                        Assert.That(result.InputPublished, Is.True); Assert.That(owner.Controller.Up(1, 10, 10, "tap"), Is.Null);
                        count++; Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo(count.ToString()));
                        Assert.That(f.Root.Q<Button>("buy-automation-0001"), Is.SameAs(button));
                        Assert.That(f.Root.Query<VisualElement>().ToList().Count, Is.EqualTo(nodes.Count));
                        foreach (var node in nodes) { Assert.That(node.parent, Is.SameAs(parents[node])); }
                        owner.Dispose(); f.Layout(); Display(warm, DisplayStyle.None); Display(cool, DisplayStyle.None);
                    }
                    Assert.That(warm.templateSource != null && cool.templateSource != null, Is.True);
                }
            }
            finally { for (int i = owned.Count - 1; i >= 0; i--) { Object.DestroyImmediate(owned[i]); } }
        }
    }
}