using System;
using System.Reflection;
using System.Text.RegularExpressions;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerGameplayHostBindingTests
    {
        internal sealed class HostRig : IDisposable
        {
            private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            private readonly GameObject _object;
            private readonly PlayerGameplayPresentationTests.Fixture _fixture;
            private readonly TextAsset _invalid = new TextAsset("{invalid-json");
            private readonly VisualTreeAsset _asset;
            private readonly MethodInfo _advance;
            internal readonly PlayerGameplayHost Host;
            internal PlayerGameplayPresentation Owner { get { return (PlayerGameplayPresentation)Field("_presentation").GetValue(Host); } }
            internal HostRig(PlayerGameplayPresentationTests.Fixture fixture)
            {
                _fixture = fixture; _object = new GameObject("test-binding-host"); Host = _object.AddComponent<PlayerGameplayHost>();
                _asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
                _advance = typeof(PlayerGameplayHost).GetMethod("AdvanceBinding", Flags); Assert.That(_advance, Is.Not.Null);
                Off();
            }
            private static FieldInfo Field(string name)
            { var field = typeof(PlayerGameplayHost).GetField(name, Flags); Assert.That(field, Is.Not.Null, name); return field; }
            private void Set(string name, object value) { Field(name).SetValue(Host, value); }
            internal void Off()
            { Set("_themeSelection", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/off.json")); }
            internal void FailAt(string stage)
            {
                if (stage == "selection") { Set("_themeSelection", _invalid); return; }
                const string root = "Assets/MorakMorak/Art/ThemeMedia/";
                Set("_themeSelection", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/warm.json"));
                Set("_themeDefinitions", new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0001.json") });
                Set("_themeCatalogs", new[] { AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "warm-catalog.asset") });
                // Declared audio with no dedicated output fails after typed assets have been prepared.
            }
            internal void Frame(ProductDomainTestData run = null, VisualElement root = null,
                Func<PrototypeProductComposition, VisualElement, bool> current = null)
            {
                var product = (run ?? _fixture.Run).Product; var tree = root ?? _fixture.Root;
                var check = current ?? ((candidate, actualRoot) => ReferenceEquals(candidate, product) && ReferenceEquals(actualRoot, tree) && tree.panel != null);
                // The real LateUpdate calls this same private phase. Only document/Bootstrap identity is supplied by the fixture.
                _advance.Invoke(Host, new object[] { product, tree, _asset, check });
            }
            internal static void ExpectFailure()
            { LogAssert.Expect(LogType.Error, new Regex(@"\[PlayerGameplayHost\] PlayerViewPreparationFailed ")); }
            internal void Disable()
            {
                Host.enabled = false;
                // EditMode tests explicitly drive the callback instead of depending on editor frame/lifecycle timing.
                var disable = typeof(PlayerGameplayHost).GetMethod("OnDisable", Flags);
                Assert.That(disable, Is.Not.Null); disable.Invoke(Host, null);
            }
            public void Dispose()
            {
                var end = typeof(PlayerGameplayHost).GetMethod("OnDestroy", Flags); Assert.That(end, Is.Not.Null); end.Invoke(Host, null);
                UnityEngine.Object.DestroyImmediate(_object); UnityEngine.Object.DestroyImmediate(_invalid);
            }
        }
        internal static void Tap(VisualElement root)
        {
            var tap = root.Q<VisualElement>("player-tap"); Vector2 point = tap.worldBound.center;
            try
            {
                using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = point, button = 0 }))
                { down.target = tap; root.SendEvent(down); }
            }
            finally
            {
                using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = point, button = 0 }))
                { up.target = tap; root.SendEvent(up); }
            }
        }
        [TestCase(false, "selection")]
        [TestCase(true, "selection")]
        [TestCase(false, "media")]
        [TestCase(true, "media")]
        public void FailedBinding_IsSuppressedAcrossFramesUntilExplicitRetryAndPreservesProgress(bool replacePublished, string failure)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new HostRig(f))
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(f.Run.TapAt(0)); }
                GameSessionTestData.Success(f.Run.Buy()); PlayerGameplayPresentation previous = null;
                if (replacePublished)
                {
                    rig.Frame(); f.Layout(); previous = rig.Owner; Assert.That(previous.IsPublished, Is.True);
                    Tap(f.Root); previous.Controller.Down(99, 10, 10, "tap");
                }
                var before = f.Run.Current.Gameplay; rig.FailAt(failure);
                if (replacePublished) { rig.Host.RetryPresentationBinding(); }
                HostRig.ExpectFailure(); rig.Frame();
                Assert.That(rig.Owner, Is.Null); Assert.That(rig.Host.LastError.Code, Is.EqualTo("PlayerViewPreparationFailed"));
                if (failure == "media") { Assert.That(rig.Host.LastError.Details, Does.Contain("MissingPlayerThemeAudioOutput")); }
                if (previous != null)
                {
                    Assert.That(previous.IsClosed, Is.True); Assert.That(previous.Media.IsValid, Is.False);
                    Assert.That(previous.Controller.Up(99, 10, 10, "tap"), Is.Null);
                }
                for (int i = 0; i < 3; i++) { rig.Frame(); Tap(f.Root); }
                rig.Off(); rig.Frame(); // Fixing the supply alone must not silently retry the failed product.
                Assert.That(rig.Owner, Is.Null); Assert.That(f.Run.Current.Gameplay.State.Stamp, Is.SameAs(before.State.Stamp));
                rig.Host.RetryPresentationBinding(); rig.Frame(); f.Layout(); var recovered = rig.Owner;
                Assert.That(recovered.IsPublished, Is.True); Assert.That(recovered.Generation, Is.EqualTo(replacePublished ? 3 : 2));
                Assert.That(rig.Host.LastError, Is.Null); Assert.That(f.Run.Current.Gameplay.State.Stamp, Is.SameAs(before.State.Stamp));
                Assert.That(f.Run.Current.Gameplay.State.Automations[0].Owned, Is.EqualTo(before.State.Automations[0].Owned));
                Tap(f.Root);
                Assert.That(f.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Create(before.State.Balance.Numerator + before.State.Balance.Denominator, before.State.Balance.Denominator)));
                Assert.That(recovered.View.PointerDownCount, Is.EqualTo(1)); Assert.That(recovered.View.PointerUpCount, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
        }
        [TestCase("product")]
        [TestCase("root")]
        public void FailedBinding_DoesNotSuppressAReplacementProductOrRoot(string replacement)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var other = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new HostRig(f))
            {
                rig.FailAt("selection"); HostRig.ExpectFailure(); rig.Frame(); rig.Off();
                var run = replacement == "product" ? other.Run : f.Run;
                var root = replacement == "root" ? other.Root : f.Root;
                rig.Frame(run, root); f.Layout(); other.Layout();
                Assert.That(rig.Owner.IsPublished, Is.True); Assert.That(rig.Owner.Generation, Is.EqualTo(2));
                Tap(root); Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                Assert.That((replacement == "product" ? f.Run : other.Run).Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("0"));
                LogAssert.NoUnexpectedReceived();
            }
        }
        [Test]
        public void RetryDuringPreparation_InvalidatesEpochAndBusyReentryWithoutPublishingTheOldAttempt()
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new HostRig(f))
            {
                bool interrupt = true; Func<PrototypeProductComposition, VisualElement, bool> check = null;
                check = (product, root) =>
                {
                    if (!interrupt) { return true; }
                    interrupt = false; rig.Host.RetryPresentationBinding(); rig.Frame(current: check); return false;
                };
                var stamp = f.Run.Current.Gameplay.State.Stamp; rig.Frame(current: check);
                Assert.That(rig.Owner, Is.Null); Assert.That(rig.Host.LastError, Is.Null);
                Tap(f.Root); Assert.That(f.Run.Current.Gameplay.State.Stamp, Is.SameAs(stamp));
                rig.Frame(current: check); f.Layout(); Assert.That(rig.Owner.Generation, Is.EqualTo(2));
                Tap(f.Root); Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                LogAssert.NoUnexpectedReceived();
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void CancellationAfterDecorationCommit_ClosesPartialPublicationAndAllowsFreshAcquisition(bool throwing)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var old = f.Publish(); Tap(f.Root); var before = f.Run.Current.Gameplay;
                old.Dispose(); PlayerGameplayPresentation pending = null; bool observed = false;
                Func<bool> current = () =>
                {
                    if (!f.Objects[0].activeSelf) { return true; }
                    observed = true;
                    Assert.That(f.Root.Q<TemplateContainer>("tap-Warm").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                    pending.Controller.Down(99, 10, 10, "tap");
                    Assert.That(pending.Controller.Up(99, 10, 10, "tap"), Is.Null, "Input admission must still be closed after decoration commit.");
                    Assert.That(f.Effects[0][0].activeSelf, Is.False);
                    if (throwing) { throw new InvalidOperationException("post-decoration cancellation"); } return false;
                };
                pending = GameplayModelTestData.Valid(f.Prepare(generation: 2, canContinue: current));
                Assert.That(pending.TryPublish(), Is.False); Assert.That(observed, Is.True);
                Assert.That(pending.IsClosed, Is.True); Assert.That(pending.Media.IsValid, Is.False);
                Assert.That(pending.LastError.Code, Is.EqualTo("PlayerPresentationPublicationFailed"));
                Assert.That(f.Objects[0].activeSelf, Is.False); foreach (var instance in f.Effects[0]) { Assert.That(instance.activeSelf, Is.False); }
                Assert.That(f.Root.Q<TemplateContainer>("tap-Warm").style.display.value, Is.EqualTo(DisplayStyle.None));
                Tap(f.Root); Assert.That(f.Run.Current.Gameplay.State.Stamp, Is.SameAs(before.State.Stamp));
                var recovered = f.Publish(generation: 3); pending.Dispose(); old.Dispose(); Tap(f.Root);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));
                Assert.That(recovered.IsPublished, Is.True); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                Assert.That(f.ObjectSource != null && f.EffectSource != null, Is.True);
            }
        }
    }
}
