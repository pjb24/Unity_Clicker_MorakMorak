using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class UnityThemeEffectOutputTests
    {
        private sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            { return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("two-spaces", Counter, 1000)); }
        }
        private readonly List<Object> _owned = new List<Object>();
        private GameplayModelTestData _data;
        private GameObject _panelSource, _anchorSource, _panelAnchor, _anchor, _panelInstance, _panel2, _anchorInstance, _anchor2;
        private Camera _camera;
        private ThemeDefinitionSnapshot _theme;
        private PreparedUnityThemeAssets _assets;
        private ThemeAssetCatalogSnapshot _descriptor;
        private UnityAnchorThemeEffectOutput.Slot[] _slots;
        private Dictionary<string, UnityThemeEffectOutput.PanelFrame> _frames;
        private UnityThemeEffectOutput _output;
        private readonly Rect _panelArea = new Rect(-20, -20, 40, 40);
        [SetUp]
        public void SetUp()
        {
            _data = new GameplayModelTestData(); _panelSource = Make("test-panel-source"); _anchorSource = Make("test-anchor-source");
            _panelAnchor = Make("test-panel-plane", active: true); _anchor = Make("test-local-anchor", active: true);
            _panelInstance = Make("test-panel-slot", _panelAnchor.transform); _panel2 = Make("test-panel-slot2", _panelAnchor.transform);
            _anchorInstance = Make("test-anchor-slot", _anchor.transform); _anchor2 = Make("test-anchor-slot2", _anchor.transform);
            _panelInstance.transform.localPosition = new Vector3(3, 4, 0); _anchorInstance.transform.localPosition = new Vector3(1, 1, 2);
            var cameraObject = Make("test-explicit-camera", active: true); cameraObject.transform.position = new Vector3(0, 0, -10);
            _camera = cameraObject.AddComponent<Camera>(); _camera.orthographic = true; _camera.orthographicSize = 5;
            _camera.pixelRect = new Rect(0, 0, 800, 400); _camera.aspect = 2; _camera.nearClipPlane = .1f; _camera.farClipPlane = 100;
            Configure();
        }
        [TearDown]
        public void TearDown()
        {
            if (_output != null) { _output.Dispose(); } if (_assets != null) { _assets.Dispose(); }
            for (int i = _owned.Count - 1; i >= 0; i--) { if (_owned[i] != null) { Object.DestroyImmediate(_owned[i]); } } _owned.Clear();
        }
        private GameObject Make(string name, Transform parent = null, bool active = false)
        { var value = new GameObject(name); value.SetActive(active); if (parent != null) { value.transform.SetParent(parent, false); } _owned.Add(value); return value; }
        private void Configure(bool alias = false)
        {
            if (_output != null) { _output.Dispose(); } if (_assets != null) { _assets.Dispose(); }
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "panel-effect"), ThemeTestData.Role("purchase-success-effect", "effect-prefab", alias ? "panel-effect" : "anchor-effect"));
            _theme = Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            string guid = new string('1', 32);
            var panelRef = new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(GameObject).FullName, new string('A', 64));
            var anchorRef = new ThemeAssetCatalogSnapshot.Reference(guid, "2", typeof(GameObject).FullName, new string('B', 64));
            var entries = new List<ThemeAssetCatalogSnapshot.Entry> { new ThemeAssetCatalogSnapshot.Entry("panel-effect", ThemeRoleKind.EffectPrefab, panelRef, new ThemeAssetCatalogSnapshot.Reference[0]) };
            var effects = new List<ThemeAssetCatalogSnapshot.Effect> { new ThemeAssetCatalogSnapshot.Effect("panel-effect", 500, 2, "panel-local") };
            var bindings = new List<ThemeAssetCatalogV2.Binding> { new ThemeAssetCatalogV2.Binding(guid, "1", _panelSource) };
            if (!alias)
            {
                entries.Add(new ThemeAssetCatalogSnapshot.Entry("anchor-effect", ThemeRoleKind.EffectPrefab, anchorRef, new ThemeAssetCatalogSnapshot.Reference[0]));
                effects.Add(new ThemeAssetCatalogSnapshot.Effect("anchor-effect", 1000, 2, "anchor-local")); bindings.Add(new ThemeAssetCatalogV2.Binding(guid, "2", _anchorSource));
            }
            _descriptor = new ThemeAssetCatalogSnapshot(_theme.ThemeId, 1, entries, effects, alias ? "test-panel-alias" : "test-two-spaces");
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(catalog);
            // Synthetic runtime supply; no project prefab/Scene/export proof is fabricated.
            catalog.Configure(text, bindings.ToArray()); catalog.RecordEditorValidation(_descriptor.Fingerprint);
            var resolver = new VersionedUnityThemeAssetResolver(null, new[] { catalog }, new Dictionary<string, ThemeAssetCatalogSnapshot> { { _theme.ThemeId, _descriptor } });
            _assets = (PreparedUnityThemeAssets)Valid(resolver.Prepare(_theme));
            var localArea = alias ? _panelArea : new Rect(2, 3, 4, 8);
            _slots = new[] {
                new UnityAnchorThemeEffectOutput.Slot("panel-effect", null, _panelSource, _panelAnchor.transform, _panelInstance, _panelArea),
                new UnityAnchorThemeEffectOutput.Slot("panel-effect", null, _panelSource, _panelAnchor.transform, _panel2, _panelArea),
                new UnityAnchorThemeEffectOutput.Slot(alias ? "panel-effect" : "anchor-effect", "automation-0001", alias ? _panelSource : _anchorSource, _anchor.transform, _anchorInstance, localArea),
                new UnityAnchorThemeEffectOutput.Slot(alias ? "panel-effect" : "anchor-effect", "automation-0001", alias ? _panelSource : _anchorSource, _anchor.transform, _anchor2, localArea) };
            _frames = new Dictionary<string, UnityThemeEffectOutput.PanelFrame> { { "panel-effect", new UnityThemeEffectOutput.PanelFrame(_camera, new Rect(0, 0, 1, 1)) } };
            _output = Output();
        }
        private UnityThemeEffectOutput Output()
        { return new UnityThemeEffectOutput(_theme, _assets, _data.Stamp, 7, _slots, new Shader[0], _frames); }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value; }
        private ThemeEffectRequest Request(long revision, string action = "tap", long generation = 7)
        { return new ThemeEffectRequest(_data.At(revision), generation, revision, action, action == "purchase" ? "automation-0001" : null, ExactValue.One, ExactValue.Create(1, 4), ExactValue.Create(1, 4)); }
        private IThemeEffectLease Play(long revision, string action = "tap") { return Valid(_output.TryPlay(Request(revision, action))); }
        private void Position(Vector3 actual, float x, float y, float z)
        { Assert.That(actual.x, Is.EqualTo(x).Within(.001f)); Assert.That(actual.y, Is.EqualTo(y).Within(.001f)); Assert.That(actual.z, Is.EqualTo(z).Within(.001f)); }

        [Test]
        public void MixedSpaces_UseTopLeftPanelProjectionAndAnchorRectWithoutChangingHierarchy()
        {
            var panel = Play(1); var anchor = Play(2, "purchase");
            Position(_panelInstance.transform.localPosition, -5, 2.5f, 0); Position(_anchorInstance.transform.localPosition, 3, 5, 2);
            Assert.That(panel.IsActive && anchor.IsActive, Is.True); Assert.That(_output.ActiveCount, Is.EqualTo(2)); Assert.That(_output.PoolSize, Is.EqualTo(4));
            panel.Dispose(); Position(_panelInstance.transform.localPosition, 3, 4, 0); Assert.That(anchor.IsActive, Is.True);
            Assert.That(_panelInstance.transform.parent, Is.EqualTo(_panelAnchor.transform)); Assert.That(_assets.IsValid, Is.True);
        }
        [Test]
        public void PerspectiveProjection_IntersectsTheAuthoredPlane()
        {
            _camera.orthographic = false; _camera.fieldOfView = 90; Play(1); Position(_panelInstance.transform.position, -10, 5, 0);
        }
        [Test]
        public void RotatedScaledTranslatedPlane_ProducesTheSameProjectedWorldPoint()
        {
            _panelAnchor.transform.position = new Vector3(2, 1, 0); _panelAnchor.transform.rotation = Quaternion.Euler(0, 0, 90); _panelAnchor.transform.localScale = new Vector3(2, 1, 1);
            Play(1); Position(_panelInstance.transform.position, -5, 2.5f, 0);
        }
        [Test]
        public void ExplicitSubViewport_IsCopiedFromTheHostMappingWithoutScreenInference()
        {
            _output.Dispose(); _frames["panel-effect"] = new UnityThemeEffectOutput.PanelFrame(_camera, new Rect(.25f, .25f, .5f, .5f)); _output = Output();
            _frames.Clear(); Play(1); Position(_panelInstance.transform.localPosition, -2.5f, 1.25f, 0);
        }
        [Test]
        public void PanelTopLeftEdge_IsInsideTheInclusivePlaneClipBounds()
        {
            _output.Dispose(); var ray = _camera.ViewportPointToRay(new Vector3(0, 1, 0)); float distance;
            Assert.That(new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out distance), Is.True); var hit = ray.GetPoint(distance);
            var area = Rect.MinMaxRect(hit.x, hit.y - 20, hit.x + 40, hit.y);
            for (int i = 0; i < 2; i++) { var slot = _slots[i]; _slots[i] = new UnityAnchorThemeEffectOutput.Slot(slot.EffectKey, slot.ContentId, slot.SourcePrefab, slot.Anchor, slot.Instance, area); }
            _output = Output();
            var request = new ThemeEffectRequest(_data.At(1), 7, 1, "tap", null, ExactValue.One, ExactValue.Zero, ExactValue.Zero);
            Assert.That(Valid(_output.TryPlay(request)).IsActive, Is.True);
        }
        [TestCase("parallel")]
        [TestCase("behind")]
        [TestCase("degenerate")]
        [TestCase("outside")]
        public void ProjectionFailure_DoesNotActivatePanelOrDisturbAnchorPlayback(string change)
        {
            if (change == "parallel") { _panelAnchor.transform.rotation = Quaternion.Euler(0, 90, 0); }
            if (change == "behind") { _panelAnchor.transform.position = new Vector3(0, 0, -20); }
            if (change == "degenerate") { _panelAnchor.transform.localScale = new Vector3(0, 1, 1); }
            if (change == "outside")
            {
                _output.Dispose();
                for (int i = 0; i < 2; i++) { var slot = _slots[i]; _slots[i] = new UnityAnchorThemeEffectOutput.Slot(slot.EffectKey, slot.ContentId, slot.SourcePrefab, slot.Anchor, slot.Instance, new Rect(-1, -1, 2, 2)); }
                _output = Output();
            }
            var anchor = Play(1, "purchase"); ThemeTestData.Error(_output.TryPlay(Request(2)), "ThemeEffectPanelProjectionFailed");
            Assert.That(_panelInstance.activeSelf, Is.False); Assert.That(anchor.IsActive, Is.True); Assert.That(_output.ActiveCount, Is.EqualTo(1));
            ThemeTestData.Error(_output.TryPlay(Request(2)), "DuplicateThemeEffectRequest");
        }
        [TestCase("camera-transform")]
        [TestCase("projection")]
        [TestCase("viewport")]
        [TestCase("anchor")]
        [TestCase("disabled")]
        [TestCase("destroyed")]
        public void ChangedProjectionFrame_EndsOldLeaseAndStillAllowsSafeCleanup(string change)
        {
            var panel = Play(1);
            if (change == "camera-transform") { _camera.transform.position += Vector3.right; }
            if (change == "projection") { _camera.orthographicSize = 6; }
            if (change == "viewport")
            {
                // Use the actual normalized viewport; absolute pixel sizes depend on the Editor target.
                var before = _camera.rect;
                _camera.rect = new Rect(before.x, before.y, before.width * .5f, before.height);
                Assert.That(_camera.rect.Equals(before), Is.False, "The test must actually change the camera viewport.");
            }
            if (change == "anchor") { _panelAnchor.transform.position += Vector3.forward; }
            if (change == "disabled") { _camera.enabled = false; }
            if (change == "destroyed") { Object.DestroyImmediate(_camera.gameObject); }
            Assert.That(panel.IsActive, Is.False); var anchor = Play(2, "purchase"); Assert.That(anchor.IsActive, Is.True);
            Assert.That(_panelInstance.activeSelf, Is.False); panel.Cancel(); Assert.That(anchor.IsActive, Is.True);
        }
        [Test]
        public void AliasRolesAndMixedCapacities_UseOneFixedPoolAndOneInputSequence()
        {
            Configure(alias: true); var first = Play(1); var purchase = Play(2, "purchase");
            ThemeTestData.Error(_output.TryPlay(Request(3)), "PresentationEffectCapacityExceeded");
            first.Cancel(); var next = Play(4); first.Cancel(); Assert.That(next.IsActive && purchase.IsActive, Is.True); Assert.That(_output.PoolSize, Is.EqualTo(4));
            ThemeTestData.Error(_output.TryPlay(Request(3, "purchase")), "DuplicateThemeEffectRequest");
        }
        [Test]
        public void Coordinator_ExpiresBothSpacesAtTheirOwnDeadlinesAndBorrowsTheOutput()
        {
            var clock = new Clock(); var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect> {
                { "tap-success-effect", _descriptor.Effects[0] }, { "purchase-success-effect", _descriptor.Effects[1] } };
            using (var coordinator = new ThemeEffectCoordinator(_data.Stamp, 7, settings, clock, _output))
            {
                var panel = Valid(coordinator.TryPlay(Request(1))); var anchor = Valid(coordinator.TryPlay(Request(2, "purchase")));
                clock.Counter = 500; coordinator.Advance(); Assert.That(panel.IsActive, Is.False); Assert.That(anchor.IsActive, Is.True); Assert.That(_panelInstance.activeSelf, Is.False);
                clock.Counter = 1000; coordinator.Advance(); Assert.That(anchor.IsActive, Is.False); Assert.That(_output.ActiveCount, Is.Zero);
            }
            Assert.That(Play(3).IsActive, Is.True); Assert.That(_assets.IsValid, Is.True);
        }
        [TestCase("missing")]
        [TestCase("camera")]
        [TestCase("bounds")]
        [TestCase("extra")]
        public void InvalidPanelFrames_RejectConstructionWithoutTouchingSlots(string change)
        {
            _output.Dispose();
            if (change == "missing") { _frames.Clear(); }
            if (change == "camera") { _frames["panel-effect"] = new UnityThemeEffectOutput.PanelFrame(null, new Rect(0, 0, 1, 1)); }
            if (change == "bounds") { _frames["panel-effect"] = new UnityThemeEffectOutput.PanelFrame(_camera, new Rect(-1, 0, 1, 1)); }
            if (change == "extra") { _frames.Add("anchor-effect", new UnityThemeEffectOutput.PanelFrame(_camera, new Rect(0, 0, 1, 1))); }
            Assert.Throws<ArgumentException>(() => Output()); Assert.That(_panelInstance.activeSelf || _anchorInstance.activeSelf, Is.False);
        }
        [Test]
        public void CancelCloseAndLateLease_ProtectReusedSlotsInBothSpaces()
        {
            var old = Play(1); Play(2, "purchase"); _output.CancelAll(); var next = Play(3); old.Cancel(); Assert.That(next.IsActive, Is.True);
            _output.Dispose(); _output.Dispose(); Assert.That(_panelInstance.activeSelf || _anchorInstance.activeSelf, Is.False);
            Assert.That(_assets.IsValid && _panelSource != null && _anchorSource != null && _camera != null, Is.True);
            ThemeTestData.Error(_output.TryPlay(Request(4)), "ThemeEffectOutputClosed");
        }
        [Test]
        public void StaleGenerationAndOff_DoNotCreateOrActivateAnySlot()
        {
            ThemeTestData.Error(_output.TryPlay(Request(1, generation: 6)), "StaleThemeEffectRequest"); Assert.That(_output.ActiveCount, Is.Zero);
            using (var off = new UnityThemeEffectOutput(null, null, _data.Stamp, 7, new UnityAnchorThemeEffectOutput.Slot[0], new Shader[0], new Dictionary<string, UnityThemeEffectOutput.PanelFrame>()))
            { ThemeTestData.Error(off.TryPlay(Request(1)), "ThemeEffectNotConfigured"); Assert.That(off.PoolSize, Is.Zero); }
        }
    }
}
