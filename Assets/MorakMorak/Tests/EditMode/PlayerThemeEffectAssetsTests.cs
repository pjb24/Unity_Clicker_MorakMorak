using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerThemeEffectAssetsTests
    {
        private const string Root = "Assets/MorakMorak/Art/ThemePresentation/";
        private const string ShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader";
        private sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            { return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("product-effect-test", Counter, 1000)); }
        }
        private static GameObject Source(string theme)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + theme + "SuccessEffect.prefab");
            Assert.That(source != null, Is.True, "Import the authored effect Prefab before running this suite."); return source;
        }
        private static Shader EffectShader()
        { var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath); Assert.That(shader != null, Is.True); return shader; }
        [TestCase("Warm", "warm-star")]
        [TestCase("Cool", "cool-medal")]
        public void ActualEffectPrefab_HasFiniteSafeBurstAndExplicitTransparentMaterial(string theme, string image)
        {
            var source = Source(theme); var shader = EffectShader();
            Assert.That(PrefabUtility.GetPrefabAssetType(source), Is.EqualTo(PrefabAssetType.Regular));
            Assert.That(source.activeSelf, Is.False); Assert.That(source.transform.childCount, Is.EqualTo(0)); Assert.That(source.transform.parent, Is.Null);
            Assert.That(source.GetComponents<Component>().Length, Is.EqualTo(3));
            Assert.That(source.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
            Assert.That(source.transform.localPosition, Is.EqualTo(Vector3.zero)); Assert.That(source.transform.localScale, Is.EqualTo(Vector3.one));
            var particles = source.GetComponent<ParticleSystem>(); var renderer = source.GetComponent<ParticleSystemRenderer>();
            Assert.That(particles, Is.Not.Null); Assert.That(renderer, Is.Not.Null);
            var main = particles.main; Assert.That(main.loop || main.playOnAwake, Is.False); Assert.That(main.stopAction, Is.EqualTo(ParticleSystemStopAction.None));
            Assert.That(main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Local)); Assert.That(main.maxParticles, Is.EqualTo(16));
            Assert.That(main.duration, Is.EqualTo(0.1f)); Assert.That(main.startLifetime.mode, Is.EqualTo(ParticleSystemCurveMode.Constant));
            Assert.That(main.startLifetime.constant, Is.EqualTo(0.5f)); Assert.That(main.startDelay.constant, Is.EqualTo(0));
            Assert.That(main.duration + main.startLifetime.constant, Is.LessThan(0.7f));
            Assert.That(particles.collision.enabled || particles.trigger.enabled, Is.False); Assert.That(particles.subEmitters.subEmittersCount, Is.EqualTo(0));
            Assert.That(particles.isPlaying, Is.False); Assert.That(particles.particleCount, Is.EqualTo(0));
            var emission = particles.emission; Assert.That(emission.enabled, Is.True); Assert.That(emission.burstCount, Is.EqualTo(1));
            Assert.That(emission.rateOverTime.constant, Is.EqualTo(0)); Assert.That(emission.rateOverDistance.constant, Is.EqualTo(0));
            var burst = emission.GetBurst(0); Assert.That(burst.time, Is.EqualTo(0)); Assert.That(burst.count.constant, Is.EqualTo(6));
            Assert.That(burst.cycleCount, Is.EqualTo(1)); Assert.That(burst.probability, Is.EqualTo(1));
            var shape = particles.shape; Assert.That(shape.enabled, Is.True); Assert.That(shape.shapeType, Is.EqualTo(ParticleSystemShapeType.Circle));
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + theme + "SuccessEffect.mat");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MorakMorak/Art/ThemeMedia/" + image + ".png");
            Assert.That(material != null && texture != null, Is.True); Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(renderer.sharedMaterial, Is.SameAs(material)); Assert.That(material.shader, Is.SameAs(shader));
            Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(texture)); Assert.That(material.renderQueue, Is.EqualTo(3000));
            Assert.That(material.GetFloat("_ZWrite"), Is.EqualTo(0)); Assert.That(material.GetFloat("_SrcBlend"), Is.EqualTo(5));
            Assert.That(material.GetFloat("_DstBlend"), Is.EqualTo(10)); Assert.That(material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), Is.True);
            Assert.That(renderer.sortingOrder, Is.EqualTo(10)); Assert.That(renderer.renderMode, Is.EqualTo(ParticleSystemRenderMode.Billboard));
            var streams = new List<ParticleSystemVertexStream>(); renderer.GetActiveVertexStreams(streams);
            Assert.That(streams, Is.EqualTo(new[] { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV }));
            Assert.That(ThemePrefabRules.Check(source, new[] { shader }), Is.Null);
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ActualBurst_DeterministicSimulationEmitsSixThenNaturallyExpiresWithoutLooping(string theme)
        {
            var source = Source(theme); var instance = Object.Instantiate(source);
            try
            {
                instance.SetActive(true); var particles = instance.GetComponent<ParticleSystem>();
                particles.Simulate(0.02f, true, true, false); Assert.That(particles.particleCount, Is.EqualTo(6));
                particles.Simulate(0.58f, true, false, false); Assert.That(particles.particleCount, Is.EqualTo(0));
                particles.Simulate(1, true, false, false); Assert.That(particles.particleCount, Is.EqualTo(0));
                Assert.That(source.activeSelf, Is.False); Assert.That(source.GetComponent<ParticleSystem>().particleCount, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(instance); }
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ActualFourSlotPool_SharedBudgetDeadlineStopClearReuseAndStaleLeasePreserveOriginal(string theme)
        {
            var owned = new List<Object>(); PreparedUnityThemeAssets assets = null;
            try
            {
                var source = Source(theme); var shader = EffectShader(); var material = source.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                var texture = material.GetTexture("_BaseMap"); var sourceMain = source.GetComponent<ParticleSystem>().main;
                var anchor = new GameObject("test-product-effect-anchor"); owned.Add(anchor);
                var instances = new GameObject[4]; var slots = new UnityAnchorThemeEffectOutput.Slot[4];
                var original = new Vector3(0.2f, 0.3f, 0);
                for (int i = 0; i < instances.Length; i++)
                {
                    var instance = Object.Instantiate(source); owned.Add(instance); instance.transform.SetParent(anchor.transform, false); instance.transform.localPosition = original;
                    instances[i] = instance; Assert.That(instance.activeSelf, Is.False);
                    slots[i] = new UnityAnchorThemeEffectOutput.Slot("success-effect", i == 0 ? null : "automation-000" + i,
                        source, anchor.transform, instance, new Rect(-1, -0.5f, 2, 1));
                }
                var raw = ThemeTestData.Definition(theme == "Warm" ? "theme-0001" : "theme-0002"); raw["themeSchema"] = 2;
                ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "success-effect"), ThemeTestData.Role("purchase-success-effect", "effect-prefab", "success-effect"));
                var definition = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
                var settings = new ThemeAssetCatalogSnapshot.Effect("success-effect", 700, 4, "anchor-local");
                // Real Prefab and material; isolated descriptor, production catalog integration follows in15-5.
                var descriptor = new ThemeAssetCatalogSnapshot(definition.ThemeId, definition.Revision,
                    new[] { new ThemeAssetCatalogSnapshot.Entry("success-effect", ThemeRoleKind.EffectPrefab,
                        new ThemeAssetCatalogSnapshot.Reference(new string('1', 32), "1", typeof(GameObject).FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]) },
                    new[] { settings }, "product-effect-" + theme);
                var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}"); owned.Add(catalog); owned.Add(text);
                catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(new string('1', 32), "1", source) }); catalog.RecordEditorValidation(descriptor.Fingerprint);
                var resolver = new VersionedUnityThemeAssetResolver(null, new[] { catalog },
                    new Dictionary<string, ThemeAssetCatalogSnapshot> { { definition.ThemeId, descriptor } }, new[] { shader });
                assets = (PreparedUnityThemeAssets)GameplayModelTestData.Valid(resolver.Prepare(definition));
                var data = new GameplayModelTestData(); var clock = new Clock();
                using (var output = new UnityAnchorThemeEffectOutput(definition, assets, data.Stamp, 7, slots, new[] { shader }))
                using (var coordinator = new ThemeEffectCoordinator(data.Stamp, 7,
                    new Dictionary<string, ThemeAssetCatalogSnapshot.Effect> { { "tap-success-effect", settings }, { "purchase-success-effect", settings } }, clock, output))
                {
                    var leases = new List<IThemeEffectLease>();
                    for (int i = 0; i < instances.Length; i++)
                    {
                        leases.Add(GameplayModelTestData.Valid(coordinator.TryPlay(Request(data, i + 1, i))));
                        Assert.That(instances[i].activeSelf, Is.True); var particles = instances[i].GetComponent<ParticleSystem>();
                        particles.Emit(2); Assert.That(particles.particleCount, Is.GreaterThan(0));
                    }
                    ThemeTestData.Error(coordinator.TryPlay(Request(data, 5, 0)), "PresentationEffectCapacityExceeded");
                    clock.Counter = 699; coordinator.Advance(); foreach (var lease in leases) { Assert.That(lease.IsActive, Is.True); }
                    clock.Counter = 700; coordinator.Advance();
                    foreach (var instance in instances)
                    {
                        var particles = instance.GetComponent<ParticleSystem>(); Assert.That(instance.activeSelf, Is.False);
                        Assert.That(particles.isPlaying, Is.False); Assert.That(particles.particleCount, Is.EqualTo(0));
                        Assert.That(instance.transform.parent, Is.SameAs(anchor.transform)); Assert.That(instance.transform.localPosition, Is.EqualTo(original));
                    }
                    var fresh = GameplayModelTestData.Valid(coordinator.TryPlay(Request(data, 6, 0)));
                    foreach (var lease in leases) { lease.Cancel(); lease.Dispose(); }
                    Assert.That(fresh.IsActive && instances[0].activeSelf, Is.True); coordinator.CancelAll();
                    Assert.That(fresh.IsActive, Is.False); Assert.That(instances[0].activeSelf, Is.False);
                }
                Assert.That(source.activeSelf, Is.False); Assert.That(source.GetComponent<ParticleSystem>().isPlaying, Is.False);
                Assert.That(source.GetComponent<ParticleSystem>().particleCount, Is.EqualTo(0)); Assert.That(sourceMain.startLifetime.constant, Is.EqualTo(0.5f));
                Assert.That(source.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.SameAs(material));
                Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(texture)); Assert.That(material.shader, Is.SameAs(shader));
            }
            finally
            {
                if (assets != null) { assets.Dispose(); }
                for (int i = owned.Count - 1; i >= 0; i--) { if (owned[i] != null) { Object.DestroyImmediate(owned[i]); } }
            }
        }
        private static ThemeEffectRequest Request(GameplayModelTestData data, long revision, int index)
        { return new ThemeEffectRequest(data.At(revision), 7, revision, index == 0 ? "tap" : "purchase", index == 0 ? null : "automation-000" + index,
            ExactValue.One, ExactValue.Create(1, 4), ExactValue.Create(1, 2)); }
    }
}