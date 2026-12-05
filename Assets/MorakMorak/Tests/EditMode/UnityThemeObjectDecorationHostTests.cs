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
    public sealed class UnityThemeObjectDecorationHostTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<IDisposable> _leases = new List<IDisposable>();
        private GameObject _anchor, _warmSource, _coolSource, _warmObject, _coolObject, _child;
        private UnityThemeObjectDecorationHost _host;
        private UnityThemeObjectDecorationHost.Variant[] _variants;
        private ThemeDefinitionSnapshot _warm, _cool;
        private ThemeAssetCatalogV2 _warmCatalog;
        private Dictionary<string, ThemeAssetCatalogSnapshot> _descriptors;
        private VersionedUnityThemeAssetResolver _resolver;
        [SetUp]
        public void SetUp()
        {
            // Synthetic, test-only objects. No product prefab or Scene is created/read/changed.
            _anchor = Make("anchor"); _warmSource = Make("warm-source"); _coolSource = Make("cool-source");
            _warmObject = Make("warm-slot", _anchor.transform); _coolObject = Make("cool-slot", _anchor.transform);
            _child = Make("authored-child", _warmObject.transform); _child.SetActive(true);
            _variants = new[] { new UnityThemeObjectDecorationHost.Variant("theme-0001", _warmSource, _warmObject),
                new UnityThemeObjectDecorationHost.Variant("theme-0002", _coolSource, _coolObject) };
            _host = new UnityThemeObjectDecorationHost(_anchor.transform, _variants, new Shader[0]);
            _warm = Theme("theme-0001"); _cool = Theme("theme-0002");
            _descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot>();
            _warmCatalog = Catalog(_warm, _warmSource); var coolCatalog = Catalog(_cool, _coolSource);
            _resolver = new VersionedUnityThemeAssetResolver(null, new[] { _warmCatalog, coolCatalog }, _descriptors);
        }
        [TearDown]
        public void TearDown()
        {
            if (_host != null) { _host.Dispose(); }
            foreach (var lease in _leases) { lease.Dispose(); } _leases.Clear();
            for (int index = _owned.Count - 1; index >= 0; index--) { if (_owned[index] != null) { Object.DestroyImmediate(_owned[index]); } } _owned.Clear();
        }
        private GameObject Make(string name, Transform parent = null)
        { var value = new GameObject(name); value.SetActive(false); if (parent != null) { value.transform.SetParent(parent, false); } _owned.Add(value); return value; }
        private static ThemeDefinitionSnapshot Theme(string id)
        {
            var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("scene-decoration", "object-prefab", "object-root"));
            return Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
        }
        private ThemeAssetCatalogV2 Catalog(ThemeDefinitionSnapshot theme, GameObject source)
        {
            // Runtime adapter tests borrow a synthetic sealed descriptor; Editor prefab provenance is separate.
            string guid = theme.ThemeId == "theme-0001" ? new string('1', 32) : new string('2', 32);
            var reference = new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(GameObject).FullName, new string('A', 64));
            var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, 1,
                new[] { new ThemeAssetCatalogSnapshot.Entry("object-root", ThemeRoleKind.ObjectPrefab, reference, new ThemeAssetCatalogSnapshot.Reference[0]) },
                new ThemeAssetCatalogSnapshot.Effect[0], "test-object-" + guid);
            _descriptors.Add(theme.ThemeId, descriptor);
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); _owned.Add(text); _owned.Add(catalog);
            catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", source) }); catalog.RecordEditorValidation(descriptor.Fingerprint); return catalog;
        }
        private static T Valid<T>(FeatureValidationResult<T> result) where T : class
        { Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value; }
        private IPreparedThemeAssets Assets(ThemeDefinitionSnapshot theme)
        { var assets = Valid(_resolver.Prepare(theme)); _leases.Add(assets); return assets; }
        private IPreparedThemeDecoration Prepare(ThemeDefinitionSnapshot theme, long generation)
        { var lease = Valid(_host.Prepare(theme, theme == null ? null : Assets(theme), generation)); _leases.Add(lease); return lease; }
        private void Visible(string theme)
        { Assert.That(_warmObject.activeSelf, Is.EqualTo(theme == _warm.ThemeId)); Assert.That(_coolObject.activeSelf, Is.EqualTo(theme == _cool.ThemeId)); }

        [Test]
        public void PreparePublishOff_PreservesInstanceParentTransformAndChildState()
        {
            _warmObject.transform.localPosition = new Vector3(1, 2, 3); var scale = _warmObject.transform.localScale;
            var lease = Prepare(_warm, 1); Assert.That(lease.IsValid, Is.True); Assert.That(lease.IsPublished, Is.False); Visible(null);
            Assert.That(_host.TryPublish(lease, 0), Is.True); Visible(_warm.ThemeId);
            Assert.That(_warmObject.transform.parent, Is.EqualTo(_anchor.transform)); Assert.That(_child.activeSelf, Is.True);
            Assert.That(_warmObject.transform.localPosition, Is.EqualTo(new Vector3(1, 2, 3))); Assert.That(_warmObject.transform.localScale, Is.EqualTo(scale));
            var off = Prepare(null, 2); Assert.That(_host.TryPublish(off, 1), Is.True); Visible(null);
            Assert.That(lease.IsPublished, Is.False); Assert.That(off.IsValid, Is.True);
        }
        [Test]
        public void Coordinator_WarmCoolWarmOff_UsesActualObjectHostAndBorrowedSourceIdentity()
        {
            using (var coordinator = new ThemeDecorationCoordinator(new GameplayModelTestData().Stamp, _resolver, _host))
            {
                foreach (var theme in new[] { _warm, _cool, _warm, null })
                {
                    var candidate = Valid(coordinator.Prepare(theme, new[] { "scene-decoration" }, theme == null ? null : _descriptors[theme.ThemeId]));
                    Valid(coordinator.Publish(candidate)); Visible(theme == null ? null : theme.ThemeId);
                }
            }
            Assert.That(_warmSource != null && _coolSource != null && _warmObject != null && _anchor != null, Is.True);
        }
        [Test]
        public void CancelCloseAndLateDispose_DoNotDestroySourcesOrHideReusedInstance()
        {
            var assets = Assets(_warm); var cancelled = Valid(_host.Prepare(_warm, assets, 1)); cancelled.Dispose(); cancelled.Dispose(); Visible(null);
            Assert.That(assets.IsValid, Is.True);
            var first = Prepare(_warm, 2); Assert.That(_host.TryPublish(first, 0), Is.True);
            var second = Prepare(_cool, 3); Assert.That(_host.TryPublish(second, 2), Is.True);
            var third = Prepare(_warm, 4); Assert.That(_host.TryPublish(third, 3), Is.True);
            first.Dispose(); second.Dispose(); Visible(_warm.ThemeId); Assert.That(third.IsValid, Is.True);
            _host.Dispose(); _host.Dispose(); Visible(null); Assert.That(assets.IsValid, Is.True); Assert.That(_warmSource != null && _warmObject != null, Is.True);
            ThemeTestData.Error(_host.Prepare(null, null, 5), "ThemeDecorationHostClosed");
        }
        [TestCase("missing")]
        [TestCase("wrong-source")]
        public void MissingOrMismatchedSource_FailsWhileCurrentRemainsPublished(string change)
        {
            _host.Dispose();
            _host = new UnityThemeObjectDecorationHost(_anchor.transform, change == "missing" ? new[] { _variants[1] }
                : new[] { new UnityThemeObjectDecorationHost.Variant(_warm.ThemeId, _coolSource, _warmObject), _variants[1] }, new Shader[0]);
            var current = Prepare(_cool, 1); Assert.That(_host.TryPublish(current, 0), Is.True);
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 2), "MissingPreparedDecorationSlot"); Visible(_cool.ThemeId);
        }
        [TestCase("audio")]
        [TestCase("collider")]
        [TestCase("animator")]
        public void UnsafeInstanceComponent_IsRejectedBeforeActivation(string change)
        {
            if (change == "audio") { _warmObject.AddComponent<AudioSource>(); }
            if (change == "collider") { _child.AddComponent<BoxCollider>(); }
            if (change == "animator") { _warmObject.AddComponent<Animator>(); }
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 1), "UnsupportedThemeComponent"); Visible(null);
        }
        [TestCase("nodes")]
        [TestCase("depth")]
        public void InstanceBudgetExceeded_RejectsWithoutActivation(string change)
        {
            var parent = _warmObject.transform;
            int count = change == "nodes" ? ThemeV2Limits.PrefabObjects : ThemeV2Limits.PrefabDepth;
            for (int i = 0; i < count; i++) { var child = Make("test-node", parent); if (change == "depth") { parent = child.transform; } }
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 1), "ThemePrefabBudgetExceeded"); Visible(null);
        }
        [TestCase("child-added")]
        [TestCase("child-reparented")]
        [TestCase("child-active")]
        [TestCase("component")]
        [TestCase("source-destroyed")]
        [TestCase("source-component")]
        [TestCase("catalog")]
        [TestCase("active")]
        public void CandidateTamperAfterPreparation_PreventsSwapAndPreservesCurrent(string change)
        {
            var current = Prepare(_cool, 1); Assert.That(_host.TryPublish(current, 0), Is.True); var candidate = Prepare(_warm, 2);
            if (change == "child-added") { Make("new-child", _warmObject.transform); }
            if (change == "child-reparented") { _child.transform.SetParent(_anchor.transform, false); }
            if (change == "child-active") { _child.SetActive(false); }
            if (change == "component") { _warmObject.AddComponent<AudioSource>(); }
            if (change == "source-destroyed") { Object.DestroyImmediate(_warmSource); }
            if (change == "source-component") { _warmSource.AddComponent<AudioSource>(); }
            if (change == "catalog") { _warmCatalog.ClearValidation(); }
            if (change == "active") { _warmObject.SetActive(true); }
            Assert.That(candidate.IsValid, Is.False); Assert.That(_host.TryPublish(candidate, 1), Is.False);
            Assert.That(_coolObject.activeSelf, Is.True); Assert.That(current.IsPublished, Is.True);
        }
        [Test]
        public void DormantParticles_AreNotPlayedAndUnsafeSettingsBlockPublication()
        {
            var particles = _warmObject.AddComponent<ParticleSystem>(); var main = particles.main;
            main.loop = false; main.playOnAwake = false; main.stopAction = ParticleSystemStopAction.None; main.maxParticles = 1;
            _warmObject.GetComponent<ParticleSystemRenderer>().sharedMaterials = new Material[0];
            var candidate = Prepare(_warm, 1); Assert.That(candidate.IsValid, Is.True);
            Assert.That(particles.isPlaying, Is.False); Assert.That(particles.particleCount, Is.EqualTo(0));
            main.playOnAwake = true;
            Assert.That(candidate.IsValid, Is.False); Assert.That(_host.TryPublish(candidate, 0), Is.False); Visible(null);
        }
        [Test]
        public void OutgoingUnsafeComponent_PreventsSetActiveAndReportsSkippedCleanup()
        {
            var first = Prepare(_warm, 1); Assert.That(_host.TryPublish(first, 0), Is.True); var next = Prepare(_cool, 2);
            _warmObject.AddComponent<AudioSource>();
            Assert.That(_host.TryPublish(next, 1), Is.False); Visible(_warm.ThemeId);
            _host.Dispose(); Assert.That(_host.CleanupError.Code, Is.EqualTo("UnsafeDecorationCleanupSkipped"));
            Assert.That(_warmObject.activeSelf, Is.True); Assert.That(_warmSource != null, Is.True);
        }
        [Test]
        public void StaleBusyForeignAndWrongExpectedGeneration_DoNotChangeActiveState()
        {
            var candidate = Prepare(_warm, 1); ThemeTestData.Error(_host.Prepare(null, null, 2), "ThemeDecorationPreparationBusy");
            Assert.That(_host.TryPublish(candidate, 1), Is.False); Visible(null); Assert.That(_host.TryPublish(candidate, 0), Is.True);
            ThemeTestData.Error(_host.Prepare(_warm, Assets(_warm), 2), "ThemeDecorationSlotInUse");
            ThemeTestData.Error(_host.Prepare(null, null, 1), "StaleThemeDecorationCandidate");
            using (var other = new UnityThemeObjectDecorationHost(_anchor.transform, new UnityThemeObjectDecorationHost.Variant[0], new Shader[0]))
            {
                var foreign = Valid(other.Prepare(null, null, 1)); Assert.That(_host.TryPublish(foreign, 1), Is.False); foreign.Dispose();
            }
            Visible(_warm.ThemeId); var next = Prepare(_cool, 4); Assert.That(_host.TryPublish(next, 1), Is.True); Visible(_cool.ThemeId);
        }
        [TestCase("duplicate-theme")]
        [TestCase("duplicate-instance")]
        [TestCase("active")]
        [TestCase("parent")]
        [TestCase("source-alias")]
        public void InvalidConfiguration_ThrowsWithoutChangingAnyObject(string change)
        {
            _host.Dispose(); var variants = (UnityThemeObjectDecorationHost.Variant[])_variants.Clone();
            if (change == "duplicate-theme") { variants[1] = new UnityThemeObjectDecorationHost.Variant(_warm.ThemeId, _coolSource, _coolObject); }
            if (change == "duplicate-instance") { variants[1] = new UnityThemeObjectDecorationHost.Variant(_cool.ThemeId, _coolSource, _warmObject); }
            if (change == "active") { _warmObject.SetActive(true); }
            if (change == "parent") { _warmObject.transform.SetParent(null, false); }
            if (change == "source-alias") { variants[0] = new UnityThemeObjectDecorationHost.Variant(_warm.ThemeId, _warmObject, _warmObject); }
            Assert.Throws<ArgumentException>(() => new UnityThemeObjectDecorationHost(_anchor.transform, variants, new Shader[0]));
            Assert.That(_warmObject.activeSelf, Is.EqualTo(change == "active")); Assert.That(_coolObject.activeSelf, Is.False);
        }
        [Test]
        public void InitialGenerationAndDestroyedAnchor_RejectStaleOrMissingTargets()
        {
            _host.Dispose(); _host = new UnityThemeObjectDecorationHost(_anchor.transform, _variants, new Shader[0], 7);
            ThemeTestData.Error(_host.Prepare(null, null, 7), "StaleThemeDecorationCandidate");
            var candidate = Prepare(null, 8); Assert.That(_host.TryPublish(candidate, 0), Is.False); Assert.That(_host.TryPublish(candidate, 7), Is.True);
            Object.DestroyImmediate(_anchor); ThemeTestData.Error(_host.Prepare(null, null, 9), "MissingPreparedDecorationSlot");
        }
        [Test]
        public void UiDeclaration_IsDeferredExplicitlyAndDoesNotHideCurrentObject()
        {
            var current = Prepare(_warm, 1); Assert.That(_host.TryPublish(current, 0), Is.True);
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "ui-root"));
            var theme = Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            ThemeTestData.Error(_host.Prepare(theme, Assets(_warm), 2), "UnsupportedThemeDecorationRole"); Visible(_warm.ThemeId);
        }
    }
}
