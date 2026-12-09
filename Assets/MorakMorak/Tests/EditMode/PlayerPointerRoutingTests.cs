using MorakMorak.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPointerRoutingTests
    {
        [TestCase(1)]
        [TestCase(2)]
        public void SecondaryMouseUp_KeepsPrimaryCaptureAndAllowsExactlyOnePrimaryAward(int button)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                var tap = panel.Element<VisualElement>("player-tap");
                Vector2 point = tap.worldBound.center;
                try
                {
                    panel.Send(EventType.MouseDown, tap, point);
                    Assert.That(PointerCaptureHelper.HasPointerCapture(tap, 0), Is.True);
                    SendSecondary(panel, EventType.MouseDown, button, tap, point);
                    Assert.That(panel.View.PointerDownCount, Is.EqualTo(2), "Captured secondary Down must be routed exactly once.");
                    var before = run.Current;
                    int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                    SendSecondary(panel, EventType.MouseUp, button, tap, point);
                    Assert.That(PointerCaptureHelper.HasPointerCapture(tap, 0), Is.True,
                        "Secondary buttons share pointer0 but do not own its primary capture.");
                    Assert.That(panel.Controller.IsPressed, Is.True);
                    Assert.That(run.Current, Is.SameAs(before));
                    Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                    Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(PointerCaptureHelper.HasPointerCapture(tap, 0), Is.False);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    var paid = run.Current;
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current, Is.SameAs(paid), "A duplicate primary Up cannot publish again.");
                }
                finally { SendSecondary(panel, EventType.MouseUp, button, tap, point); }
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        public void PrimaryMouseUp_WithSecondaryStillHeldLocksOutNewGestureUntilAllButtonsRelease(int button)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                var tap = panel.Element<VisualElement>("player-tap");
                Vector2 point = tap.worldBound.center;
                try
                {
                    panel.Send(EventType.MouseDown, tap, point);
                    SendSecondary(panel, EventType.MouseDown, button, tap, point);
                    Assert.That(panel.View.PointerDownCount, Is.EqualTo(2), "The held secondary button must reach the pointer model.");
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    var paid = run.Current;
                    panel.Send(EventType.MouseDown, tap, point);
                    Assert.That(panel.Controller.IsPressed, Is.False);
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current, Is.SameAs(paid));
                    SendSecondary(panel, EventType.MouseUp, button, tap, point);
                    panel.Send(EventType.MouseDown, tap, point);
                    Assert.That(panel.Controller.IsPressed, Is.True);
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("2/1"));
                    Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("2"));
                }
                finally { SendSecondary(panel, EventType.MouseUp, button, tap, point); }
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CapturedPointerCancel_RejectsLateUpAndReleasesAllButtonsBeforeFreshTap(int button)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                var tap = panel.Element<VisualElement>("player-tap");
                Vector2 point = tap.worldBound.center;
                try
                {
                    panel.Send(EventType.MouseDown, tap, point);
                    Assert.That(PointerCaptureHelper.HasPointerCapture(tap, 0), Is.True);
                    if (button != 0) { SendSecondary(panel, EventType.MouseDown, button, tap, point); }
                    var before = run.Current;
                    int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                    var source = new Event { type = EventType.MouseUp, button = 0, mousePosition = point };
                    using (var evt = PointerCancelEvent.GetPooled(source))
                    {
                        Assert.That(evt.pointerId, Is.EqualTo(0));
                        evt.target = tap; panel.Host.SendEvent(evt);
                    }
                    Assert.That(panel.Controller.IsPressed, Is.False);
                    Assert.That(PointerCaptureHelper.HasPointerCapture(tap, 0), Is.False);
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current, Is.SameAs(before));
                    Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                    Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                    panel.Send(EventType.MouseDown, tap, point);
                    panel.Send(EventType.MouseUp, tap, point);
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                }
                finally { if (button != 0) { SendSecondary(panel, EventType.MouseUp, button, tap, point); } }
            }
        }

        private static void SendSecondary(PlayerGameplayControllerTests.InputPanel panel, EventType type, int button, VisualElement target, Vector2 point)
        {
            // These are real pooled Editor mouse events, not Android touch-provider evidence.
            var source = new Event { type = type, button = button, mousePosition = point };
            if (type == EventType.MouseDown)
            {
                using (var evt = PointerDownEvent.GetPooled(source)) { evt.target = target; panel.Host.SendEvent(evt); }
            }
            else
            {
                using (var evt = PointerUpEvent.GetPooled(source)) { evt.target = target; panel.Host.SendEvent(evt); }
            }
        }
    }
}
