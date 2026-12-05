using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPresentationLifetimeTests
    {
        private sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            internal bool Throw;
            internal Action OnRead;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                if (OnRead != null) { OnRead(); } if (Throw) { throw new InvalidOperationException(); }
                return FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample("lifetime-test", Counter, 1000));
            }
        }
        private sealed class Output : IThemeEffectOutput
        {
            internal sealed class Lease : IThemeEffectLease
            {
                internal long Gen;
                internal bool Active = true;
                internal int Cancels, Releases;
                internal Action OnCancel;
                public bool IsActive { get { return Active; } }
                public long Generation { get { return Gen; } }
                public void Cancel() { Cancels++; Active = false; if (OnCancel != null) { OnCancel(); } }
                public void Dispose() { Releases++; }
            }
            internal readonly List<Lease> Leases = new List<Lease>();
            internal Action OnPlay;
            public FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request)
            {
                if (OnPlay != null) { OnPlay(); }
                var lease = new Lease { Gen = request.Generation }; Leases.Add(lease);
                return FeatureValidationResult<IThemeEffectLease>.Success(lease);
            }
        }
        private sealed class View : IPlayerGameplayView
        {
            public void Render(GameplayQuerySnapshot query, bool running) { }
            public void SetPressed(string action) { }
            public void ShowSuccess(string action, ExactValue amount) { }
            public void ShowDiagnostic(FeatureDiagnostic diagnostic) { }
            public void CancelFeedback() { }
        }
        private sealed class Fixture : IDisposable
        {
            private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
            internal readonly Clock Clock = new Clock();
            internal readonly Output Output = new Output();
            internal readonly GameplayStamp Execution;
            internal PreparedPlayerPresentation Context;
            internal ThemeEffectCoordinator Coordinator;
            internal PlayerPresentationLifetime Lifetime;
            internal long PublishedGeneration;
            internal Action OnGeneration;
            internal Transform Anchor;
            internal Camera Camera;
            internal Fixture(GameplayStamp execution = null, long generation = 1, bool activate = true, string space = "anchor-local")
            {
                Execution = execution ?? new GameplayModelTestData().Stamp; PublishedGeneration = generation;
                try
                {
                    var source = Make("test-source", false); Anchor = Make("test-anchor", true).transform;
                    var instance = Make("test-instance", false); instance.transform.SetParent(Anchor, false);
                    var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
                    ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "effect-root"));
                    var theme = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
                    string guid = new string('1', 32);
                    var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision,
                        new[] { new ThemeAssetCatalogSnapshot.Entry("effect-root", ThemeRoleKind.EffectPrefab,
                            new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(GameObject).FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]) },
                        new[] { new ThemeAssetCatalogSnapshot.Effect("effect-root", 1000, 1, space) }, "lifetime-fixture");
                    var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}"); _objects.Add(catalog); _objects.Add(text);
                    catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", source) }); catalog.RecordEditorValidation(descriptor.Fingerprint);
                    var panels = new PlayerPresentationBindings.Panel[0];
                    if (space == "panel-local")
                    {
                        Camera = Make("test-camera", true).AddComponent<Camera>(); Camera.pixelRect = new Rect(0, 0, 800, 400);
                        panels = new[] { new PlayerPresentationBindings.Panel(theme.ThemeId, "effect-root", Camera, new Rect(0, 0, 1, 1)) };
                    }
                    var bindings = new PlayerPresentationBindings(null, new PlayerPresentationBindings.Ui[0], new PlayerPresentationBindings.ObjectSlot[0],
                        new[] { new PlayerPresentationBindings.EffectSlot(theme.ThemeId, "effect-root", null, space, source, Anchor, instance, new Rect(0, 0, 1, 1)) }, panels);
                    using (var preparer = new PlayerPresentationPreparer())
                    {
                        Context = GameplayModelTestData.Valid(preparer.Prepare(new PlayerThemeSource(theme,
                            new VersionedUnityThemeAssetResolver(null, new[] { catalog }, new Dictionary<string, ThemeAssetCatalogSnapshot> { { theme.ThemeId, descriptor } }), descriptor),
                            bindings, null, Execution, generation, new string[0], new Shader[0]));
                    }
                    Coordinator = new ThemeEffectCoordinator(Execution, generation, Context.CopyEffectSettings(), Clock, Output);
                    Lifetime = new PlayerPresentationLifetime(Context, Coordinator, () => { if (OnGeneration != null) { OnGeneration(); } return PublishedGeneration; });
                    if (activate) { Assert.That(Lifetime.Activate(), Is.True); }
                }
                catch { Dispose(); throw; }
            }
            private GameObject Make(string name, bool active)
            { var obj = new GameObject(name); obj.SetActive(active); _objects.Add(obj); return obj; }
            internal GameplayStamp At(long revision)
            { return new GameplayStamp(Execution.Owner, Execution.Evaluation, Execution.DefinitionIdentity, revision); }
            internal ThemeEffectRequest Request(long sequence = 1)
            { return new ThemeEffectRequest(At(Execution.Revision + sequence), Context.Generation, sequence, "tap", null, ExactValue.One, ExactValue.Zero, ExactValue.Zero); }
            internal void Play() { Lifetime.PublishedSuccess(Request()); Assert.That(Output.Leases.Count, Is.EqualTo(1)); }
            internal void Clean(int index = 0)
            { Assert.That(Output.Leases[index].Active, Is.False); Assert.That(Output.Leases[index].Cancels, Is.EqualTo(1)); Assert.That(Output.Leases[index].Releases, Is.EqualTo(1)); }
            public void Dispose()
            {
                if (Lifetime != null) { Lifetime.Dispose(); } else if (Coordinator != null) { Coordinator.Dispose(); }
                if (Context != null) { Context.Dispose(); }
                for (int i = _objects.Count - 1; i >= 0; i--) { if (_objects[i] != null) { UnityEngine.Object.DestroyImmediate(_objects[i]); } } _objects.Clear();
            }
        }
        private static GameSessionResult Gesture(PlayerGameplayController controller)
        {
            controller.Down(1, 10, 10, "tap");
            return controller.Up(1, 10, 10, "tap", PlayerEffectPosition.Capture(new Vector2(10, 10), new Rect(0, 0, 100, 100), new Vector2(10, 10), new Rect(0, 0, 100, 100)));
        }
        [Test]
        public void FrameAdvance_ExpiresWithoutInputAndDisposeDoesNotReleaseBorrowedContext()
        {
            using (var f = new Fixture())
            {
                f.Play(); f.Clock.Counter = 999; f.Lifetime.Advance(); Assert.That(f.Output.Leases[0].Active, Is.True);
                f.Clock.Counter = 1000; f.Lifetime.Advance(); f.Clean(); f.Lifetime.Advance();
                f.Lifetime.Dispose(); f.Lifetime.Dispose(); f.Clean(); Assert.That(f.Context.IsValid, Is.True);
            }
        }
        [Test]
        public void PendingCandidate_DoesNotPlayOrPublishBeforeExplicitActivation()
        {
            using (var f = new Fixture(activate: false))
            {
                Assert.That(f.Lifetime.Generation, Is.EqualTo(-1)); f.Lifetime.Advance(); f.Lifetime.PublishedSuccess(f.Request());
                Assert.That(f.Output.Leases, Is.Empty); Assert.That(f.Lifetime.Activate(), Is.True);
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases, Is.Empty); // Previously consumed token stays consumed.
                f.Lifetime.PublishedSuccess(f.Request(2)); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
            }
        }
        [TestCase("focus")]
        [TestCase("pause")]
        [TestCase("modal")]
        [TestCase("session-pause")]
        [TestCase("cancel")]
        public void CancellationGates_EndImmediatelyAndDoNotReplayAfterResume(string source)
        {
            using (var f = new Fixture())
            {
                f.Play();
                if (source == "focus") { f.Lifetime.SetFocused(false); }
                if (source == "pause") { f.Lifetime.SetPaused(true); }
                if (source == "modal") { f.Lifetime.SetBlocked(true); }
                if (source == "session-pause") { f.Lifetime.ObserveSession(f.At(1), true, false); }
                if (source == "cancel") { f.Lifetime.CancelAll(); }
                f.Clean(); f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                f.Lifetime.SetFocused(true); f.Lifetime.SetPaused(false); f.Lifetime.SetBlocked(false); f.Lifetime.ObserveSession(f.At(1), true, true);
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                f.Lifetime.PublishedSuccess(f.Request(2)); Assert.That(f.Output.Leases.Count, Is.EqualTo(2));
            }
        }
        [Test]
        public void RequestRejectedWhileBlocked_IsNeverQueuedForLaterReplay()
        {
            using (var f = new Fixture())
            {
                f.Lifetime.SetBlocked(true); f.Lifetime.PublishedSuccess(f.Request()); f.Lifetime.SetBlocked(false);
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases, Is.Empty);
                f.Lifetime.PublishedSuccess(f.Request(2)); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
            }
        }
        [TestCase("generation")]
        [TestCase("execution")]
        [TestCase("inactive")]
        [TestCase("assets")]
        public void InvalidatedOwner_ClosesOldCoordinatorAndKeepsBorrowedResourcesOwnership(string source)
        {
            using (var f = new Fixture())
            {
                f.Play();
                if (source == "generation") { f.PublishedGeneration++; f.Lifetime.Advance(); }
                if (source == "execution") { f.Lifetime.ObserveSession(new GameplayModelTestData().Stamp, true, true); }
                if (source == "inactive") { f.Lifetime.ObserveSession(f.At(1), false, false); }
                if (source == "assets") { f.Context.Dispose(); f.Lifetime.Advance(); }
                Assert.That(f.Lifetime.IsClosed, Is.True); Assert.That(f.Coordinator.IsClosed, Is.True); f.Clean();
                Assert.That(f.Context.IsValid, Is.EqualTo(source != "assets"));
            }
        }
        [TestCase("anchor")]
        [TestCase("viewport")]
        [TestCase("projection")]
        [TestCase("camera-disabled")]
        public void ChangedPlacementFrame_CancelsWithoutInput(string change)
        {
            using (var f = new Fixture(space: change == "anchor" ? "anchor-local" : "panel-local"))
            {
                f.Play();
                if (change == "anchor") { f.Anchor.localPosition = Vector3.right; }
                if (change == "viewport") { Rect rect = f.Camera.rect; f.Camera.rect = new Rect(rect.x, rect.y, rect.width / 2, rect.height); }
                if (change == "projection") { f.Camera.orthographic = !f.Camera.orthographic; }
                if (change == "camera-disabled") { f.Camera.enabled = false; }
                f.Lifetime.Advance(); f.Clean(); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
            }
        }
        [TestCase("cancel")]
        [TestCase("close")]
        public void CancellationFromPhysicalPlayCallback_ReleasesReturnedLeaseExactlyOnce(string source)
        {
            using (var f = new Fixture())
            {
                f.Output.OnPlay = source == "cancel" ? (Action)f.Lifetime.CancelAll : f.Lifetime.Dispose;
                f.Lifetime.PublishedSuccess(f.Request()); f.Clean(); Assert.That(f.Coordinator.ActiveCount, Is.Zero);
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
            }
        }
        [Test]
        public void ClockFailure_CancelsExistingOutputAndConsumesTheFailedRequest()
        {
            using (var f = new Fixture())
            {
                f.Play(); f.Clock.Throw = true; f.Lifetime.Advance(); f.Clean(); Assert.That(f.Lifetime.LastError, Is.Not.Null);
                f.Clock.Throw = false; f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
            }
        }
        [Test]
        public void OldOwnerNotificationsAndRepeatedClose_DoNotAffectTheNewGeneration()
        {
            using (var old = new Fixture())
            using (var current = new Fixture(old.Execution, generation: 2))
            {
                old.Play(); current.Play(); old.PublishedGeneration = 2; old.Lifetime.Advance(); old.Clean();
                old.Lifetime.CancelAll(); old.Lifetime.SetFocused(false); old.Lifetime.ObserveSession(old.At(1), false, false);
                old.Lifetime.Dispose(); old.Lifetime.Dispose(); Assert.That(current.Output.Leases[0].Active, Is.True);
                Assert.That(current.Lifetime.Generation, Is.EqualTo(2)); Assert.That(current.Context.IsValid, Is.True);
            }
        }
        [Test]
        public void StaleSameExecutionObservation_DoesNotRewindOrCloseTheCurrentContext()
        {
            using (var f = new Fixture())
            {
                f.Lifetime.ObserveSession(f.At(2), true, true); f.Lifetime.PublishedSuccess(f.Request(3));
                Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                f.Lifetime.ObserveSession(f.At(1), true, false); Assert.That(f.Lifetime.IsClosed, Is.False);
                Assert.That(f.Output.Leases[0].Active, Is.True);
            }
        }
        [TestCase("cancel")]
        [TestCase("close")]
        [TestCase("throw")]
        public void PublicationGetterReentrancy_DoesNotDeliverOrRecurse(string source)
        {
            using (var f = new Fixture())
            {
                f.OnGeneration = () =>
                {
                    Assert.That(f.Lifetime.Generation, Is.EqualTo(-1));
                    if (source == "cancel") { f.Lifetime.CancelAll(); }
                    if (source == "close") { f.Lifetime.Dispose(); }
                    if (source == "throw") { throw new InvalidOperationException(); }
                };
                f.Lifetime.PublishedSuccess(f.Request()); Assert.That(f.Output.Leases, Is.Empty);
            }
        }
        [Test]
        public void FrameClockCallback_CanCancelWithoutRecursingAdvanceOrLeakingOutput()
        {
            using (var f = new Fixture())
            {
                f.Play(); int calls = 0;
                f.Clock.OnRead = () => { calls++; f.Lifetime.Advance(); f.Lifetime.CancelAll(); };
                f.Lifetime.Advance(); Assert.That(calls, Is.EqualTo(1)); f.Clean();
                Assert.That(f.Coordinator.ActiveCount, Is.Zero);
            }
        }
        [Test]
        public void ControllerFrameAdvance_ExpiresEffectWhileNoNewCommandIsDispatched()
        {
            using (var run = new ProductDomainTestData())
            using (var f = new Fixture(run.Current.Gameplay.State.Stamp))
            using (var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, new View(), effects: f.Lifetime))
            {
                GameSessionTestData.Success(Gesture(controller)); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                f.Clock.Counter = 1000; controller.AdvancePresentation(); f.Clean();
                Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [TestCase("focus")]
        [TestCase("pause")]
        [TestCase("modal")]
        [TestCase("session")]
        [TestCase("session-close")]
        [TestCase("dispose")]
        public void ControllerLifecycleSignals_CancelPhysicalLeasesImmediately(string source)
        {
            using (var run = new ProductDomainTestData())
            using (var f = new Fixture(run.Current.Gameplay.State.Stamp))
            using (var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, new View(), effects: f.Lifetime))
            {
                GameSessionTestData.Success(Gesture(controller));
                if (source == "focus") { controller.SetApplicationFocused(false); }
                if (source == "pause") { controller.SetApplicationPaused(true); }
                if (source == "modal") { controller.SetBlocked(true); }
                if (source == "session") { GameSessionTestData.Success(run.Product.Binding.GameplayPause(true)); }
                if (source == "session-close") { GameSessionTestData.Success(run.Product.Binding.Close()); controller.AdvancePresentation(); Assert.That(f.Lifetime.IsClosed, Is.True); }
                if (source == "dispose")
                {
                    f.Output.Leases[0].OnCancel = () => { controller.Dispose(); Assert.That(Gesture(controller), Is.Null); };
                    controller.Dispose();
                }
                f.Clean(); Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void BootstrapDisableOrDestroy_ClosesInjectedLifetimeWithoutCreatingOutputs(bool destroy)
        {
            using (var run = new ProductDomainTestData())
            using (var f = new Fixture(run.Current.Gameplay.State.Stamp))
            using (var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, new View(), effects: f.Lifetime))
            {
                // Test-only transient component. No Scene asset is opened or saved, and no host preparation runs.
                var obj = new GameObject("test-host-lifetime");
                try
                {
                    var host = obj.AddComponent<PlayerGameplayHost>();
                    var field = typeof(PlayerGameplayHost).GetField("_controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.That(field, Is.Not.Null); field.SetValue(host, controller);
                    GameSessionTestData.Success(Gesture(controller));
                    // This runtime-only MonoBehaviour does not enter PlayMode in this EditMode fixture.
                    // Invoke the actual Unity message body; enabled/DestroyImmediate are not a callback driver here.
                    var callback = typeof(PlayerGameplayHost).GetMethod(destroy ? "OnDestroy" : "OnDisable",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.That(callback, Is.Not.Null); callback.Invoke(host, null);
                    f.Clean(); Assert.That(f.Lifetime.IsClosed, Is.True); Assert.That(f.Context.IsValid, Is.True);
                    Assert.That(field.GetValue(host), Is.Null, "The callback must detach the injected controller.");
                    callback.Invoke(host, null); // Repeated teardown cannot close/release anything twice.
                    f.Clean();
                }
                finally { if (obj != null) { UnityEngine.Object.DestroyImmediate(obj); } }
            }
        }
        [TestCase("safe-area")]
        [TestCase("geometry")]
        [TestCase("modal")]
        [TestCase("detach")]
        [TestCase("dispose")]
        public void AuthoredViewChanges_CancelOrCloseItsOwnLifetime(string source)
        {
            using (var run = new ProductDomainTestData())
            using (var f = new Fixture(run.Current.Gameplay.State.Stamp))
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run, f.Lifetime))
            {
                GameSessionTestData.Success(Gesture(panel.Controller)); Assert.That(f.Output.Leases.Count, Is.EqualTo(1));
                if (source == "safe-area") { panel.View.UpdateSafeArea(new Rect(1, 0, 359, 640)); }
                if (source == "geometry")
                {
                    using (var evt = GeometryChangedEvent.GetPooled(new Rect(0, 0, 360, 640), new Rect(0, 0, 361, 640)))
                    { evt.target = panel.View.Root; panel.View.Root.SendEvent(evt); }
                }
                if (source == "modal") { panel.View.SetModalBlocked(true); }
                if (source == "detach") { panel.View.Root.RemoveFromHierarchy(); }
                if (source == "dispose")
                { f.Output.Leases[0].OnCancel = panel.View.Dispose; panel.View.Dispose(); }
                f.Clean(); Assert.That(f.Lifetime.IsClosed, Is.EqualTo(source == "detach" || source == "dispose"));
            }
        }
    }
}
