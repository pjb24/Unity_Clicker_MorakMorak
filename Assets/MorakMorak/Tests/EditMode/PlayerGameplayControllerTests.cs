using System;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerGameplayControllerTests
    {
        private sealed class InputTestWindow : UnityEditor.EditorWindow { }
        internal sealed class InputPanel : IDisposable
        {
            private readonly InputTestWindow _window;
            internal readonly UnityEngine.UIElements.VisualElement Host;
            internal readonly PlayerGameplayView View;
            internal readonly PlayerGameplayController Controller;
            internal InputPanel(ProductDomainTestData run, IPlayerThemeEffectFeedback effects = null)
            {
                _window = UnityEngine.ScriptableObject.CreateInstance<InputTestWindow>();
                try
                {
                    _window.position = new UnityEngine.Rect(100, 100, 360, 640); _window.ShowUtility();
                    Host = _window.rootVisualElement;
                    Host.style.width = 360; Host.style.height = 640;
                    var tree = AuthoredTree(); tree.style.width = 360; tree.style.height = 640; Host.Add(tree);
                    View = new PlayerGameplayView(Host, run.Product.Definition.Policy);
                    Controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, View, effects: effects); View.Activate(Controller);
                    View.UpdateSafeArea(new UnityEngine.Rect(0, 0, 360, 640));
                    // A real Editor panel, without a Scene or frame waits. Unity 6000.3 exposes layout internally.
                    var validate = Host.panel.GetType().GetMethod("ValidateLayout",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    Assert.That(validate, Is.Not.Null, "Pinned Unity panel must expose ValidateLayout for this test harness.");
                    validate.Invoke(Host.panel, null);
                    Assert.That(View.InputBlocked, Is.False);
                }
                catch { Dispose(); throw; }
            }
            internal T Element<T>(string name) where T : UnityEngine.UIElements.VisualElement
            {
                return UnityEngine.UIElements.UQueryExtensions.Q<T>(Host, name);
            }
            internal void Send(UnityEngine.EventType type, UnityEngine.UIElements.VisualElement target, UnityEngine.Vector2 point)
            {
                var source = new UnityEngine.Event { type = type, mousePosition = point, button = 0 };
                if (type == UnityEngine.EventType.MouseDown)
                {
                    using (var evt = UnityEngine.UIElements.PointerDownEvent.GetPooled(source)) { evt.target = target; Host.SendEvent(evt); }
                }
                else if (type == UnityEngine.EventType.MouseUp)
                {
                    using (var evt = UnityEngine.UIElements.PointerUpEvent.GetPooled(source)) { evt.target = target; Host.SendEvent(evt); }
                }
                else
                {
                    using (var evt = UnityEngine.UIElements.PointerMoveEvent.GetPooled(source)) { evt.target = target; Host.SendEvent(evt); }
                }
            }
            public void Dispose()
            {
                // Balance the engine's pooled mouse state even when an assertion fails after Down.
                if (Host != null && Host.panel != null) { Send(UnityEngine.EventType.MouseUp, Host, UnityEngine.Vector2.zero); }
                if (Controller != null) { Controller.Dispose(); }
                if (View != null) { View.Dispose(); }
                if (_window != null) { _window.Close(); }
            }
        }
        private sealed class Query : IGameplayQuerySource
        {
            internal IGameplayQuerySource Source;
            internal Action OnRead;
            internal bool ThrowRead;
            public FeatureValidationResult<GameplayQuerySnapshot> ReadGameplay()
            {
                if (ThrowRead) { throw new InvalidOperationException(); }
                var read = Source.ReadGameplay(); var callback = OnRead; OnRead = null;
                if (callback != null) { callback(); }
                return read;
            }
        }
        private sealed class View : IPlayerGameplayView
        {
            internal int Renders, Successes;
            internal bool ThrowRender, ThrowFeedback, ThrowPress, ThrowDiagnostic;
            internal ExactValue Amount;
            internal Action OnSuccess, OnRender;
            public void Render(GameplayQuerySnapshot query, bool running) { Renders++; if (OnRender != null) { OnRender(); } if (ThrowRender) { throw new InvalidOperationException(); } }
            public void SetPressed(string action) { if (ThrowPress && action != null) { throw new InvalidOperationException(); } }
            public void ShowSuccess(string action, ExactValue amount) { Successes++; Amount = amount; if (OnSuccess != null) { OnSuccess(); } if (ThrowFeedback) { throw new InvalidOperationException(); } }
            public void ShowDiagnostic(FeatureDiagnostic diagnostic) { if (ThrowDiagnostic) { throw new InvalidOperationException(); } }
            public void CancelFeedback() { }
        }
        private static PlayerGameplayController Attach(ProductDomainTestData run, View view)
        {
            return new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, view);
        }
        private static GameSessionResult Gesture(PlayerGameplayController ui, string action = "tap")
        {
            ui.Down(1, 0, 0, action); return ui.Up(1, 0, 0, action);
        }
        [Test]
        public void DownHoldAndReadAreFree_ValidUpUsesLatestRevisionAndExactTapDelta()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    ui.Down(1, 0, 0, "tap"); ui.Refresh();
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("0"));
                    GameSessionTestData.Success(run.TickAt(1000));
                    GameSessionTestData.Success(ui.Up(1, 0, 0, "tap"));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
                    Assert.That(view.Successes, Is.EqualTo(1)); Assert.That(view.Amount, Is.EqualTo(ExactValue.One));
                    Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                }
            }
        }
        [Test]
        public void PurchaseGesture_OnlyPurchasesOnceAndDoesNotTap()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var view = new View(); using (var ui = Attach(run, view))
                {
                    GameSessionTestData.Success(Gesture(ui, "automation-0001"));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    Assert.That(run.Current.Gameplay.State.Automations[0].Owned.ToString(), Is.EqualTo("1"));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("10"));
                    Assert.That(view.Amount.ToString(), Is.EqualTo("10/1"));
                }
            }
        }
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void CancelSources_RejectOldUpWithoutAnyPayout(int source)
        {
            using (var run = new ProductDomainTestData())
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    ui.Down(1, 0, 0, "tap");
                    if (source == 0) { ui.SetBlocked(true); ui.SetBlocked(false); }
                    if (source == 1) { ui.Release(1); }
                    if (source == 2) { ui.ResetInput(); }
                    if (source == 3) { ui.CaptureLost(1); }
                    if (source == 4) { GameSessionTestData.Success(run.Product.Binding.GameplayPause(true)); GameSessionTestData.Success(run.Product.Binding.GameplayPause(false)); }
                    Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    GameSessionTestData.Success(Gesture(ui));
                    Assert.That(view.Successes, Is.EqualTo(1));
                }
            }
        }
        [Test]
        public void SecondaryCaptureLoss_DoesNotCancelTheFirstPointer()
        {
            using (var run = new ProductDomainTestData())
            {
                using (var ui = Attach(run, new View()))
                {
                    ui.Down(1, 0, 0, "tap"); ui.Down(2, 0, 0, "automation-0001");
                    ui.CaptureLost(2); ui.Release(2);
                    GameSessionTestData.Success(ui.Up(1, 0, 0, "tap"));
                }
            }
        }
        [Test]
        public void InformationAndScrollOrigin_CannotBecomeTapOrPurchase()
        {
            using (var run = new ProductDomainTestData())
            {
                using (var ui = Attach(run, new View()))
                {
                    ui.Down(1, 0, 0, null); ui.Down(2, 0, 0, "tap");
                    Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null); Assert.That(ui.Up(2, 0, 0, "tap"), Is.Null);
                    ui.Down(1, 0, 0, "automation-0001"); ui.Move(1, 0, 20, null);
                    Assert.That(ui.Up(1, 0, 0, "automation-0001"), Is.Null);
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("0"));
                    Assert.That(run.Current.Gameplay.Facts.PurchaseSpent, Is.EqualTo(ExactValue.Zero));
                }
            }
        }
        [TestCase("feature-0006", "tap")]
        [TestCase("feature-0008", "automation-0001")]
        public void FeatureOff_IsRejectedByTheActualSessionWithoutSuccessFeedback(string off, string action)
        {
            using (var run = new ProductDomainTestData(off: off))
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    GameSessionTestData.Error(Gesture(ui, action), "FeatureUnavailable");
                    Assert.That(view.Successes, Is.Zero); Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                }
            }
        }
        [Test]
        public void FailureIsNotRetried_AndPublicationOrFeedbackReentryCannotPayTwice()
        {
            using (var run = new ProductDomainTestData())
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    GameSessionTestData.Error(Gesture(ui, "automation-0001"), "InsufficientResource");
                    view.OnRender = () => { Gesture(ui); };
                    view.OnSuccess = () => { Assert.That(Gesture(ui), Is.Null); };
                    view.ThrowFeedback = true; view.ThrowDiagnostic = true;
                    GameSessionTestData.Success(Gesture(ui));
                    Assert.That(view.Successes, Is.EqualTo(1));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                    Assert.That(ui.LastDiagnostic.Code, Is.EqualTo("PlayerSuccessFeedbackFailed"));
                    Assert.That(ui.LastDiagnostic.Details, Does.Contain("DiagnosticDisplay:InvalidOperationException"));
                    Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                }
            }
        }
        [Test]
        public void RenderingOrPressFailure_BlocksInputUntilAValidRefresh()
        {
            using (var run = new ProductDomainTestData())
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    view.ThrowRender = true; ui.Refresh(); Assert.That(Gesture(ui), Is.Null);
                    view.ThrowRender = false; ui.Refresh(); view.ThrowPress = true;
                    Assert.That(Gesture(ui), Is.Null);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    view.ThrowPress = false; GameSessionTestData.Success(Gesture(ui));
                }
            }
        }
        [Test]
        public void DisposeRebind_UnsubscribesOnceAndKeepsSessionCommandSequence()
        {
            using (var run = new ProductDomainTestData())
            {
                var old = new View(); var first = Attach(run, old);
                GameSessionTestData.Success(Gesture(first)); first.Down(1, 0, 0, "tap"); first.Dispose(); first.Dispose();
                int renders = old.Renders;
                Assert.That(first.Up(1, 0, 0, "tap"), Is.Null);
                var fresh = new View(); using (var next = Attach(run, fresh))
                {
                    GameSessionTestData.Success(Gesture(next));
                    Assert.That(old.Renders, Is.EqualTo(renders)); Assert.That(old.Successes, Is.EqualTo(1));
                    Assert.That(fresh.Successes, Is.EqualTo(1));
                    Assert.That(fresh.Renders, Is.EqualTo(2));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));
                }
            }
        }
        [Test]
        public void StaleReadAtUp_IsRejectedOnceWithoutRetryOrInputFeedback()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                var view = new View(); var query = new Query { Source = run.Product };
                using (var ui = new PlayerGameplayController(run.Product.Binding, query, run.Product.Definition.Policy, view))
                {
                    ui.Down(1, 0, 0, "tap");
                    query.OnRead = () => GameSessionTestData.Success(run.TickAt(1000));
                    GameSessionTestData.Error(ui.Up(1, 0, 0, "tap"), "StaleSessionRevision");
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("0"));
                    Assert.That(view.Successes, Is.Zero); Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                }
            }
        }
        [Test]
        public void QueryExceptionAtUp_ConsumesGestureAndReportsFailureWithoutPayout()
        {
            using (var run = new ProductDomainTestData())
            {
                var query = new Query { Source = run.Product }; var view = new View();
                using (var ui = new PlayerGameplayController(run.Product.Binding, query, run.Product.Definition.Policy, view))
                {
                    ui.Down(1, 0, 0, "tap"); query.ThrowRead = true;
                    Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                    Assert.That(ui.LastDiagnostic.Code, Is.EqualTo("PlayerCommandDispatchFailed"));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    query.ThrowRead = false; Assert.That(ui.Up(1, 0, 0, "tap"), Is.Null);
                    GameSessionTestData.Success(Gesture(ui)); Assert.That(view.Successes, Is.EqualTo(1));
                }
            }
        }
        [Test]
        public void CommandSequenceExhaustion_IsRejectedWithoutOverflowOrExtraPayout()
        {
            using (var run = new ProductDomainTestData())
            {
                GameSessionTestData.Success(ProductCompositionTestData.Tap(run.Product, long.MaxValue));
                var view = new View(); using (var ui = Attach(run, view))
                {
                    GameSessionTestData.Error(Gesture(ui), "GameCommandSequenceExhausted");
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    Assert.That(view.Successes, Is.Zero);
                }
            }
        }
        [Test]
        public void ClosingBindingDuringGesture_CannotPayOnTheOldUp()
        {
            using (var run = new ProductDomainTestData())
            {
                var view = new View(); using (var ui = Attach(run, view))
                {
                    ui.Down(1, 0, 0, "tap"); run.Product.Binding.Dispose();
                    var result = ui.Up(1, 0, 0, "tap");
                    Assert.That(result == null || !result.IsSuccessful, Is.True);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    Assert.That(view.Successes, Is.Zero);
                }
            }
        }
        [Test]
        public void UnityTree_RenderUsesExactAffordabilityAndNeverSendsAnInput()
        {
            using (var run = new ProductDomainTestData(basePrice: "1001/100"))
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var before = run.Current;
                using (var view = new PlayerGameplayView(AuthoredTree(), run.Product.Definition.Policy))
                using (var ui = AttachToUnityTree(run, view))
                {
                    var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(view.Root, "buy-automation-0001");
                    Assert.That(button.enabledSelf, Is.False); // Display truncates 10.01 to 10, but exact balance 10 is insufficient.
                    ui.Refresh(); Assert.That(run.Current, Is.SameAs(before));
                    GameSessionTestData.Success(Gesture(ui)); Assert.That(button.enabledSelf, Is.True);
                    GameSessionTestData.Success(Gesture(ui, "automation-0001"));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("99/100"));
                    Assert.That(button.enabledSelf, Is.False);
                }
            }
        }
        private static PlayerGameplayController AttachToUnityTree(ProductDomainTestData run, PlayerGameplayView view)
        {
            return new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, view);
        }
        private static UnityEngine.UIElements.VisualElement AuthoredTree()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
            Assert.That(asset, Is.Not.Null, "Authored player UXML must import successfully.");
            return asset.CloneTree(); // Tests instantiate the authored asset; product code binds UIDocument's existing tree.
        }
        [Test]
        public void ThreeStaggeredPurchases_ShareOneCycleAndFourthAndOtherKindsRemainPurchasable()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 63; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                using (var panel = new InputPanel(run))
                {
                    Action<string> buy = id =>
                    {
                        var button = panel.Element<UnityEngine.UIElements.Button>("buy-" + id);
                        Assert.That(button.enabledInHierarchy, Is.True, id);
                        UnityEngine.Vector2 point = button.worldBound.center;
                        panel.Send(UnityEngine.EventType.MouseDown, button, point);
                        panel.Send(UnityEngine.EventType.MouseUp, button, point);
                        Assert.That(panel.View.LastPointerOutcome, Is.EqualTo("InputPublished"), id);
                    };
                    foreach (long time in new long[] { 100, 300, 600 }) { run.Inputs.Clock.Counter = time; buy("automation-0001"); }
                    Assert.That(run.Current.Gameplay.State.Automations[0].Groups.Count, Is.EqualTo(1));
                    Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("1/2"));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("133/5")); // User's reported 26.6.
                    run.Inputs.Clock.Counter = 800; buy("automation-0001");
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("233/25")); // 26.6 - 17.28.
                    GameSessionTestData.Success(run.TickAt(300800)); // One kind cycle, four units, 300 cycles: +1200.
                    Assert.That(run.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo("1200/1"));
                    run.Inputs.Clock.Counter = 300900; buy("automation-0002");
                    run.Inputs.Clock.Counter = 301000; buy("automation-0003");
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2733/25"));
                    Assert.That(run.Current.Gameplay.State.Automations[0].PurchaseIndex.ToString(), Is.EqualTo("4"));
                    Assert.That(run.Current.Gameplay.State.Automations[1].Owned.ToString(), Is.EqualTo("1"));
                    Assert.That(run.Current.Gameplay.State.Automations[2].Owned.ToString(), Is.EqualTo("1"));
                    Assert.That(panel.View.DisplayedBalance, Is.EqualTo(run.Product.Definition.Policy.ResourceName + "  109"));
                    GameSessionTestData.Success(run.TickAt(301100));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2833/25")); // All four units at the shared boundary.
                }
            }
        }
        [Test]
        public void StaggeredPurchases_WithQueryObserversKeepOneKindCycleAndOneSharedRequestBudget()
        {
            using (var run = new ProductDomainTestData(initialKind: 0, quantity: 2000))
            {
                GameSessionTestData.Success(run.TickAt(1000));
                using (var ui = Attach(run, new View()))
                {
                    for (int i = 1; i <= 6; i++)
                    {
                        run.Inputs.Clock.Counter = 1000 + i * 100;
                        GameSessionTestData.Success(Gesture(ui, "automation-0001"));
                    }
                    run.Inputs.Clock.Counter = 1700; GameSessionTestData.Success(Gesture(ui, "automation-0002"));
                    run.Inputs.Clock.Counter = 1800; GameSessionTestData.Success(Gesture(ui, "automation-0003"));
                    Assert.That(run.Current.Gameplay.State.Automations[0].Groups.Count, Is.EqualTo(1));
                    Assert.That(run.Current.Gameplay.State.Automations[0].Groups[0].Progress.ToString(), Is.EqualTo("4/5"));
                    Assert.That(run.Current.Gameplay.State.Automations[0].Owned.ToString(), Is.EqualTo("2006"));
                    Assert.That(run.Current.Gameplay.State.Automations[0].PurchaseIndex.ToString(), Is.EqualTo("6"));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("500438/625"));
                }
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void CapturedTap_RealPanelUpPublishesOnceAndRefreshesTheAuthoredBalance(bool move)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new InputPanel(run))
            {
                var tap = panel.Element<UnityEngine.UIElements.VisualElement>("player-tap");
                UnityEngine.Vector2 point = tap.worldBound.center;
                panel.Send(UnityEngine.EventType.MouseDown, tap, point);
                Assert.That(UnityEngine.UIElements.PointerCaptureHelper.HasPointerCapture(tap, 0), Is.True);
                if (move) { panel.Send(UnityEngine.EventType.MouseMove, tap, point + new UnityEngine.Vector2(4, 0)); }
                panel.Send(UnityEngine.EventType.MouseUp, tap, point);
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(panel.View.DisplayedBalance, Is.EqualTo(run.Product.Definition.Policy.ResourceName + "  1"));
                Assert.That(panel.View.PointerUpCount, Is.EqualTo(1));
                Assert.That(panel.View.LastPointerOutcome, Is.EqualTo("InputPublished"));
                panel.Send(UnityEngine.EventType.MouseUp, tap, point);
                Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [Test]
        public void CapturedMoveOutsideAndBack_RealPanelCancelsWithoutPublishing()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new InputPanel(run))
            {
                var tap = panel.Element<UnityEngine.UIElements.VisualElement>("player-tap");
                UnityEngine.Vector2 point = tap.worldBound.center;
                panel.Send(UnityEngine.EventType.MouseDown, tap, point);
                panel.Send(UnityEngine.EventType.MouseMove, tap, point + new UnityEngine.Vector2(20, 0));
                panel.Send(UnityEngine.EventType.MouseMove, tap, point);
                panel.Send(UnityEngine.EventType.MouseUp, tap, point);
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                Assert.That(panel.View.LastPointerOutcome, Is.EqualTo("CancelledOrNotOwned"));
            }
        }
        [Test]
        public void CapturedPurchaseButton_RealPanelUpPurchasesExactlyOnceWithoutTapping()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                using (var panel = new InputPanel(run))
                {
                    var button = panel.Element<UnityEngine.UIElements.Button>("buy-automation-0001");
                    UnityEngine.Vector2 point = button.worldBound.center;
                    panel.Send(UnityEngine.EventType.MouseDown, button, point);
                    Assert.That(UnityEngine.UIElements.PointerCaptureHelper.HasPointerCapture(button, 0), Is.True);
                    panel.Send(UnityEngine.EventType.MouseUp, button, point);
                    Assert.That(run.Current.Gameplay.State.Automations[0].Owned.ToString(), Is.EqualTo("1"));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("10"));
                    Assert.That(panel.View.PointerUpCount, Is.EqualTo(1));
                }
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void CapturedScrollViewportUp_ReleasesTheFirstPointerLockBeforeTheNextTap(bool contentContainer)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new InputPanel(run))
            {
                var info = panel.Element<UnityEngine.UIElements.Label>("info-automation-0001");
                var scroll = panel.Element<UnityEngine.UIElements.ScrollView>("player-bottom");
                UnityEngine.Vector2 point = info.worldBound.center;
                panel.Send(UnityEngine.EventType.MouseDown, info, point);
                var target = contentContainer ? scroll.contentContainer : scroll.contentViewport;
                UnityEngine.UIElements.PointerCaptureHelper.CapturePointer(target, 0);
                panel.Send(UnityEngine.EventType.MouseUp, target, point);
                Assert.That(panel.View.PointerUpCount, Is.EqualTo(1), "Scroll Up must be observed even if ScrollView releases capture first.");
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                UnityEngine.UIElements.PointerCaptureHelper.ReleasePointer(target, 0);
                var tap = panel.Element<UnityEngine.UIElements.VisualElement>("player-tap");
                point = tap.worldBound.center;
                panel.Send(UnityEngine.EventType.MouseDown, tap, point);
                Assert.That(panel.Controller.IsPressed, Is.True, "Old scroll capture-out must not cancel the new central Down.");
                panel.Send(UnityEngine.EventType.MouseUp, tap, point);
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(panel.View.PointerUpCount, Is.EqualTo(2));
            }
        }
        [TestCase(null, false)]
        [TestCase("automation-0001", false)]
        [TestCase("tap", true)]
        public void CaptureOut_OnlyCancelsTheActionThatActuallyLostCapture(string lostAction, bool cancelled)
        {
            using (var run = new ProductDomainTestData())
            using (var ui = Attach(run, new View()))
            {
                ui.Down(1, 0, 0, "tap");
                ui.CaptureLost(1, lostAction);
                var result = ui.Up(1, 0, 0, "tap");
                if (cancelled) { Assert.That(result, Is.Null); }
                else { GameSessionTestData.Success(result); }
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(cancelled ? ExactValue.Zero : ExactValue.One));
            }
        }
        [TestCase("morak-player")]
        [TestCase("row-automation-0001")]
        [TestCase("buy-automation-0002")]
        [TestCase("info-automation-0003")]
        public void MissingAuthoredElement_RejectsBindingAndNeverSynthesizesAReplacement(string name)
        {
            using (var run = new ProductDomainTestData())
            {
                var host = AuthoredTree();
                var element = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(host, name);
                element.RemoveFromHierarchy(); var before = run.Current;
                Assert.Throws<InvalidOperationException>(() => new PlayerGameplayView(host, run.Product.Definition.Policy));
                Assert.That(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(host, name), Is.Null);
                Assert.That(run.Current, Is.SameAs(before));
            }
        }
        [Test]
        public void DisposeAndRebind_KeepTheSameAuthoredTreeAndRows()
        {
            using (var run = new ProductDomainTestData())
            {
                var host = AuthoredTree();
                var root = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(host, "morak-player");
                var button = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "buy-automation-0001");
                var first = new PlayerGameplayView(host, run.Product.Definition.Policy); first.Dispose(); first.Dispose();
                Assert.That(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.VisualElement>(host, "morak-player"), Is.SameAs(root));
                using (var next = new PlayerGameplayView(host, run.Product.Definition.Policy))
                using (var ui = AttachToUnityTree(run, next))
                {
                    // No live panel in this test: drive the controller directly, as in the exact-affordability test.
                    GameSessionTestData.Success(Gesture(ui));
                    Assert.That(next.Root, Is.SameAs(root));
                    Assert.That(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(root, "buy-automation-0001"), Is.SameAs(button));
                }
            }
        }
    }
}
