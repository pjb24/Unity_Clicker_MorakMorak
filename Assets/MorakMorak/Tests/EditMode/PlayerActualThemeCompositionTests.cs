using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Editor;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerActualThemeCompositionTests
    {
        private const string Supply = "Assets/MorakMorak/Art/ThemeMediaV2/";
        private const string Native = "Assets/MorakMorak/Art/ThemePresentation/";
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Plays, Releases; internal AudioClip Clip;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            { Clip = clip; return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this)); }
            private sealed class Lease : IUnityPresentationFeedback
            {
                private readonly Audio _owner; private bool _closed;
                internal Lease(Audio owner) { _owner = owner; }
                public bool IsValid { get { return !_closed; } }
                public void Play() { _owner.Plays++; }
                public void Dispose() { if (!_closed) { _closed = true; _owner.Releases++; } }
            }
        }
        private sealed class Fixture : IDisposable
        {
            internal readonly PlayerGameplayPresentationTests.Fixture Base = new PlayerGameplayPresentationTests.Fixture();
            internal readonly Audio Audio = new Audio();
            internal readonly GameObject[] Sources = new GameObject[2], EffectsSources = new GameObject[2], Objects = new GameObject[2];
            internal readonly GameObject[][] Effects = { new GameObject[4], new GameObject[4] };
            internal readonly Transform DecorationAnchor, EffectAnchor;
            private readonly Shader[] _shaders;
            private readonly List<Object> _owned = new List<Object>();
            internal Fixture()
            {
                try
                {
                    _shaders = PrototypeThemeSupplyAuthoring.HostShaders();
                    DecorationAnchor = Anchor("test-actual-decoration-anchor"); EffectAnchor = Anchor("test-actual-effect-anchor");
                    for (int theme = 0; theme < 2; theme++)
                    {
                        string variant = theme == 0 ? "Warm" : "Cool";
                        Sources[theme] = Required<GameObject>(Native + variant + "Decoration.prefab");
                        EffectsSources[theme] = Required<GameObject>(Native + variant + "SuccessEffect.prefab");
                        Objects[theme] = Copy(Sources[theme], DecorationAnchor); Objects[theme].transform.localPosition = new Vector3(-0.75f, 0, 0);
                        for (int i = 0; i < 4; i++) { Effects[theme][i] = Copy(EffectsSources[theme], EffectAnchor); }
                    }
                }
                catch { Dispose(); throw; }
            }
            private Transform Anchor(string name)
            { var obj = new GameObject(name); _owned.Add(obj); obj.transform.SetParent(Base.Anchor, false); return obj.transform; }
            private GameObject Copy(GameObject source, Transform parent)
            {
                // Test-only clones stand in for authored Scene slots. Product runtime does not instantiate.
                var obj = Object.Instantiate(source); _owned.Add(obj); obj.transform.SetParent(parent, false);
                Assert.That(obj.activeSelf, Is.False); return obj;
            }
            internal PlayerThemeSource Source(string selection)
            {
                return GameplayModelTestData.Valid(PlayerThemeMediaLoader.ResolveSource(Base.Run.Product,
                    Required<TextAsset>("Assets/MorakMorak/Authoring/Selections/" + selection.ToLowerInvariant() + ".json"),
                    new[] { Required<TextAsset>(Supply + "theme-0001.json"), Required<TextAsset>(Supply + "theme-0002.json") }, new ThemeAssetCatalog[0],
                    new[] { Required<ThemeAssetCatalogV2>(Supply + "warm-catalog-v2.asset"), Required<ThemeAssetCatalogV2>(Supply + "cool-catalog-v2.asset") }, _shaders));
            }
            internal PlayerPresentationBindings Bindings(string selection)
            {
                if (selection == "Off") { return new PlayerPresentationBindings(); }
                var ui = new List<PlayerPresentationBindings.Ui>(); var objects = new List<PlayerPresentationBindings.ObjectSlot>(); var effects = new List<PlayerPresentationBindings.EffectSlot>();
                for (int theme = 0; theme < 2; theme++)
                {
                    string id = theme == 0 ? "theme-0001" : "theme-0002", variant = theme == 0 ? "warm" : "cool";
                    ui.Add(new PlayerPresentationBindings.Ui(id, "tap-surface", "", "theme-tap-slot", "theme-tap-" + variant));
                    objects.Add(new PlayerPresentationBindings.ObjectSlot(id, Sources[theme], Objects[theme]));
                    for (int i = 0; i < 4; i++)
                    { effects.Add(new PlayerPresentationBindings.EffectSlot(id, "success-effect", i == 0 ? null : "automation-000" + i, "anchor-local",
                        EffectsSources[theme], EffectAnchor, Effects[theme][i], new Rect(-1, -0.5f, 2, 1))); }
                }
                return new PlayerPresentationBindings(DecorationAnchor, ui.ToArray(), objects.ToArray(), effects.ToArray(), new PlayerPresentationBindings.Panel[0]);
            }
            internal FeatureValidationResult<PlayerGameplayPresentation> Prepare(string selection, long generation = 1, PlayerPresentationBindings bindings = null, Func<bool> canContinue = null)
            {
                // Use the same actual assembly as the Host, with the fixture clock and borrowed audio port only.
                // Keep the actual shader whitelist when calling the assembly; this fixture owns successful results.
                var result = PlayerGameplayPresentation.Prepare(Base.Preparer, Source(selection), bindings ?? Bindings(selection), Base.Root,
                    Base.Run.Product.Binding, Base.Run.Product, Base.Run.Product.Definition.Policy, generation, Base.Clock, _shaders, Audio, canContinue);
                if (result.IsValid) { _owners.Add(result.Value); } return result;
            }
            private readonly List<PlayerGameplayPresentation> _owners = new List<PlayerGameplayPresentation>();
            internal PlayerGameplayPresentation Publish(string selection, long generation = 1)
            {
                var owner = GameplayModelTestData.Valid(Prepare(selection, generation)); Assert.That(owner.TryPublish(), Is.True);
                Base.Layout(); Assert.That(owner.View.InputBlocked, Is.False); return owner;
            }
            internal void Hidden()
            {
                foreach (var obj in Objects) { Assert.That(obj.activeSelf, Is.False); }
                foreach (var pool in Effects) { foreach (var obj in pool) { Assert.That(obj.activeSelf, Is.False); Assert.That(obj.GetComponent<ParticleSystem>().particleCount, Is.Zero); } }
                foreach (string variant in new[] { "warm", "cool" }) { Assert.That(Base.Root.Q<TemplateContainer>("theme-tap-" + variant).resolvedStyle.display, Is.EqualTo(DisplayStyle.None)); }
            }
            public void Dispose()
            {
                foreach (var owner in _owners) { owner.Dispose(); }
                Base.Dispose();
                for (int i = _owned.Count - 1; i >= 0; i--) { if (_owned[i] != null) { Object.DestroyImmediate(_owned[i]); } }
            }
        }
        private static T Required<T>(string path) where T : Object
        { var value = AssetDatabase.LoadAssetAtPath<T>(path); Assert.That(value != null, Is.True, path); return value; }
        private static GameSessionResult Gesture(PlayerGameplayPresentation owner, string action = "tap")
        {
            owner.Controller.Down(1, 10, 10, action);
            return owner.Controller.Up(1, 10, 10, action, PlayerEffectPosition.Capture(new Vector2(100, 100), new Rect(0, 0, 400, 400), new Vector2(10, 10), new Rect(0, 0, 40, 40)));
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        [TestCase("Off")]
        public void SealedProductionSupply_PreparesInactivePublishesOneTapAndReturnsRealEffects(string selection)
        {
            using (var f = new Fixture())
            {
                f.Hidden(); var owner = GameplayModelTestData.Valid(f.Prepare(selection)); Assert.That(owner.IsPublished, Is.False);
                Assert.That(Gesture(owner), Is.Null); f.Hidden(); Assert.That(f.Audio.Plays, Is.Zero);
                Assert.That(owner.TryPublish(), Is.True); f.Base.Layout();
                var result = Gesture(owner); GameSessionTestData.Success(result); Assert.That(result.InputPublished, Is.True);
                Assert.That(owner.Controller.Up(1, 10, 10, "tap"), Is.Null); Assert.That(f.Base.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(f.Base.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                Assert.That(f.Audio.Plays, Is.EqualTo(selection == "Off" ? 0 : 1));
                if (selection != "Off")
                {
                    int theme = selection == "Warm" ? 0 : 1; string variant = selection.ToLowerInvariant();
                    Assert.That(f.Objects[theme].activeSelf && f.Effects[theme][0].activeSelf, Is.True);
                    Assert.That(f.Objects[1 - theme].activeSelf, Is.False);
                    Assert.That(f.Base.Root.Q<TemplateContainer>("theme-tap-" + variant).style.display.value, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(f.Base.Root.Q<Image>("player-action-icon").sprite, Is.SameAs(owner.Media.Icon)); Assert.That(f.Audio.Clip != null, Is.True);
                    var particles = f.Effects[theme][0].GetComponent<ParticleSystem>(); particles.Emit(2); Assert.That(particles.particleCount, Is.GreaterThan(0));
                    f.Base.Clock.Counter = 700; owner.Controller.AdvancePresentation();
                    Assert.That(f.Effects[theme][0].activeSelf, Is.False); Assert.That(particles.particleCount, Is.Zero);
                    Assert.That(f.Objects[theme].activeSelf, Is.True);
                }
                else { Assert.That(owner.Media.Icon, Is.Null); f.Hidden(); }
                owner.Dispose(); f.Base.Layout(); f.Hidden(); Assert.That(owner.Media.IsValid, Is.False);
                Assert.That(owner.CleanupError, Is.Null); Assert.That(f.Audio.Releases, Is.EqualTo(f.Audio.Plays));
            }
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ActualPurchase_RejectsInsufficientBalanceThenRoutesExactlyOneOwnedUnitToItsContentEffect(string selection)
        {
            using (var f = new Fixture())
            {
                var owner = f.Publish(selection); var rejected = Gesture(owner, "automation-0001"); Assert.That(rejected.InputPublished, Is.False); foreach (var pool in f.Effects) { foreach (var effect in pool) { Assert.That(effect.activeSelf, Is.False); } }
                // Keep one command-sequence issuer after the controller has already submitted the rejected purchase.
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(Gesture(owner)); owner.Controller.Cancel(); }
                Assert.That(f.Base.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("10"));
                int audioBeforePurchase = f.Audio.Plays;
                var bought = Gesture(owner, "automation-0001"); GameSessionTestData.Success(bought); Assert.That(bought.InputPublished, Is.True);
                Assert.That(f.Base.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                foreach (var row in f.Base.Run.Current.Gameplay.State.Automations) { if (row.ContentId == "automation-0001") { Assert.That(row.Owned.ToString(), Is.EqualTo("1")); } }
                int theme = selection == "Warm" ? 0 : 1;
                Assert.That(f.Effects[theme][1].activeSelf, Is.True); Assert.That(f.Effects[theme][0].activeSelf, Is.False);
                Assert.That(f.Audio.Plays, Is.EqualTo(audioBeforePurchase), "Purchase must not add tap-only audio feedback.");
                Assert.That(owner.Controller.Up(1, 10, 10, "automation-0001"), Is.Null);
                Assert.That(Gesture(owner, "automation-0001").InputPublished, Is.False);
                f.Base.Clock.Counter = 700; owner.Controller.AdvancePresentation(); Assert.That(f.Effects[theme][1].activeSelf, Is.False);
            }
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ActualSupply_MissingSlotsAndCancelledPublicationReleaseEverythingBeforeFreshAcquisition(string selection)
        {
            using (var f = new Fixture())
            {
                ThemeTestData.Error(f.Prepare(selection, bindings: new PlayerPresentationBindings()), "MissingPreparedDecorationSlot");
                bool current = true; var cancelled = GameplayModelTestData.Valid(f.Prepare(selection, 2, canContinue: () => current));
                current = false; Assert.That(cancelled.TryPublish(), Is.False); Assert.That(cancelled.IsClosed, Is.True);
                Assert.That(cancelled.Media.IsValid, Is.False); f.Base.Layout(); f.Hidden(); Assert.That(f.Audio.Plays, Is.Zero);
                var fresh = f.Publish(selection, 3); GameSessionTestData.Success(Gesture(fresh)); cancelled.Dispose();
                int theme = selection == "Warm" ? 0 : 1; Assert.That(fresh.IsPublished && f.Effects[theme][0].activeSelf && f.Objects[theme].activeSelf, Is.True);
                Assert.That(f.Base.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [Test]
        public void ProductionWarmCoolWarmOff_ReusesAuthoredSlotsAndOriginalsWithoutLateCommands()
        {
            using (var f = new Fixture())
            {
                var old = new List<PlayerGameplayPresentation>(); var material = f.Sources[0].GetComponent<SpriteRenderer>().sharedMaterial;
                var sprite = f.Sources[0].GetComponent<SpriteRenderer>().sprite; var node = f.Base.Root.Q<TemplateContainer>("theme-tap-warm"); var parent = node.parent;
                int count = 0;
                foreach (string selection in new[] { "Warm", "Cool", "Warm", "Off" })
                {
                    var owner = f.Publish(selection, ++count); foreach (var retired in old) { retired.Dispose(); Assert.That(Gesture(retired), Is.Null); }
                    GameSessionTestData.Success(Gesture(owner)); Assert.That(f.Base.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo(count.ToString()));
                    Assert.That(node.parent, Is.SameAs(parent)); Assert.That(f.Base.Root.Q<TemplateContainer>("theme-tap-warm"), Is.SameAs(node));
                    Assert.That(f.Sources[0].GetComponent<SpriteRenderer>().sharedMaterial, Is.SameAs(material)); Assert.That(f.Sources[0].GetComponent<SpriteRenderer>().sprite, Is.SameAs(sprite));
                    Assert.That(f.Sources[0].activeSelf || f.EffectsSources[0].activeSelf || f.Sources[1].activeSelf || f.EffectsSources[1].activeSelf, Is.False);
                    owner.Dispose(); f.Base.Layout(); f.Hidden(); old.Add(owner);
                }
                Assert.That(material != null && sprite != null, Is.True); Assert.That(f.Audio.Plays, Is.EqualTo(3)); Assert.That(f.Audio.Releases, Is.EqualTo(3));
            }
        }
    }
}
