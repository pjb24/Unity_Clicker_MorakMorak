using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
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
    public sealed class PlayerPresentationBindingsTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private GameplayModelTestData _data;
        private ThemeDefinitionSnapshot _theme;
        private PreparedUnityThemeAssets _assets;
        private VisualElement _root;
        private GameObject _anchor, _objectSource, _object, _effectSource, _tap, _purchase1, _purchase2;
        private Camera _camera;
        private PlayerPresentationBindings.Ui[] _ui;
        private PlayerPresentationBindings.ObjectSlot[] _objects;
        private PlayerPresentationBindings.EffectSlot[] _effects;
        private PlayerPresentationBindings.Panel[] _panels;
        private readonly string[] _ids = { "automation-0001", "automation-0002" };
        [SetUp]
        public void SetUp()
        {
            _data = new GameplayModelTestData();
            var host = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/Host.uxml"); Assert.That(host != null, Is.True);
            _root = host.CloneTree(); // Test-only authored fixture cloning.
            _anchor = Make("test-anchor", active: true); _objectSource = Make("test-object-source"); _effectSource = Make("test-effect-source");
            _object = Make("test-object", _anchor.transform); _tap = Make("test-effect-tap", _anchor.transform);
            _purchase1 = Make("test-effect-purchase1", _anchor.transform); _purchase2 = Make("test-effect-purchase2", _anchor.transform);
            _camera = Make("test-camera", active: true).AddComponent<Camera>(); _camera.pixelRect = new Rect(0, 0, 800, 400);
            _ui = new[] { new PlayerPresentationBindings.Ui("theme-0001", "tap-surface", "", "tap-slot", "tap-Warm"),
                new PlayerPresentationBindings.Ui("theme-0001", "automation-row", _ids[0], "row1-slot", "row1-Warm"),
                new PlayerPresentationBindings.Ui("theme-0001", "automation-row", _ids[1], "row2-slot", "row2-Warm") };
            _objects = new[] { new PlayerPresentationBindings.ObjectSlot("theme-0001", _objectSource, _object) };
            Configure("anchor-local");
        }
        [TearDown]
        public void TearDown()
        {
            if (_assets != null) { _assets.Dispose(); }
            for (int i = _owned.Count - 1; i >= 0; i--) { if (_owned[i] != null) { Object.DestroyImmediate(_owned[i]); } } _owned.Clear();
        }
        private GameObject Make(string name, Transform parent = null, bool active = false)
        { var value = new GameObject(name); value.SetActive(active); if (parent != null) { value.transform.SetParent(parent, false); } _owned.Add(value); return value; }
        private void Configure(string space)
        {
            if (_assets != null) { _assets.Dispose(); }
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "ui-root"), ThemeTestData.Role("automation-row", "ui-template", "ui-root"),
                ThemeTestData.Role("scene-decoration", "object-prefab", "object-root"), ThemeTestData.Role("tap-success-effect", "effect-prefab", "effect-root"), ThemeTestData.Role("purchase-success-effect", "effect-prefab", "effect-root"));
            _theme = Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/Warm.uxml");
            string guid = new string('1', 32); var entries = new List<ThemeAssetCatalogSnapshot.Entry>(); var bindings = new List<ThemeAssetCatalogV2.Binding>();
            var values = new Object[] { tree, _objectSource, _effectSource }; var keys = new[] { "ui-root", "object-root", "effect-root" };
            var kinds = new[] { ThemeRoleKind.UiTemplate, ThemeRoleKind.ObjectPrefab, ThemeRoleKind.EffectPrefab };
            for (int i = 0; i < values.Length; i++)
            {
                string file = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                entries.Add(new ThemeAssetCatalogSnapshot.Entry(keys[i], kinds[i], new ThemeAssetCatalogSnapshot.Reference(guid, file, values[i].GetType().FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]));
                bindings.Add(new ThemeAssetCatalogV2.Binding(guid, file, values[i]));
            }
            var descriptor = new ThemeAssetCatalogSnapshot(_theme.ThemeId, 1, entries, new[] { new ThemeAssetCatalogSnapshot.Effect("effect-root", 1000, 2, space) }, "test-bindings-" + space);
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(catalog);
            // Synthetic runtime supply isolates host wiring from Editor export/hash validation.
            catalog.Configure(text, bindings.ToArray()); catalog.RecordEditorValidation(descriptor.Fingerprint);
            _assets = (PreparedUnityThemeAssets)Valid(new VersionedUnityThemeAssetResolver(null, new[] { catalog }, new Dictionary<string, ThemeAssetCatalogSnapshot> { { _theme.ThemeId, descriptor } }).Prepare(_theme));
            _effects = new[] { Effect(_tap, null, space), Effect(_purchase1, _ids[0], space), Effect(_purchase2, _ids[1], space) };
            _panels = space == "panel-local" ? new[] { new PlayerPresentationBindings.Panel(_theme.ThemeId, "effect-root", _camera, new Rect(0, 0, 1, 1)) } : new PlayerPresentationBindings.Panel[0];
        }
        private PlayerPresentationBindings.EffectSlot Effect(GameObject instance, string content, string space)
        { return new PlayerPresentationBindings.EffectSlot(_theme.ThemeId, "effect-root", content, space, _effectSource, _anchor.transform, instance, new Rect(-10, -10, 20, 20)); }
        private PlayerPresentationBindings Config()
        { return new PlayerPresentationBindings(_anchor.transform, _ui, _objects, _effects, _panels); }
        private FeatureValidationResult<PlayerPresentationBindings.Resolved> Resolve(PlayerPresentationBindings config = null)
        { return (config ?? Config()).Resolve(_theme, _assets, _root, _data.Stamp, _ids, new Shader[0]); }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + " " + result.Error.Details); return result.Value; }

        [Test]
        public void ReadOnlyResolve_PreservesTreeInputStylesAndNativeVisibilityAndAssets()
        {
            var container = _root.Q("tap-slot"); var label = _root.Q<TemplateContainer>("tap-Warm").Q<Label>(); label.enableRichText = true;
            var picking = container.pickingMode; int children = _root.childCount; var position = _tap.transform.localPosition;
            var result = Valid(Resolve()); Assert.That(result.CopyTargets().Length, Is.EqualTo(3)); Assert.That(result.CopyObjects().Length, Is.EqualTo(1)); Assert.That(result.CopyEffects().Length, Is.EqualTo(3));
            Assert.That(container.pickingMode, Is.EqualTo(picking)); Assert.That(label.enableRichText, Is.True); Assert.That(_root.childCount, Is.EqualTo(children));
            Assert.That(_object.activeSelf || _tap.activeSelf || _purchase1.activeSelf || _purchase2.activeSelf, Is.False);
            Assert.That(_tap.transform.localPosition, Is.EqualTo(position)); Assert.That(_assets.IsValid, Is.True);
        }
        [Test]
        public void InputAndResultCopies_DoNotAllowArrayOrFrameMapMutation()
        {
            Configure("panel-local"); var config = Config(); _ui[0] = default(PlayerPresentationBindings.Ui); _effects[0] = default(PlayerPresentationBindings.EffectSlot);
            var resolved = Valid(Resolve(config)); var targets = resolved.CopyTargets(); targets[0] = null; var effects = resolved.CopyEffects(); effects[0] = null;
            var panels = resolved.CopyPanels(); panels.Clear();
            Assert.That(resolved.CopyTargets()[0], Is.Not.Null); Assert.That(resolved.CopyEffects()[0], Is.Not.Null); Assert.That(resolved.CopyPanels().Count, Is.EqualTo(1));
            Assert.That(_tap.activeSelf, Is.False);
        }
        [TestCase("missing-ui", "MissingPreparedDecorationSlot")]
        [TestCase("duplicate-ui", "DuplicatePlayerPresentationBinding")]
        [TestCase("content", "InvalidPlayerPresentationContent")]
        [TestCase("wrong-template", "InvalidPlayerPresentationUiSlot")]
        [TestCase("missing-object", "MissingPreparedDecorationSlot")]
        [TestCase("duplicate-object", "DuplicatePlayerPresentationBinding")]
        [TestCase("object-source", "InvalidPlayerPresentationObjectSlot")]
        [TestCase("object-active", "InvalidPlayerPresentationObjectSlot")]
        [TestCase("missing-effect", "MissingPreparedEffectSlot")]
        [TestCase("effect-space", "ThemeEffectSpaceMismatch")]
        [TestCase("effect-duplicate", "DuplicatePlayerPresentationBinding")]
        public void InvalidSelectedBindings_ReturnNoPartialSnapshotAndDoNotActivate(string change, string code)
        {
            if (change == "missing-ui") { _ui = new[] { _ui[0], _ui[1] }; }
            if (change == "duplicate-ui") { _ui = new[] { _ui[0], _ui[0], _ui[1], _ui[2] }; }
            if (change == "content") { _ui[1] = new PlayerPresentationBindings.Ui(_theme.ThemeId, "automation-row", "automation-9999", "row1-slot", "row1-Warm"); }
            if (change == "wrong-template") { _ui[0] = new PlayerPresentationBindings.Ui(_theme.ThemeId, "tap-surface", "", "tap-slot", "tap-Cool"); }
            if (change == "missing-object") { _objects = new PlayerPresentationBindings.ObjectSlot[0]; }
            if (change == "duplicate-object") { _objects = new[] { _objects[0], _objects[0] }; }
            if (change == "object-source") { _objects[0] = new PlayerPresentationBindings.ObjectSlot(_theme.ThemeId, _effectSource, _object); }
            if (change == "object-active") { _object.SetActive(true); }
            if (change == "missing-effect") { _effects = new[] { _effects[0], _effects[1] }; }
            if (change == "effect-space") { _effects[0] = Effect(_tap, null, "panel-local"); }
            if (change == "effect-duplicate") { _effects = new[] { _effects[0], _effects[0], _effects[1], _effects[2] }; }
            ThemeTestData.Error(Resolve(), code); Assert.That(_tap.activeSelf, Is.False); Assert.That(_object.activeSelf, Is.EqualTo(change == "object-active")); Assert.That(_assets.IsValid, Is.True);
        }
        [Test]
        public void DuplicateUiName_IsRejectedInsteadOfBindingTheFirstMatch()
        {
            _root.Add(new VisualElement { name = "tap-slot" }); ThemeTestData.Error(Resolve(), "InvalidPlayerPresentationUiSlot");
        }
        [Test]
        public void ForbiddenAuthoredUi_ReusesActualSubtreeValidationWithoutNormalizingIt()
        {
            _root.Q<TemplateContainer>("tap-Warm")[0].Add(new Button()); ThemeTestData.Error(Resolve(), "UnsupportedThemeUiElement");
        }
        [TestCase("object")]
        [TestCase("effect")]
        public void UnsafeNativeComponent_IsDiagnosedWithoutCleanupOrPlayback(string kind)
        {
            (kind == "object" ? _object : _tap).AddComponent<AudioSource>(); Assert.That(Resolve().IsValid, Is.False); Assert.That(_tap.activeSelf || _object.activeSelf, Is.False);
        }
        [TestCase("missing")]
        [TestCase("duplicate")]
        [TestCase("camera")]
        public void PanelMappings_AreCheckedBeforeAnyPlayback(string change)
        {
            Configure("panel-local");
            if (change == "missing") { _panels = new PlayerPresentationBindings.Panel[0]; }
            if (change == "duplicate") { _panels = new[] { _panels[0], _panels[0] }; }
            if (change == "camera") { _panels[0] = new PlayerPresentationBindings.Panel(_theme.ThemeId, "effect-root", null, new Rect(0, 0, 1, 1)); }
            Assert.That(Resolve().IsValid, Is.False); Assert.That(_tap.activeSelf, Is.False);
        }
        [Test]
        public void NativeObjectAndEffectCannotOwnTheSameInstance()
        {
            _effects[0] = Effect(_object, null, "anchor-local"); ThemeTestData.Error(Resolve(), "DuplicatePlayerPresentationBinding");
        }
        [Test]
        public void EffectAnchorInsideObjectRoot_IsRejectedWithoutMovingOrDeactivatingIt()
        {
            var effectAnchor = Make("test-nested-effect-anchor", _object.transform, active: true);
            var instances = new[] { _tap, _purchase1, _purchase2 };
            for (int i = 0; i < instances.Length; i++)
            {
                instances[i].transform.SetParent(effectAnchor.transform, false);
                _effects[i] = new PlayerPresentationBindings.EffectSlot(_theme.ThemeId, "effect-root", i == 0 ? null : _ids[i - 1], "anchor-local",
                    _effectSource, effectAnchor.transform, instances[i], new Rect(-10, -10, 20, 20));
            }
            ThemeTestData.Error(Resolve(), "OverlappingPreparedEffectSlots");
            Assert.That(effectAnchor.transform.parent, Is.EqualTo(_object.transform)); Assert.That(effectAnchor.activeSelf, Is.True); Assert.That(_object.activeSelf || _tap.activeSelf, Is.False);
        }
        [Test]
        public void OffAndUnselectedThemeBindings_DoNotRequireOrChangeThoseVisuals()
        {
            var config = Config(); var off = Valid(config.Resolve(null, null, null, _data.Stamp, _ids, new Shader[0])); Assert.That(off.CopyEffects().Length, Is.Zero);
            var rows = new List<PlayerPresentationBindings.Ui>(_ui) { new PlayerPresentationBindings.Ui("theme-0002", "unknown", "", "absent", "absent") }; _ui = rows.ToArray();
            Assert.That(Resolve().IsValid, Is.True); Assert.That(_assets.IsValid, Is.True);
        }
        [Test]
        public void MissingInputsAndStaleAssets_AreValidationFailures()
        {
            ThemeTestData.Error(Config().Resolve(_theme, _assets, _root, _data.Stamp, new[] { _ids[0], _ids[0] }, new Shader[0]), "InvalidPlayerPresentationContent");
            _assets.Dispose(); ThemeTestData.Error(Resolve(), "ThemeAssetIdentityMismatch");
        }
        [Test]
        public void InspectorStorage_RoundTripsWithoutRuntimeBindingOrActivation()
        {
            Configure("panel-local");
            var host = Make("test-host").AddComponent<PlayerGameplayHost>();
            // Exercise actual Inspector storage; native Undo/Redo preserves these live temporary references.
            using (var serialized = new SerializedObject(host))
            {
                var property = serialized.FindProperty("_presentationBindings"); Assert.That(property, Is.Not.Null);
                property.FindPropertyRelative("_decorationAnchor").objectReferenceValue = _anchor.transform;
                var ui = property.FindPropertyRelative("_ui"); ui.arraySize = _ui.Length;
                for (int i = 0; i < _ui.Length; i++)
                {
                    var row = ui.GetArrayElementAtIndex(i); var value = _ui[i];
                    row.FindPropertyRelative("_themeId").stringValue = value.ThemeId; row.FindPropertyRelative("_role").stringValue = value.Role;
                    row.FindPropertyRelative("_contentId").stringValue = value.ContentId; row.FindPropertyRelative("_containerName").stringValue = value.ContainerName;
                    row.FindPropertyRelative("_instanceName").stringValue = value.InstanceName;
                }
                var objects = property.FindPropertyRelative("_objects"); objects.arraySize = 1; var obj = objects.GetArrayElementAtIndex(0);
                obj.FindPropertyRelative("_themeId").stringValue = _theme.ThemeId; obj.FindPropertyRelative("_sourcePrefab").objectReferenceValue = _objectSource;
                obj.FindPropertyRelative("_instance").objectReferenceValue = _object;
                var effects = property.FindPropertyRelative("_effects"); effects.arraySize = _effects.Length;
                for (int i = 0; i < _effects.Length; i++)
                {
                    var row = effects.GetArrayElementAtIndex(i); var value = _effects[i]; var slot = value.ToSlot();
                    row.FindPropertyRelative("_themeId").stringValue = value.ThemeId; row.FindPropertyRelative("_key").stringValue = value.Key;
                    row.FindPropertyRelative("_contentId").stringValue = value.ContentId ?? ""; row.FindPropertyRelative("_space").stringValue = value.Space;
                    row.FindPropertyRelative("_sourcePrefab").objectReferenceValue = slot.SourcePrefab; row.FindPropertyRelative("_instance").objectReferenceValue = slot.Instance;
                    row.FindPropertyRelative("_anchor").objectReferenceValue = slot.Anchor; row.FindPropertyRelative("_area").rectValue = slot.Area;
                }
                var panels = property.FindPropertyRelative("_panels"); panels.arraySize = 1; var panel = panels.GetArrayElementAtIndex(0);
                panel.FindPropertyRelative("_themeId").stringValue = _theme.ThemeId; panel.FindPropertyRelative("_key").stringValue = "effect-root";
                panel.FindPropertyRelative("_camera").objectReferenceValue = _camera; panel.FindPropertyRelative("_viewport").rectValue = new Rect(0, 0, 1, 1);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var before = Valid(Resolve(host.PresentationBindings));
            Assert.That(before.CopyUi().Length, Is.EqualTo(3), "Inspector storage before Undo/Redo");
            Assert.That(before.CopyEffects()[0].ContentId, Is.Null, "Blank Inspector content is the tap slot.");
            Undo.IncrementCurrentGroup();
            try
            {
                // JSON persistence of temporary GameObject references is not a product storage contract.
                // Only this test-owned component enters Undo; never clear the user's global Undo history.
                Undo.RegisterCompleteObjectUndo(host, "Test presentation binding storage");
                using (var serialized = new SerializedObject(host))
                {
                    serialized.FindProperty("_presentationBindings").FindPropertyRelative("_ui").arraySize = 0;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                Undo.FlushUndoRecordObjects();
                ThemeTestData.Error(Resolve(host.PresentationBindings), "MissingPreparedDecorationSlot");
                Undo.PerformUndo();
                using (var restored = new SerializedObject(host))
                {
                    var bindings = restored.FindProperty("_presentationBindings");
                    Assert.That(bindings.FindPropertyRelative("_ui").arraySize, Is.EqualTo(3), "Undo restored UI rows.");
                    Assert.That(bindings.FindPropertyRelative("_decorationAnchor").objectReferenceValue, Is.EqualTo(_anchor.transform));
                    var obj = bindings.FindPropertyRelative("_objects").GetArrayElementAtIndex(0);
                    Assert.That(obj.FindPropertyRelative("_sourcePrefab").objectReferenceValue, Is.EqualTo(_objectSource));
                    Assert.That(obj.FindPropertyRelative("_instance").objectReferenceValue, Is.EqualTo(_object));
                }
                var result = Valid(Resolve(host.PresentationBindings)); Assert.That(result.CopyUi().Length, Is.EqualTo(3));
                Assert.That(result.CopyEffects().Length, Is.EqualTo(3)); Assert.That(result.CopyPanels()["effect-root"].Camera, Is.EqualTo(_camera));
                Assert.That(result.CopyObjects()[0].Instance, Is.EqualTo(_object)); Assert.That(result.CopyEffects()[0].ContentId, Is.Null);
                Undo.PerformRedo(); ThemeTestData.Error(Resolve(host.PresentationBindings), "MissingPreparedDecorationSlot");
                Undo.PerformUndo(); Assert.That(Resolve(host.PresentationBindings).IsValid, Is.True);
                Assert.That(_tap.activeSelf || _object.activeSelf, Is.False); Assert.That(_assets.IsValid, Is.True);
            }
            finally { Undo.ClearUndo(host); Undo.IncrementCurrentGroup(); }
        }
    }
}
