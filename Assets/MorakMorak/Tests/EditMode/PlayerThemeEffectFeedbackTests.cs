using System;
using System.Collections.Generic;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerThemeEffectFeedbackTests
    {
        private sealed class Effects : IPlayerThemeEffectFeedback
        {
            internal long CurrentGeneration = 7;
            internal string Space = "panel-local";
            internal string Failure;
            internal Action OnSpace, OnPlay, OnGeneration;
            internal readonly List<ThemeEffectRequest> Requests = new List<ThemeEffectRequest>();
            public long Generation
            { get { if (OnGeneration != null) { OnGeneration(); } if (Failure == "generation") { throw new InvalidOperationException(); } return CurrentGeneration; } }
            public string GetSpace(string action)
            {
                Assert.That(action == "tap" || action == "purchase", Is.True);
                if (OnSpace != null) { OnSpace(); }
                if (Failure == "space") { throw new InvalidOperationException(); } return Space;
            }
            public void PublishedSuccess(ThemeEffectRequest request)
            { Requests.Add(request); if (OnPlay != null) { OnPlay(); } if (Failure == "output") { throw new InvalidOperationException(); } }
        }
        private sealed class View : IPlayerGameplayView
        {
            internal int Successes;
            internal Action OnSuccess;
            internal bool Throw;
            public void Render(GameplayQuerySnapshot query, bool running) { }
            public void SetPressed(string action) { }
            public void ShowSuccess(string action, ExactValue amount)
            { Successes++; if (OnSuccess != null) { OnSuccess(); } if (Throw) { throw new InvalidOperationException(); } }
            public void ShowDiagnostic(FeatureDiagnostic diagnostic) { }
            public void CancelFeedback() { }
        }
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Plays, Releases;
            internal bool Throw;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            { return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this)); }
            private sealed class Lease : IUnityPresentationFeedback
            {
                private readonly Audio _owner;
                private bool _closed;
                internal Lease(Audio owner) { _owner = owner; }
                public bool IsValid { get { return !_closed; } }
                public void Play() { _owner.Plays++; if (_owner.Throw) { throw new InvalidOperationException(); } }
                public void Dispose() { if (!_closed) { _closed = true; _owner.Releases++; } }
            }
        }
        private static PlayerEffectPosition Position()
        { return PlayerEffectPosition.Capture(new Vector2(100, 300), new Rect(0, 0, 400, 400), new Vector2(20, 10), new Rect(0, 0, 40, 40)); }
        private static PlayerGameplayController Attach(ProductDomainTestData run, View view, Effects effects, PlayerThemeMedia media = null)
        { return new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, view, media, effects); }
        private static GameSessionResult Gesture(PlayerGameplayController controller, string action = "tap", PlayerEffectPosition position = null)
        { controller.Down(1, 100, 300, action); return controller.Up(1, 100, 300, action, position ?? Position()); }

        [TestCase("tap", "panel-local", "1/4", "3/4")]
        [TestCase("tap", "anchor-local", "1/2", "3/4")]
        [TestCase("automation-0001", "panel-local", "1/4", "3/4")]
        [TestCase("automation-0001", "anchor-local", "1/2", "3/4")]
        public void PublishedInput_CarriesExactAmountContentStampSequenceGenerationAndSpace(string action, string space, string x, string y)
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var effects = new Effects { Space = space }; var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    var result = Gesture(controller, action); GameSessionTestData.Success(result); Assert.That(result.InputPublished, Is.True);
                    Assert.That(effects.Requests.Count, Is.EqualTo(1)); var request = effects.Requests[0];
                    Assert.That(request.Action, Is.EqualTo(action == "tap" ? "tap" : "purchase"));
                    Assert.That(request.ContentId, Is.EqualTo(action == "tap" ? null : action));
                    Assert.That(request.Amount.ToString(), Is.EqualTo(action == "tap" ? "1/1" : "10/1"));
                    Assert.That(request.Stamp, Is.SameAs(result.Current.Gameplay.State.Stamp));
                    Assert.That(request.Generation, Is.EqualTo(7)); Assert.That(request.Sequence, Is.EqualTo(1));
                    Assert.That(request.LocalX.ToString(), Is.EqualTo(x)); Assert.That(request.LocalY.ToString(), Is.EqualTo(y));
                    Assert.That(controller.Up(1, 100, 300, action, Position()), Is.Null); Assert.That(effects.Requests.Count, Is.EqualTo(1));
                }
            }
        }
        [TestCase("blocked")]
        [TestCase("drag")]
        [TestCase("information")]
        [TestCase("secondary")]
        [TestCase("cancel")]
        [TestCase("release")]
        [TestCase("purchase")]
        [TestCase("feature")]
        public void RejectedUnpublishedOrCancelledInput_NeverRequestsEffects(string mode)
        {
            using (var run = new ProductDomainTestData(off: mode == "feature" ? "feature-0006" : null))
            {
                var effects = new Effects(); var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    string action = mode == "purchase" ? "automation-0001" : "tap";
                    if (mode == "blocked") { controller.SetBlocked(true); }
                    controller.Down(1, 100, 300, mode == "information" ? null : action, mode != "secondary");
                    if (mode == "drag") { controller.Move(1, 100, 1000, action); }
                    if (mode == "cancel") { controller.Cancel(); }
                    if (mode == "release") { controller.Release(1); }
                    var result = controller.Up(1, 100, 300, action, Position());
                    Assert.That(result == null || !result.IsSuccessful || !result.InputPublished, Is.True);
                    Assert.That(effects.Requests, Is.Empty); Assert.That(view.Successes, Is.Zero);
                }
            }
        }
        [Test]
        public void ProductionAndRefresh_DoNotCreateSuccessRequests()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            {
                var effects = new Effects(); using (var controller = Attach(run, new View(), effects))
                {
                    GameSessionTestData.Success(run.TickAt(1000)); controller.Refresh(); controller.Refresh();
                    Assert.That(effects.Requests, Is.Empty);
                }
            }
        }
        [Test]
        public void FailedPurchaseAfterPublishedSettlement_DoesNotTurnProductionIntoInputFeedback()
        {
            using (var run = new ProductDomainTestData(initialKind: 0, basePrice: "1000"))
            {
                var effects = new Effects(); var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    run.Inputs.Clock.Counter = 1000;
                    var result = Gesture(controller, "automation-0001");
                    GameSessionTestData.Error(result, "InsufficientResource"); Assert.That(result.InputPublished, Is.False);
                    Assert.That(result.SettlementRevision, Is.GreaterThan(result.EntryRevision));
                    Assert.That(run.Current.Gameplay.State.Balance.Numerator.Sign, Is.GreaterThan(0));
                    Assert.That(effects.Requests, Is.Empty); Assert.That(view.Successes, Is.Zero);
                }
            }
        }
        [Test]
        public void AlternatingActions_ShareOneIncreasingSequenceAndPublishedRevisionOrder()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 9; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var effects = new Effects(); using (var controller = Attach(run, new View(), effects))
                {
                    GameSessionTestData.Success(Gesture(controller)); GameSessionTestData.Success(Gesture(controller));
                    GameSessionTestData.Success(Gesture(controller, "automation-0001"));
                    Assert.That(effects.Requests.Count, Is.EqualTo(3));
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.That(effects.Requests[i].Sequence, Is.EqualTo(i + 1));
                        if (i > 0) { Assert.That(effects.Requests[i].Stamp.Revision, Is.GreaterThan(effects.Requests[i - 1].Stamp.Revision)); }
                    }
                    Assert.That(effects.Requests[2].Action, Is.EqualTo("purchase"));
                    Assert.That(effects.Requests[2].Amount.ToString(), Is.EqualTo("10/1"));
                }
            }
        }
        [TestCase("down")]
        [TestCase("success")]
        [TestCase("space")]
        public void PublicationGenerationChange_DropsOldGestureWithoutUndoingGameSuccess(string when)
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    controller.Down(1, 100, 300, "tap");
                    if (when == "down") { effects.CurrentGeneration++; }
                    if (when == "success") { view.OnSuccess = () => effects.CurrentGeneration++; }
                    if (when == "space") { effects.OnSpace = () => effects.CurrentGeneration++; }
                    GameSessionTestData.Success(controller.Up(1, 100, 300, "tap", Position()));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One)); Assert.That(effects.Requests, Is.Empty);
                }
            }
        }
        [TestCase("null-position")]
        [TestCase("invalid-space")]
        [TestCase("undeclared")]
        [TestCase("unpublished")]
        public void MissingCoordinatesOrUnconfiguredView_DoesNotBlockSuccessfulCommand(string mode)
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); var view = new View();
                if (mode == "invalid-space") { effects.Space = "unknown"; }
                if (mode == "undeclared") { effects.Space = null; }
                if (mode == "unpublished") { effects.CurrentGeneration = -1; }
                using (var controller = Attach(run, view, effects))
                {
                    controller.Down(1, 100, 300, "tap");
                    GameSessionTestData.Success(controller.Up(1, 100, 300, "tap", mode == "null-position" ? null : Position()));
                    Assert.That(view.Successes, Is.EqualTo(1)); Assert.That(effects.Requests, Is.Empty);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                }
            }
        }
        [TestCase("output")]
        [TestCase("space")]
        [TestCase("generation")]
        public void EffectPortException_PreservesSuccessAndCannotReplayTheInput(string failure)
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    controller.Down(1, 100, 300, "tap"); effects.Failure = failure;
                    GameSessionTestData.Success(controller.Up(1, 100, 300, "tap", Position()));
                    Assert.That(view.Successes, Is.EqualTo(1)); Assert.That(controller.LastDiagnostic.Code, Is.EqualTo("PlayerSuccessFeedbackFailed"));
                    Assert.That(controller.Up(1, 100, 300, "tap", Position()), Is.Null);
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
                    effects.Failure = null; GameSessionTestData.Success(Gesture(controller));
                    Assert.That(effects.Requests[effects.Requests.Count - 1].Sequence, Is.EqualTo(2));
                }
            }
        }
        [Test]
        public void GenerationReadFailureOnDown_DoesNotCancelTheGameGesture()
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects { Failure = "generation" }; var view = new View();
                using (var controller = Attach(run, view, effects))
                { GameSessionTestData.Success(Gesture(controller)); Assert.That(view.Successes, Is.EqualTo(1)); Assert.That(effects.Requests, Is.Empty); }
            }
        }
        [TestCase("view")]
        [TestCase("audio")]
        [TestCase("effect")]
        public void IndependentFeedbackExceptions_DoNotSkipOtherFeedbackOrReplayGameCommand(string failure)
        {
            using (var run = new ProductDomainTestData())
            {
                const string root = "Assets/MorakMorak/Art/ThemeMedia/";
                var audio = new Audio { Throw = failure == "audio" }; var view = new View { Throw = failure == "view" };
                var effects = new Effects { Failure = failure == "effect" ? "output" : null };
                using (var media = GameplayModelTestData.Valid(PlayerThemeMediaLoader.Prepare(run.Product,
                    AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/warm.json"),
                    new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0001.json") },
                    new[] { AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "warm-catalog.asset") }, audio)))
                using (var controller = Attach(run, view, effects, media))
                {
                    GameSessionTestData.Success(Gesture(controller)); Assert.That(view.Successes, Is.EqualTo(1));
                    Assert.That(audio.Plays, Is.EqualTo(1)); Assert.That(effects.Requests.Count, Is.EqualTo(1));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    Assert.That(controller.LastDiagnostic.Code, Is.EqualTo("PlayerSuccessFeedbackFailed"));
                    Assert.That(controller.Up(1, 100, 300, "tap", Position()), Is.Null);
                }
                Assert.That(audio.Releases, Is.EqualTo(1));
            }
        }
        [TestCase("cancel")]
        [TestCase("block")]
        [TestCase("dispose")]
        public void RetirementDuringOtherFeedback_StopsLateEffectDelivery(string mode)
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); var view = new View();
                using (var controller = Attach(run, view, effects))
                {
                    view.OnSuccess = () =>
                    {
                        if (mode == "cancel") { controller.Cancel(); }
                        if (mode == "block") { controller.SetBlocked(true); controller.SetBlocked(false); }
                        if (mode == "dispose") { controller.Dispose(); }
                    };
                    GameSessionTestData.Success(Gesture(controller)); Assert.That(effects.Requests, Is.Empty);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                }
            }
        }
        [Test]
        public void ReentrantEffectCallback_CannotDispatchOrReplayTheConsumedCommand()
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); using (var controller = Attach(run, new View(), effects))
                {
                    effects.OnPlay = () => Assert.That(Gesture(controller), Is.Null);
                    GameSessionTestData.Success(Gesture(controller)); Assert.That(effects.Requests.Count, Is.EqualTo(1));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                }
            }
        }
        [TestCase(1)]
        [TestCase(2)]
        public void GenerationGetterCancelsBeforeDelivery_EvenWhenItReturnsTheSameGeneration(int read)
        {
            using (var run = new ProductDomainTestData())
            {
                var effects = new Effects(); using (var controller = Attach(run, new View(), effects))
                {
                    controller.Down(1, 100, 300, "tap"); int calls = 0;
                    effects.OnGeneration = () => { if (++calls == read) { controller.Cancel(); } };
                    GameSessionTestData.Success(controller.Up(1, 100, 300, "tap", Position()));
                    Assert.That(effects.Requests, Is.Empty); Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                }
            }
        }
        [TestCase("tap", "panel-local")]
        [TestCase("tap", "anchor-local")]
        [TestCase("automation-0001", "anchor-local")]
        public void AuthoredPanelPointerUp_UsesPanelOrClickedInputSlotCoordinates(string action, string space)
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var effects = new Effects { Space = space };
                using (var panel = new PlayerGameplayControllerTests.InputPanel(run, effects))
                {
                    var slot = action == "tap" ? panel.Element<VisualElement>("player-tap") : panel.Element<Button>("buy-" + action);
                    var point = slot.LocalToWorld(new Vector2(slot.layout.width / 4, slot.layout.height / 4));
                    ExactValue x, y; var captured = panel.View.CaptureEffectPosition(action, point);
                    Assert.That(captured, Is.Not.Null); Assert.That(captured.TryGet(space, out x, out y), Is.True);
                    panel.Send(EventType.MouseDown, slot, point); panel.Send(EventType.MouseUp, slot, point);
                    Assert.That(panel.View.LastPointerOutcome, Is.EqualTo("InputPublished")); Assert.That(effects.Requests.Count, Is.EqualTo(1));
                    Assert.That(effects.Requests[0].LocalX, Is.EqualTo(x)); Assert.That(effects.Requests[0].LocalY, Is.EqualTo(y));
                    if (space == "anchor-local")
                    { Assert.That((double)x.Numerator / (double)x.Denominator, Is.EqualTo(0.25).Within(0.00001)); Assert.That((double)y.Numerator / (double)y.Denominator, Is.EqualTo(0.75).Within(0.00001)); }
                    else
                    {
                        Rect bounds = panel.Host.panel.visualTree.worldBound;
                        Assert.That((double)y.Numerator / (double)y.Denominator, Is.EqualTo((point.y - bounds.y) / bounds.height).Within(0.00001));
                    }
                }
            }
        }
        [TestCase("zero")]
        [TestCase("nan")]
        [TestCase("infinity")]
        [TestCase("outside")]
        public void InvalidSlotGeometry_DoesNotInventAnAnchorCoordinate(string mode)
        {
            var rect = new Rect(0, 0, mode == "zero" ? 0 : 40, 40);
            var point = new Vector2(mode == "nan" ? float.NaN : mode == "infinity" ? float.PositiveInfinity : mode == "outside" ? 41 : 20, 10);
            var position = PlayerEffectPosition.Capture(new Vector2(100, 300), new Rect(0, 0, 400, 400), point, rect);
            ExactValue x, y; Assert.That(position.TryGet("anchor-local", out x, out y), Is.False);
            Assert.That(position.TryGet("panel-local", out x, out y), Is.True);
        }
        [Test]
        public void InvalidPanelGeometry_DoesNotInvalidateIndependentAnchorCoordinates()
        {
            var position = PlayerEffectPosition.Capture(new Vector2(100, 300), new Rect(0, 0, 0, 0), new Vector2(20, 10), new Rect(0, 0, 40, 40));
            ExactValue x, y; Assert.That(position.TryGet("panel-local", out x, out y), Is.False);
            Assert.That(position.TryGet("anchor-local", out x, out y), Is.True);
        }
        [TestCase(0, 0)]
        [TestCase(40, 40)]
        public void InclusiveInputEdges_ProduceHalfOpenRequestCoordinates(int x, int y)
        {
            var position = PlayerEffectPosition.Capture(new Vector2(x, y), new Rect(0, 0, 40, 40), new Vector2(x, y), new Rect(0, 0, 40, 40));
            foreach (string space in new[] { "anchor-local", "panel-local" })
            {
                ExactValue localX, localY; Assert.That(position.TryGet(space, out localX, out localY), Is.True);
                Assert.That(localX.Numerator.Sign, Is.GreaterThanOrEqualTo(0)); Assert.That(localX.Numerator < localX.Denominator, Is.True);
                Assert.That(localY.Numerator.Sign, Is.GreaterThanOrEqualTo(0)); Assert.That(localY.Numerator < localY.Denominator, Is.True);
            }
        }
    }
}
