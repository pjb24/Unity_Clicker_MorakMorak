using MorakMorak.Contracts;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerGameplayHostLifetimeTests
    {
        [TestCase("disable")]
        [TestCase("root")]
        [TestCase("product")]
        [TestCase("retry")]
        public void PublishedHost_RebindPreservesProgressRetiresOldInputAndPublishesOneFreshCommand(string change)
        {
            using (var f = new PlayerGameplayPresentationTests.Fixture())
            using (var other = new PlayerGameplayPresentationTests.Fixture())
            using (var rig = new PlayerGameplayHostBindingTests.HostRig(f))
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(f.Run.TapAt(0)); }
                GameSessionTestData.Success(f.Run.Buy());
                rig.Frame(); f.Layout();
                var old = rig.Owner;
                Assert.That(old.IsPublished, Is.True);
                Assert.That(old.Generation, Is.EqualTo(1));
                var authored = f.Root.Q<VisualElement>("morak-player");
                old.Controller.Down(99, 10, 10, "tap");
                Assert.That(old.Controller.IsPressed, Is.True);
                var before = f.Run.Current;
                var otherBefore = other.Run.Current;
                int reads = f.Run.Inputs.Clock.Reads, utcReads = f.Run.Inputs.Clock.UtcReads;
                if (change == "disable")
                {
                    rig.Disable();
                    rig.Frame();
                    Assert.That(rig.Owner, Is.Null);
                    Assert.That(old.IsClosed, Is.True);
                    rig.Host.enabled = true;
                }
                if (change == "retry") { rig.Host.RetryPresentationBinding(); }
                var run = change == "product" ? other.Run : f.Run;
                var root = change == "root" ? other.Root : f.Root;
                rig.Frame(run, root); f.Layout(); other.Layout();
                var current = rig.Owner;
                Assert.That(current, Is.Not.Null);
                Assert.That(current, Is.Not.SameAs(old));
                Assert.That(current.IsPublished, Is.True);
                Assert.That(current.Generation, Is.EqualTo(2));
                Assert.That(rig.Host.LastError, Is.Null);
                Assert.That(old.IsClosed, Is.True);
                Assert.That(old.Media.IsValid, Is.False);
                Assert.That(old.Controller.Up(99, 10, 10, "tap"), Is.Null);
                old.Controller.Refresh(); old.Controller.AdvancePresentation(); old.Dispose();
                Assert.That(f.Run.Current, Is.SameAs(before));
                Assert.That(other.Run.Current, Is.SameAs(otherBefore));
                Assert.That(f.Run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(f.Run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                Assert.That(f.Run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                Assert.That(f.Run.Current.Gameplay.State.Automations[0].Owned.ToString(), Is.EqualTo("1"));
                Assert.That(f.Root.Q<VisualElement>("morak-player"), Is.SameAs(authored));
                if (change == "root")
                {
                    // The old tree stays attached, so stale event subscriptions would be observable.
                    PlayerGameplayHostBindingTests.Tap(f.Root);
                    Assert.That(f.Run.Current, Is.SameAs(before));
                }
                PlayerGameplayHostBindingTests.Tap(root);
                Assert.That(current.View.LastPointerOutcome, Is.EqualTo("InputPublished"));
                Assert.That(current.View.PointerDownCount, Is.EqualTo(1));
                Assert.That(current.View.PointerUpCount, Is.EqualTo(1));
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo(change == "product" ? "1" : "11"));
                if (change == "product") { Assert.That(f.Run.Current, Is.SameAs(before)); }
                else { Assert.That(other.Run.Current, Is.SameAs(otherBefore)); }
                var paid = run.Current;
                rig.Frame(run, root); // A stable frame must reuse the same owner/subscription, not silently rebind.
                Assert.That(rig.Owner, Is.SameAs(current));
                Assert.That(run.Current, Is.SameAs(paid));
                Assert.That(old.Controller.Up(99, 10, 10, "tap"), Is.Null);
                Assert.That(current.IsPublished, Is.True);
                LogAssert.NoUnexpectedReceived();
            }
        }
    }
}
