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

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerGameplayPresentationTests
    {
        private sealed class Window : EditorWindow { }
        internal sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            internal int Reads;
            internal Action OnRead;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                Reads++; if (OnRead != null) { OnRead(); }
                return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("composition-test", Counter, 1000));
            }
        }
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Plays, Releases;
            internal Action OnRelease;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            { return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this)); }
            private sealed class Lease : IUnityPresentationFeedback
            {
                private readonly Audio _owner; private bool _closed;
                internal Lease(Audio owner) { _owner = owner; }
                public bool IsValid { get { return !_closed; } }
                public void Play() { _owner.Plays++; }
                public void Dispose() { if (_closed) { return; } _closed = true; _owner.Releases++; if (_owner.OnRelease != null) { _owner.OnRelease(); } }
            }
        }
        internal sealed class Fixture : IDisposable
        {
            internal readonly ProductDomainTestData Run = new ProductDomainTestData();
            internal readonly PlayerPresentationPreparer Preparer = new PlayerPresentationPreparer();
            internal readonly Clock Clock = new Clock();
            internal readonly VisualElement Root;
            internal readonly Transform Anchor;
            internal readonly GameObject ObjectSource, EffectSource;
            internal readonly GameObject[] Objects = new GameObject[2];
            internal readonly GameObject[][] Effects = { new GameObject[4], new GameObject[4] };
            internal readonly Camera Camera;
            private readonly Window _window;
            private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
            private readonly List<PlayerGameplayPresentation> _owners = new List<PlayerGameplayPresentation>();
            internal Fixture()
            {
                _window = ScriptableObject.CreateInstance<Window>();
                try
                {
                    _window.position = new Rect(100, 100, 360, 640); _window.ShowUtility(); Root = _window.rootVisualElement;
                    Root.style.width = 360; Root.style.height = 640;
                    var player = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml").CloneTree();
                    player.style.width = 360; player.style.height = 640; Root.Add(player);
                    Root.Add(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/Host.uxml").CloneTree());
                    Anchor = Make("test-anchor", true).transform; ObjectSource = Make("test-object-source"); EffectSource = Make("test-effect-source");
                    Camera = Make("test-camera", true).AddComponent<Camera>(); Camera.transform.position = new Vector3(0, 0, -10);
                    Camera.orthographic = true; Camera.orthographicSize = 1; Camera.pixelRect = new Rect(0, 0, 800, 400);
                    for (int theme = 0; theme < 2; theme++)
                    {
                        Objects[theme] = Make("test-object-" + theme, parent: Anchor);
                        for (int i = 0; i < 4; i++) { Effects[theme][i] = Make("test-effect-" + theme + "-" + i, parent: Anchor); }
                    }
                    Layout();
                }
                catch { Dispose(); throw; }
            }
            private GameObject Make(string name, bool active = false, Transform parent = null)
            { var obj = new GameObject(name); obj.SetActive(active); if (parent != null) { obj.transform.SetParent(parent, false); } _objects.Add(obj); return obj; }
            internal void Layout()
            {
                var method = Root.panel.GetType().GetMethod("ValidateLayout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null); method.Invoke(Root.panel, null);
            }
            internal PlayerThemeSource Source(int theme = 0, bool ui = true, bool objects = true, bool effects = true, string space = "anchor-local", bool media = false)
            {
                string id = theme == 0 ? "theme-0001" : "theme-0002"; string variant = theme == 0 ? "Warm" : "Cool";
                var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
                var values = new List<UnityEngine.Object>(); var keys = new List<string>(); var kinds = new List<ThemeRoleKind>();
                if (media)
                {
                    var originals = AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>("Assets/MorakMorak/Art/ThemeMedia/" + variant.ToLowerInvariant() + "-catalog.asset");
                    foreach (var entry in originals.CopyEntries())
                    {
                        bool sprite = entry.Kind == ThemeRoleKind.Sprite;
                        ThemeTestData.AddRoles(raw, ThemeTestData.Role(sprite ? "action-icon" : "action-sound", sprite ? "sprite" : "audio", entry.Key));
                        values.Add(entry.Asset); keys.Add(entry.Key); kinds.Add(entry.Kind);
                    }
                }
                if (ui)
                {
                    ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "ui-root"));
                    values.Add(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/Tests/EditMode/ThemeUiSlots/" + variant + ".uxml")); keys.Add("ui-root"); kinds.Add(ThemeRoleKind.UiTemplate);
                }
                if (objects)
                { ThemeTestData.AddRoles(raw, ThemeTestData.Role("scene-decoration", "object-prefab", "object-root")); values.Add(ObjectSource); keys.Add("object-root"); kinds.Add(ThemeRoleKind.ObjectPrefab); }
                if (effects)
                {
                    ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "effect-root"), ThemeTestData.Role("purchase-success-effect", "effect-prefab", "effect-root"));
                    values.Add(EffectSource); keys.Add("effect-root"); kinds.Add(ThemeRoleKind.EffectPrefab);
                }
                var definition = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
                var entries = new List<ThemeAssetCatalogSnapshot.Entry>(); var native = new List<ThemeAssetCatalogV2.Binding>(); string guid = new string('1', 32);
                for (int i = 0; i < values.Count; i++)
                {
                    string file = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    entries.Add(new ThemeAssetCatalogSnapshot.Entry(keys[i], kinds[i], new ThemeAssetCatalogSnapshot.Reference(guid, file, values[i].GetType().FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]));
                    native.Add(new ThemeAssetCatalogV2.Binding(guid, file, values[i]));
                }
                var descriptor = new ThemeAssetCatalogSnapshot(id, definition.Revision, entries,
                    effects ? new[] { new ThemeAssetCatalogSnapshot.Effect("effect-root", 1000, 4, space) } : new ThemeAssetCatalogSnapshot.Effect[0], "composition-" + id + "-" + space);
                var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}"); _objects.Add(catalog); _objects.Add(text);
                catalog.Configure(text, native.ToArray()); catalog.RecordEditorValidation(descriptor.Fingerprint);
                return new PlayerThemeSource(definition, new VersionedUnityThemeAssetResolver(null, new[] { catalog }, new Dictionary<string, ThemeAssetCatalogSnapshot> { { id, descriptor } }), descriptor);
            }
            internal PlayerPresentationBindings Bindings(int theme = 0, bool ui = true, bool objects = true, bool effects = true, string space = "anchor-local")
            {
                string id = theme == 0 ? "theme-0001" : "theme-0002"; string variant = theme == 0 ? "Warm" : "Cool";
                var slots = new List<PlayerPresentationBindings.EffectSlot>();
                if (effects)
                {
                    slots.Add(new PlayerPresentationBindings.EffectSlot(id, "effect-root", null, space, EffectSource, Anchor, Effects[theme][0], new Rect(-2, -1, 4, 2)));
                    for (int i = 1; i < 4; i++) { slots.Add(new PlayerPresentationBindings.EffectSlot(id, "effect-root", "automation-000" + i, space, EffectSource, Anchor, Effects[theme][i], new Rect(-2, -1, 4, 2))); }
                }
                return new PlayerPresentationBindings(objects ? Anchor : null,
                    ui ? new[] { new PlayerPresentationBindings.Ui(id, "tap-surface", "", "tap-slot", "tap-" + variant) } : new PlayerPresentationBindings.Ui[0],
                    objects ? new[] { new PlayerPresentationBindings.ObjectSlot(id, ObjectSource, Objects[theme]) } : new PlayerPresentationBindings.ObjectSlot[0], slots.ToArray(),
                    effects && space == "panel-local" ? new[] { new PlayerPresentationBindings.Panel(id, "effect-root", Camera, new Rect(0, 0, 1, 1)) } : new PlayerPresentationBindings.Panel[0]);
            }
            internal FeatureValidationResult<PlayerGameplayPresentation> Prepare(PlayerThemeSource source = null, PlayerPresentationBindings bindings = null, long generation = 1,
                IUnityPresentationFeedbackFactory audio = null, Func<bool> canContinue = null, ProductDomainTestData run = null, VisualElement root = null)
            {
                var product = run ?? Run;
                var result = PlayerGameplayPresentation.Prepare(Preparer, source ?? Source(), bindings ?? Bindings(), root ?? Root,
                    product.Product.Binding, product.Product, product.Product.Definition.Policy, generation, Clock, new Shader[0], audio, canContinue);
                if (result.IsValid) { _owners.Add(result.Value); } return result;
            }
            internal PlayerGameplayPresentation Publish(PlayerThemeSource source = null, PlayerPresentationBindings bindings = null, long generation = 1, ProductDomainTestData run = null)
            {
                var owner = GameplayModelTestData.Valid(Prepare(source, bindings, generation, run: run)); Assert.That(owner.TryPublish(), Is.True, owner.LastError == null ? "" : owner.LastError.Details);
                Layout(); Assert.That(owner.View.InputBlocked, Is.False); return owner;
            }
            public void Dispose()
            {
                foreach (var owner in _owners) { owner.Dispose(); } Preparer.Dispose();
                if (_window != null) { _window.Close(); }
                for (int i = _objects.Count - 1; i >= 0; i--) { if (_objects[i] != null) { UnityEngine.Object.DestroyImmediate(_objects[i]); } } _objects.Clear(); Run.Dispose();
            }
        }
        private static GameSessionResult Gesture(PlayerGameplayPresentation owner, string action = "tap")
        {
            owner.Controller.Down(1, 10, 10, action);
            return owner.Controller.Up(1, 10, 10, action, PlayerEffectPosition.Capture(new Vector2(100, 100), new Rect(0, 0, 400, 400), new Vector2(10, 10), new Rect(0, 0, 40, 40)));
        }
        [TestCase("full")]
        [TestCase("ui")]
        [TestCase("object")]
        [TestCase("effect")]
        [TestCase("none")]
        public void ConcreteAssembly_PreparesInactiveAndPublishesOnlyDeclaredParts(string parts)
        {
            using (var f = new Fixture())
            {
                bool ui = parts == "full" || parts == "ui", objects = parts == "full" || parts == "object", effects = parts == "full" || parts == "effect";
                var owner = GameplayModelTestData.Valid(f.Prepare(f.Source(ui: ui, objects: objects, effects: effects), f.Bindings(ui: ui, objects: objects, effects: effects)));
                Assert.That(owner.IsPublished, Is.False); Assert.That(f.Objects[0].activeSelf, Is.False); Assert.That(f.Effects[0][0].activeSelf, Is.False);
                Assert.That(Gesture(owner), Is.Null); Assert.That(owner.TryPublish(), Is.True); f.Layout();
                GameSessionTestData.Success(Gesture(owner)); Assert.That(f.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(f.Objects[0].activeSelf, Is.EqualTo(objects)); Assert.That(f.Effects[0][0].activeSelf, Is.EqualTo(effects));
                if (ui) { Assert.That(f.Root.Q<TemplateContainer>("tap-Warm").style.display.value, Is.EqualTo(DisplayStyle.Flex)); }
                owner.Dispose(); owner.Dispose(); Assert.That(f.Objects[0].activeSelf || f.Effects[0][0].activeSelf, Is.False);
                Assert.That(owner.Media.IsValid, Is.False); Assert.That(f.ObjectSource != null && f.EffectSource != null, Is.True);
            }
        }
        [TestCase("anchor-local")]
        [TestCase("panel-local")]
        public void RealNativeOutput_IsReturnedByFrameDeadlineWithNoAdditionalInput(string space)
        {
            using (var f = new Fixture())
            {
                var owner = f.Publish(f.Source(space: space), f.Bindings(space: space));
                GameSessionTestData.Success(Gesture(owner)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                f.Clock.Counter = 1000; owner.Controller.AdvancePresentation(); Assert.That(f.Effects[0][0].activeSelf, Is.False);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [Test]
        public void RealPurchase_RoutesToItsContentSlotAndPreservesExactGameResult()
        {
            using (var f = new Fixture())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(f.Run.TapAt(0)); }
                var owner = f.Publish(); GameSessionTestData.Success(Gesture(owner, "automation-0001"));
                Assert.That(f.Effects[0][1].activeSelf, Is.True); Assert.That(f.Effects[0][0].activeSelf, Is.False);
                Assert.That(f.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
            }
        }
        [Test]
        public void SameRootReservation_RejectsEvenAnIdleEffectOnlyOwnerUntilRetirementCompletes()
        {
            using (var f = new Fixture())
            {
                var source = f.Source(ui: false, objects: false); var bindings = f.Bindings(ui: false, objects: false);
                var first = f.Publish(source, bindings);
                ThemeTestData.Error(f.Prepare(source, bindings, 2), "PlayerPresentationRootInUse");
                Assert.That(first.IsPublished, Is.True); first.Dispose();
                var second = f.Publish(source, bindings, 2); first.Dispose();
                GameSessionTestData.Success(Gesture(second)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
            }
        }
        [Test]
        public void DifferentRoots_CannotClaimTheSameIdleNativePool()
        {
            using (var f = new Fixture())
            using (var other = new Fixture())
            {
                var source = f.Source(ui: false, objects: false); var bindings = f.Bindings(ui: false, objects: false);
                var first = f.Publish(source, bindings);
                ThemeTestData.Error(other.Prepare(source, bindings), "PlayerPresentationSlotInUse");
                GameSessionTestData.Success(Gesture(first)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                var restored = other.Publish(new PlayerThemeSource(null, null), new PlayerPresentationBindings(), 2); Assert.That(restored.IsPublished, Is.True);
            }
        }
        [Test]
        public void WarmCoolOffAndSameSlots_RebindWithoutOldCleanupOrDuplicateCommands()
        {
            using (var f = new Fixture())
            {
                var warm = f.Publish(); GameSessionTestData.Success(Gesture(warm)); warm.Dispose();
                Assert.That(f.Effects[0][0].activeSelf || f.Objects[0].activeSelf, Is.False);
                var cool = f.Publish(f.Source(1), f.Bindings(1), 2); warm.Dispose();
                GameSessionTestData.Success(Gesture(cool)); Assert.That(f.Effects[1][0].activeSelf && f.Objects[1].activeSelf, Is.True);
                cool.Dispose(); var off = f.Publish(new PlayerThemeSource(null, null), new PlayerPresentationBindings(), 3);
                cool.Dispose(); GameSessionTestData.Success(Gesture(off)); Assert.That(f.Objects[1].activeSelf || f.Effects[1][0].activeSelf, Is.False);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("3"));
            }
        }
        [Test]
        public void ReboundAuthoredPointerEvents_CommitOnceAndOldCleanupKeepsCurrentFeedback()
        {
            using (var f = new Fixture())
            {
                var old = f.Publish(); old.Dispose(); var current = f.Publish(f.Source(1), f.Bindings(1), 2); old.Dispose();
                var tap = f.Root.Q<VisualElement>("player-tap"); Vector2 point = tap.worldBound.center;
                try
                {
                    using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0 }))
                    { down.target = tap; f.Root.SendEvent(down); }
                }
                finally
                {
                    using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = point, button = 0 }))
                    { up.target = tap; f.Root.SendEvent(up); }
                }
                Assert.That(current.View.LastPointerOutcome, Is.EqualTo("InputPublished"));
                Assert.That(current.View.PointerDownCount, Is.EqualTo(1)); Assert.That(current.View.PointerUpCount, Is.EqualTo(1));
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1")); Assert.That(f.Effects[1][0].activeSelf, Is.True);
                Assert.That(current.TryPublish(), Is.False); Assert.That(current.IsPublished, Is.True);
                Assert.That(current.Controller.Up(0, point.x, point.y, "tap"), Is.Null);
            }
        }
        [TestCase("game")]
        [TestCase("document")]
        public void ProductOrAuthoredRootReplacement_RetiresOldCallbacksAndAllowsOneNewCommand(string change)
        {
            using (var f = new Fixture())
            using (var next = new ProductDomainTestData())
            {
                var first = f.Publish(); first.Dispose();
                if (change == "document")
                {
                    f.Root.Clear(); var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml").CloneTree();
                    tree.style.width = 360; tree.style.height = 640; f.Root.Add(tree); f.Layout();
                }
                var current = f.Publish(new PlayerThemeSource(null, null), new PlayerPresentationBindings(), 2, change == "game" ? next : f.Run);
                Assert.That(Gesture(first), Is.Null); GameSessionTestData.Success(Gesture(current));
                var run = change == "game" ? next : f.Run; Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [TestCase("before")]
        [TestCase("after-assets")]
        [TestCase("publication")]
        public void Cancellation_ClosesPendingResourcesAndAllowsExplicitFreshRetry(string when)
        {
            using (var f = new Fixture())
            {
                bool current = true; int reads = 0;
                Func<bool> canContinue = () => when != "before" && (when != "after-assets" || ++reads < 2) && current;
                var result = f.Prepare(canContinue: canContinue);
                if (when == "publication")
                { var pending = GameplayModelTestData.Valid(result); current = false; Assert.That(pending.TryPublish(), Is.False); Assert.That(pending.IsClosed, Is.True); Assert.That(pending.Media.IsValid, Is.False); }
                else { Assert.That(result.IsValid, Is.False); }
                Assert.That(f.Objects[0].activeSelf || f.Effects[0][0].activeSelf, Is.False);
                var retry = f.Publish(generation: 2); GameSessionTestData.Success(Gesture(retry));
            }
        }
        [TestCase("prepare")]
        [TestCase("publish")]
        public void MalformedOrTamperedCandidate_IsNeverPartiallyPublished(string phase)
        {
            using (var f = new Fixture())
            {
                if (phase == "prepare")
                { var result = f.Prepare(bindings: new PlayerPresentationBindings()); Assert.That(result.IsValid, Is.False); }
                else
                {
                    var owner = GameplayModelTestData.Valid(f.Prepare()); f.Objects[0].SetActive(true);
                    Assert.That(owner.TryPublish(), Is.False); Assert.That(owner.IsClosed, Is.True);
                    Assert.That(f.Root.Q<TemplateContainer>("tap-Warm").style.display.value, Is.EqualTo(DisplayStyle.None));
                    Assert.That(owner.Media.IsValid, Is.False); f.Objects[0].SetActive(false);
                }
                var retry = f.Publish(generation: 2); Assert.That(retry.IsPublished, Is.True);
            }
        }
        [TestCase("warm")]
        [TestCase("cool")]
        [TestCase("off")]
        public void ExistingV1MediaAndOff_WorkWithoutDecorativeAnchorAndAudioWaitsForPublication(string selection)
        {
            using (var f = new Fixture())
            {
                const string root = "Assets/MorakMorak/Art/ThemeMedia/";
                var source = GameplayModelTestData.Valid(PlayerThemeMediaLoader.ResolveSource(f.Run.Product,
                    AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/" + selection + ".json"),
                    new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0001.json"), AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0002.json") },
                    new[] { AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "warm-catalog.asset"), AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "cool-catalog.asset") }));
                var audio = new Audio(); var owner = GameplayModelTestData.Valid(f.Prepare(source, new PlayerPresentationBindings(), audio: audio));
                Assert.That(owner.Media.PublishedSuccess("tap", f.Run.Current.Gameplay.State.Stamp), Is.False);
                Assert.That(owner.TryPublish(), Is.True); f.Layout(); GameSessionTestData.Success(Gesture(owner));
                Assert.That(audio.Plays, Is.EqualTo(selection == "off" ? 0 : 1)); owner.Dispose(); Assert.That(audio.Releases, Is.EqualTo(audio.Plays));
                Assert.That(f.Root.Q<Image>("player-action-icon").sprite, Is.Null);
            }
        }
        [Test]
        public void CleanupCallbacks_CannotAcquireTheRootUntilOldOwnersHaveFinished()
        {
            using (var f = new Fixture())
            {
                const string root = "Assets/MorakMorak/Art/ThemeMedia/";
                var source = GameplayModelTestData.Valid(PlayerThemeMediaLoader.ResolveSource(f.Run.Product,
                    AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/warm.json"),
                    new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0001.json") },
                    new[] { AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "warm-catalog.asset") }));
                var audio = new Audio(); var owner = GameplayModelTestData.Valid(f.Prepare(source, new PlayerPresentationBindings(), audio: audio));
                Assert.That(owner.TryPublish(), Is.True); f.Layout(); GameSessionTestData.Success(Gesture(owner));
                audio.OnRelease = () =>
                {
                    owner.Dispose(); Assert.That(Gesture(owner), Is.Null);
                    ThemeTestData.Error(f.Prepare(new PlayerThemeSource(null, null), new PlayerPresentationBindings(), 2), "PlayerPresentationRootInUse");
                };
                owner.Dispose(); Assert.That(audio.Releases, Is.EqualTo(1));
                var next = f.Publish(new PlayerThemeSource(null, null), new PlayerPresentationBindings(), 2); Assert.That(next.IsPublished, Is.True);
            }
        }
        [Test]
        public void BootstrapDetach_UsesConcreteOwnerBeforeBorrowedMediaAndLeavesNoNativeOutput()
        {
            using (var f = new Fixture())
            {
                var owner = f.Publish(); GameSessionTestData.Success(Gesture(owner));
                var obj = new GameObject("test-presentation-host");
                try
                {
                    var host = obj.AddComponent<PlayerGameplayHost>(); var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    foreach (var item in new Dictionary<string, object> { { "_presentation", owner }, { "_controller", owner.Controller }, { "_view", owner.View }, { "_media", owner.Media } })
                    { var field = typeof(PlayerGameplayHost).GetField(item.Key, flags); Assert.That(field, Is.Not.Null); field.SetValue(host, item.Value); }
                    var disable = typeof(PlayerGameplayHost).GetMethod("OnDisable", flags); Assert.That(disable, Is.Not.Null); disable.Invoke(host, null); disable.Invoke(host, null);
                    Assert.That(owner.IsClosed, Is.True); Assert.That(owner.Media.IsValid, Is.False);
                    Assert.That(f.Objects[0].activeSelf || f.Effects[0][0].activeSelf, Is.False); Assert.That(owner.CleanupError, Is.Null);
                    var next = f.Publish(generation: 2); GameSessionTestData.Success(Gesture(next)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                }
                finally { UnityEngine.Object.DestroyImmediate(obj); }
            }
        }
    }
}
