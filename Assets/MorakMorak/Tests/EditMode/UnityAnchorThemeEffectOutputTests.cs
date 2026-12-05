using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Vector3 = UnityEngine.Vector3;

namespace MorakMorak.Tests.EditMode
{
    public sealed class UnityAnchorThemeEffectOutputTests
    {
        private sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            { return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("pool-test", Counter, 1000)); }
        }
        private readonly List<Object> _owned = new List<Object>();
        private GameplayModelTestData _data;
        private ThemeDefinitionSnapshot _theme;
        private ThemeAssetCatalogV2 _catalog;
        private PreparedUnityThemeAssets _assets;
        private ThemeAssetCatalogSnapshot _descriptor;
        private GameObject _anchor, _source, _tap, _tap2, _purchase;
        private UnityAnchorThemeEffectOutput.Slot[] _slots;
        private UnityAnchorThemeEffectOutput _output;
        private readonly Rect _area = new Rect(-2, 3, 8, 4);

        [SetUp]
        public void SetUp()
        {
            _data = new GameplayModelTestData();
            _anchor = Make("test-effect-anchor", active: true); _source = Make("test-effect-source");
            _tap = Make("test-tap", _anchor.transform); _tap2 = Make("test-tap2", _anchor.transform); _purchase = Make("test-purchase", _anchor.transform);
            _tap.transform.localPosition = new Vector3(10, 20, 7);
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "shared-effect"), ThemeTestData.Role("purchase-success-effect", "effect-prefab", "shared-effect"));
            _theme = Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            var reference = new ThemeAssetCatalogSnapshot.Reference(new string('1', 32), "1", typeof(GameObject).FullName, new string('A', 64));
            _descriptor = new ThemeAssetCatalogSnapshot(_theme.ThemeId, 1,
                new[] { new ThemeAssetCatalogSnapshot.Entry("shared-effect", ThemeRoleKind.EffectPrefab, reference, new ThemeAssetCatalogSnapshot.Reference[0]) },
                new[] { new ThemeAssetCatalogSnapshot.Effect("shared-effect", 1000, 2, "anchor-local") }, "test-pool-proof");
            _assets = Supply(_descriptor);
            _slots = new[] { Slot(_tap), Slot(_tap2), Slot(_purchase, "automation-0001") };
            _output = Output();
        }
        [TearDown]
        public void TearDown()
        {
            if (_output != null) { _output.Dispose(); }
            if (_assets != null) { _assets.Dispose(); }
            for (int i = _owned.Count - 1; i >= 0; i--) { if (_owned[i] != null) { Object.DestroyImmediate(_owned[i]); } } _owned.Clear();
        }
        private GameObject Make(string name, Transform parent = null, bool active = false)
        { var value = new GameObject(name); value.SetActive(active); if (parent != null) { value.transform.SetParent(parent, false); } _owned.Add(value); return value; }
        private UnityAnchorThemeEffectOutput.Slot Slot(GameObject instance, string content = null)
        { return new UnityAnchorThemeEffectOutput.Slot("shared-effect", content, _source, _anchor.transform, instance, _area); }
        private UnityAnchorThemeEffectOutput Output(UnityAnchorThemeEffectOutput.Slot[] slots = null, PreparedUnityThemeAssets assets = null)
        { return new UnityAnchorThemeEffectOutput(_theme, assets ?? _assets, _data.Stamp, 7, slots ?? _slots, new Shader[0]); }
        private PreparedUnityThemeAssets Supply(ThemeAssetCatalogSnapshot descriptor)
        {
            // Synthetic sealed runtime supply, not Editor prefab/export provenance validation.
            var text = new TextAsset("{}"); _catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(_catalog);
            _catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(new string('1', 32), "1", _source) }); _catalog.RecordEditorValidation(descriptor.Fingerprint);
            var resolver = new VersionedUnityThemeAssetResolver(null, new[] { _catalog }, new Dictionary<string, ThemeAssetCatalogSnapshot> { { _theme.ThemeId, descriptor } });
            return (PreparedUnityThemeAssets)Valid(resolver.Prepare(_theme));
        }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value; }
        private ThemeEffectRequest Request(long revision, string action = "tap", string content = null, long generation = 7, GameplayStamp stamp = null, ExactValue x = null)
        { return new ThemeEffectRequest(stamp ?? _data.At(revision), generation, revision, action, action == "purchase" ? content ?? "automation-0001" : null,
            ExactValue.One, x ?? ExactValue.Create(1, 4), ExactValue.Create(1, 2)); }
        private IThemeEffectLease Play(long revision, string action = "tap") { return Valid(_output.TryPlay(Request(revision, action))); }
        private ParticleSystem AddParticles(GameObject instance)
        {
            var particles = instance.AddComponent<ParticleSystem>(); var main = particles.main;
            main.playOnAwake = false; main.loop = false; main.stopAction = ParticleSystemStopAction.None; main.maxParticles = 1;
            instance.GetComponent<ParticleSystemRenderer>().sharedMaterials = new Material[0]; return particles;
        }

        [Test]
        public void PlayCancelAndReuse_KeepAuthoredParentTransformAndBorrowedAssets()
        {
            var original = _tap.transform.localPosition; var rotation = _tap.transform.localRotation; var scale = _tap.transform.localScale;
            var first = Play(1); Assert.That(first.IsActive, Is.True); Assert.That(_tap.transform.localPosition, Is.EqualTo(new Vector3(0, 5, 7)));
            Assert.That(_tap.transform.parent, Is.EqualTo(_anchor.transform)); Assert.That(_output.PoolSize, Is.EqualTo(3));
            first.Cancel(); first.Dispose(); Assert.That(_tap.activeSelf, Is.False); Assert.That(_tap.transform.localPosition, Is.EqualTo(original));
            var second = Play(2); first.Cancel(); Assert.That(second.IsActive, Is.True); Assert.That(_tap.activeSelf, Is.True);
            second.Dispose(); Assert.That(_tap.transform.localRotation, Is.EqualTo(rotation)); Assert.That(_tap.transform.localScale, Is.EqualTo(scale));
            Assert.That(_assets.IsValid && _source != null && _tap != null && _anchor != null, Is.True);
        }
        [Test]
        public void AliasedRoles_ShareCapacityAndNeverGrowThePhysicalPool()
        {
            var first = Play(1); var purchase = Play(2, "purchase"); Assert.That(_purchase.activeSelf, Is.True);
            ThemeTestData.Error(_output.TryPlay(Request(3)), "PresentationEffectCapacityExceeded");
            first.Cancel(); var next = Play(4); Assert.That(next.IsActive && purchase.IsActive, Is.True); Assert.That(_output.PoolSize, Is.EqualTo(3));
            ThemeTestData.Error(_output.TryPlay(Request(3)), "DuplicateThemeEffectRequest");
        }
        [Test]
        public void MissingContentSlot_IsOptionalFailureAndConsumesTheInput()
        {
            ThemeTestData.Error(_output.TryPlay(Request(1, "purchase", "automation-0002")), "PresentationEffectCapacityExceeded");
            ThemeTestData.Error(_output.TryPlay(Request(1)), "DuplicateThemeEffectRequest"); Assert.That(_output.ActiveCount, Is.Zero); Assert.That(Play(2).IsActive, Is.True);
        }
        [Test]
        public void RealParticles_PlayExplicitlyAndStopClearBeforeReturningSlot()
        {
            _output.Dispose(); var particles = AddParticles(_tap); _output = Output();
            var lease = Play(1); Assert.That(particles.isPlaying, Is.True); Assert.That(lease.IsActive, Is.True);
            particles.Emit(1); Assert.That(particles.particleCount, Is.GreaterThan(0));
            lease.Cancel(); Assert.That(particles.isPlaying, Is.False); Assert.That(particles.particleCount, Is.Zero); Assert.That(_tap.activeSelf, Is.False);
            Assert.That(_tap.transform.localPosition, Is.EqualTo(new Vector3(10, 20, 7)));
        }
        [Test]
        public void CoordinatorDeadline_StopsActualOutputWithoutAnotherPlayerInput()
        {
            var clock = new Clock(); var settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect> { { "tap-success-effect", _descriptor.Effects[0] } };
            using (var coordinator = new ThemeEffectCoordinator(_data.Stamp, 7, settings, clock, _output))
            {
                var lease = Valid(coordinator.TryPlay(Request(1))); Assert.That(_tap.activeSelf, Is.True);
                clock.Counter = 999; coordinator.Advance(); Assert.That(lease.IsActive, Is.True);
                clock.Counter = 1000; coordinator.Advance(); Assert.That(lease.IsActive, Is.False); Assert.That(_tap.activeSelf, Is.False); Assert.That(_output.ActiveCount, Is.Zero);
            }
            Assert.That(_assets.IsValid, Is.True); Assert.That(Play(2).IsActive, Is.True); // Coordinator borrowed the port.
        }
        [Test]
        public void NaturalParticleEnd_IsObservedAndTheSameSlotCanBeReused()
        {
            _output.Dispose(); var particles = AddParticles(_tap); _output = Output(); var first = Play(1);
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); Assert.That(first.IsActive, Is.False);
            var next = Play(2); Assert.That(next.IsActive, Is.True); first.Cancel(); Assert.That(next.IsActive, Is.True); Assert.That(_output.PoolSize, Is.EqualTo(3));
        }
        [TestCase("catalog")]
        [TestCase("source")]
        public void BorrowedSupplyLoss_AllowsSafeCleanupWithoutDestroyingInstances(string change)
        {
            var lease = Play(1); if (change == "catalog") { _catalog.ClearValidation(); } else { Object.DestroyImmediate(_source); }
            Assert.That(lease.IsActive, Is.False); lease.Dispose(); Assert.That(_tap.activeSelf, Is.False); Assert.That(_tap != null, Is.True);
            ThemeTestData.Error(_output.TryPlay(Request(2)), "InvalidThemeEffectAssets");
        }
        [TestCase("component")]
        [TestCase("child")]
        [TestCase("parent")]
        public void ExternalUnsafeMutation_QuarantinesSlotAndNeverInvokesUnsafeCleanup(string change)
        {
            var lease = Play(1);
            if (change == "component") { _tap.AddComponent<AudioSource>(); }
            if (change == "child") { Make("injected-child", _tap.transform); }
            if (change == "parent") { _tap.transform.SetParent(null, false); }
            Assert.That(lease.IsActive, Is.False); lease.Cancel(); Assert.That(_output.CleanupError.Code, Is.EqualTo("UnsafeEffectCleanupSkipped"));
            Assert.That(_tap.activeSelf, Is.True); Assert.That(Play(2).IsActive, Is.True); Assert.That(_tap2.activeSelf, Is.True);
            lease.Cancel(); Assert.That(_tap2.activeSelf, Is.True);
        }
        [Test]
        public void AnchorInactiveAndOldExecution_RejectBeforePlayback()
        {
            _anchor.SetActive(false); ThemeTestData.Error(_output.TryPlay(Request(1)), "ThemeEffectAnchorInactive"); Assert.That(_tap.activeSelf, Is.False);
            _anchor.SetActive(true);
            ThemeTestData.Error(_output.TryPlay(Request(2, generation: 6)), "StaleThemeEffectRequest");
            ThemeTestData.Error(_output.TryPlay(Request(2, stamp: new GameplayModelTestData().At(2))), "StaleThemeEffectRequest");
            Assert.That(Play(2).IsActive, Is.True);
        }
        [Test]
        public void HugeNormalizedFraction_MapsToFinitePresentationCoordinates()
        {
            var huge = BigInteger.Pow(10, 400); var lease = Valid(_output.TryPlay(Request(1, x: ExactValue.Create(huge, huge * 2 + 1))));
            Assert.That(lease.IsActive, Is.True); Assert.That(_tap.transform.localPosition.x, Is.InRange(_area.xMin, _area.xMax));
            Assert.That(float.IsNaN(_tap.transform.localPosition.x) || float.IsInfinity(_tap.transform.localPosition.x), Is.False);
        }
        [Test]
        public void CancelAllCloseAndLateLease_LeaveBorrowedSourcesIntact()
        {
            var first = Play(1); Play(2, "purchase"); _output.CancelAll(); _output.CancelAll(); Assert.That(_output.ActiveCount, Is.Zero);
            var next = Play(3); first.Dispose(); Assert.That(next.IsActive, Is.True); _output.Dispose(); _output.Dispose();
            Assert.That(_tap.activeSelf || _purchase.activeSelf, Is.False); Assert.That(_assets.IsValid && _source != null, Is.True);
            ThemeTestData.Error(_output.TryPlay(Request(4)), "ThemeEffectOutputClosed");
        }
        [TestCase("duplicate")]
        [TestCase("active")]
        [TestCase("parent")]
        [TestCase("source")]
        [TestCase("area")]
        [TestCase("too-many")]
        [TestCase("missing")]
        public void InvalidPoolConstruction_DoesNotNormalizeOrActivateObjects(string change)
        {
            _output.Dispose(); var slots = (UnityAnchorThemeEffectOutput.Slot[])_slots.Clone();
            if (change == "duplicate") { slots[1] = slots[0]; }
            if (change == "active") { _tap.SetActive(true); }
            if (change == "parent") { _tap.transform.SetParent(null, false); }
            if (change == "source") { slots[0] = new UnityAnchorThemeEffectOutput.Slot("shared-effect", null, _tap, _anchor.transform, _tap, _area); }
            if (change == "area") { slots[0] = new UnityAnchorThemeEffectOutput.Slot("shared-effect", null, _source, _anchor.transform, _tap, new Rect(0, 0, float.NaN, 1)); }
            if (change == "too-many") { slots = new UnityAnchorThemeEffectOutput.Slot[17]; }
            if (change == "missing") { slots = new UnityAnchorThemeEffectOutput.Slot[0]; }
            Assert.Throws<ArgumentException>(() => Output(slots)); Assert.That(_tap.activeSelf, Is.EqualTo(change == "active")); Assert.That(_tap2.activeSelf || _purchase.activeSelf, Is.False);
        }
        [TestCase("audio")]
        [TestCase("loop")]
        [TestCase("autoplay")]
        public void UnsafeInstanceSettings_AreRejectedWithoutPlaying(string change)
        {
            _output.Dispose();
            if (change == "audio") { _tap.AddComponent<AudioSource>(); }
            else { var particles = AddParticles(_tap); var main = particles.main; if (change == "loop") { main.loop = true; } else { main.playOnAwake = true; } }
            Assert.Throws<ArgumentException>(() => Output()); Assert.That(_tap.activeSelf, Is.False);
        }
        [Test]
        public void PanelLocalDescriptor_IsExplicitlyDeferredRatherThanPlayedInAnchorSpace()
        {
            _output.Dispose(); _assets.Dispose();
            var descriptor = new ThemeAssetCatalogSnapshot(_theme.ThemeId, 1, _descriptor.Entries,
                new[] { new ThemeAssetCatalogSnapshot.Effect("shared-effect", 1000, 2, "panel-local") }, "test-panel-proof");
            _assets = Supply(descriptor);
            var error = Assert.Throws<ArgumentException>(() => Output()); Assert.That(error.Message, Does.Contain("UnsupportedThemeEffectSpace")); Assert.That(_tap.activeSelf, Is.False);
        }
        [Test]
        public void OffOutput_HasNoSlotsAndNeverCreatesFallbackObjects()
        {
            using (var off = new UnityAnchorThemeEffectOutput(null, null, _data.Stamp, 7, new UnityAnchorThemeEffectOutput.Slot[0], new Shader[0]))
            { ThemeTestData.Error(off.TryPlay(Request(1)), "ThemeEffectNotConfigured"); Assert.That(off.PoolSize, Is.Zero); }
        }
    }
}
