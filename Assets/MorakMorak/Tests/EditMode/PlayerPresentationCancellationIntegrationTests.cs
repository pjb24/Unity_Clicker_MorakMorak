using System.Reflection;
using MorakMorak.Contracts;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPresentationCancellationIntegrationTests
    {
        private static GameSessionResult Tap(PlayerGameplayPresentation owner, int pointer = 9)
        {
            owner.Controller.Down(pointer, 10, 10, "tap");
            return owner.Controller.Up(pointer, 10, 10, "tap",
                PlayerEffectPosition.Capture(new Vector2(100, 100), new Rect(0, 0, 400, 400), new Vector2(10, 10), new Rect(0, 0, 40, 40)));
        }
        private static IPlayerThemeEffectFeedback Feedback(PlayerGameplayPresentation owner)
        {
            // Borrow the existing input port to replay an actual past publication, never a raw lease/asset.
            var field = typeof(PlayerGameplayController).GetField("_effects", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null); var port = field.GetValue(owner.Controller) as IPlayerThemeEffectFeedback;
            Assert.That(port, Is.Not.Null); return port;
        }
        private static void OtherGate(PlayerGameplayPresentation owner, string gate, bool blocked)
        {
            if (gate == "pause") { owner.Controller.SetApplicationPaused(blocked); }
            else { owner.View.SetModalBlocked(blocked); }
        }
        [TestCase("pause", true)]
        [TestCase("pause", false)]
        [TestCase("modal", true)]
        [TestCase("modal", false)]
        public void OverlappingGates_PartialRestoreCannotReopenEffectsOrReplayConsumedInput(string gate, bool restoreFocusFirst)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var owner = f.Publish(); var first = Tap(owner); GameSessionTestData.Success(first);
                Assert.That(first.InputPublished, Is.True); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                var port = Feedback(owner);
                var original = new ThemeEffectRequest(first.Current.Gameplay.State.Stamp, owner.Generation, 1, "tap", null,
                    ExactValue.One, ExactValue.Zero, ExactValue.Zero);
                owner.Controller.SetApplicationFocused(false); OtherGate(owner, gate, true);
                Assert.That(f.Effects[0][0].activeSelf, Is.False);
                if (restoreFocusFirst) { owner.Controller.SetApplicationFocused(true); }
                else { OtherGate(owner, gate, false); }
                Assert.That(port.Generation, Is.EqualTo(-1), "The other closed gate must still block presentation.");
                int reads = f.Clock.Reads; port.PublishedSuccess(original);
                Assert.That(f.Clock.Reads, Is.EqualTo(reads)); Assert.That(f.Effects[0][0].activeSelf, Is.False);

                var during = Tap(owner);
                bool gameInputAllowed = gate == "pause" || !restoreFocusFirst;
                if (gameInputAllowed)
                { GameSessionTestData.Success(during); Assert.That(during.InputPublished, Is.True); }
                else { Assert.That(during, Is.Null); }
                // Application presentation gates are distinct from session gameplay suspension.
                // Modal blocks controller admission; focus/pause here block the effect port only.
                Assert.That(f.Effects[0][0].activeSelf, Is.False); Assert.That(f.Clock.Reads, Is.EqualTo(reads));
                long partialCount = gameInputAllowed ? 2 : 1;
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo(partialCount.ToString()));

                if (restoreFocusFirst) { OtherGate(owner, gate, false); }
                else { owner.Controller.SetApplicationFocused(true); }
                Assert.That(port.Generation, Is.EqualTo(owner.Generation));
                port.PublishedSuccess(original); Assert.That(f.Effects[0][0].activeSelf, Is.False);
                Assert.That(owner.Controller.Up(9, 10, 10, "tap"), Is.Null);
                Assert.That(f.Clock.Reads, Is.EqualTo(reads));
                GameSessionTestData.Success(Tap(owner)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                port.PublishedSuccess(original); Assert.That(f.Effects[0][0].activeSelf, Is.True, "A stale token cannot cancel fresh feedback.");
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo((partialCount + 1).ToString()));
            }
        }
        [TestCase("anchor-local")]
        [TestCase("panel-local")]
        public void OldAdvanceReturnsAfterSameSlotHandoff_NewGenerationAndDeadlineRemainOwned(string space)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            {
                var old = f.Publish(f.Source(space: space), f.Bindings(space: space));
                GameSessionTestData.Success(Tap(old)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                old.Controller.Down(77, 10, 10, "tap");
                int handoffs = 0; PlayerGameplayPresentation current = null; f.Clock.Counter = 500;
                f.Clock.OnRead = () =>
                {
                    // Clear the callback before nested admission reads the same injected clock.
                    f.Clock.OnRead = null; handoffs++;
                    old.Dispose(); Assert.That(f.Effects[0][0].activeSelf, Is.False); Assert.That(old.Media.IsValid, Is.False);
                    current = f.Publish(f.Source(space: space), f.Bindings(space: space), 2);
                    GameSessionTestData.Success(Tap(current)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                };
                old.Controller.AdvancePresentation(); // The old coordinator is still on the stack during the callback above.
                Assert.That(handoffs, Is.EqualTo(1)); Assert.That(current, Is.Not.Null); Assert.That(old.IsClosed, Is.True);
                Assert.That(current.IsPublished && current.IsValidFor(f.Run.Current.Gameplay.State.Stamp), Is.True);
                Assert.That(current.Generation, Is.EqualTo(2)); Assert.That(current.Media.IsValid, Is.True);
                Assert.That(f.Objects[0].activeSelf && f.Effects[0][0].activeSelf, Is.True);
                Assert.That(f.Root.Q<TemplateContainer>("tap-Warm").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(current.CleanupError, Is.Null);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));

                int reads = f.Clock.Reads;
                Assert.That(old.Controller.Up(77, 10, 10, "tap"), Is.Null);
                old.Controller.SetApplicationFocused(false); old.Controller.SetApplicationPaused(true);
                old.Controller.Cancel(); old.Controller.AdvancePresentation(); old.Dispose();
                Assert.That(f.Clock.Reads, Is.EqualTo(reads)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                f.Clock.Counter = 1499; current.Controller.AdvancePresentation(); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                f.Clock.Counter = 1500; current.Controller.AdvancePresentation(); Assert.That(f.Effects[0][0].activeSelf, Is.False);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));
                GameSessionTestData.Success(Tap(current)); Assert.That(f.Effects[0][0].activeSelf, Is.True);
                Assert.That(f.Run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("3"));
            }
        }
    }
}
