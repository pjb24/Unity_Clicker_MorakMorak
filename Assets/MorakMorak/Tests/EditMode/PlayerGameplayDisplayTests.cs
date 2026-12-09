using System.Numerics;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerGameplayDisplayTests
    {
        [TestCase("10001/1000", false, "10")]
        [TestCase("10", true, "10")]
        [TestCase("9999/1000", true, "9.99")]
        public void AuthoredDisplay_UsesExactAffordabilityAndShowsQuantityEvenWhenDisabled(string price, bool affordable, string displayedPrice)
        {
            using (var run = new ProductDomainTestData(basePrice: price))
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var tree = AuthoredTree();
                using (var view = new PlayerGameplayView(tree, run.Product.Definition.Policy))
                {
                    var before = run.Current;
                    view.Render(run.Read(), true);
                    Assert.That(view.DisplayedBalance, Is.EqualTo("자원  10"));
                    Assert.That(tree.Q<Label>("info-automation-0001").text, Is.EqualTo("자동화 1  보유 0\n가격 " + displayedPrice));
                    Assert.That(tree.Q<Button>("buy-automation-0001").enabledSelf, Is.EqualTo(affordable));
                    Assert.That(tree.Q<Button>("buy-automation-0002").enabledSelf, Is.False);
                    Assert.That(tree.Q<Button>("buy-automation-0003").enabledSelf, Is.False);
                    AssertVisibleQuantities(tree);
                    Assert.That(run.Current, Is.SameAs(before));
                }
            }
        }

        [Test]
        public void AuthoredOneUnitButton_PublishesOnePurchaseAndRefreshesOnlyItsRow()
        {
            using (var run = new ProductDomainTestData())
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
                {
                    var button = panel.Element<Button>("buy-automation-0001");
                    Assert.That(button.text, Is.EqualTo("1개 구매"));
                    Assert.That(button.enabledInHierarchy, Is.True);
                    UnityEngine.Vector2 point = button.worldBound.center;
                    panel.Send(EventType.MouseDown, button, point);
                    panel.Send(EventType.MouseUp, button, point);
                    Assert.That(panel.View.LastPointerOutcome, Is.EqualTo("InputPublished"));
                    Assert.That(panel.View.DisplayedBalance, Is.EqualTo("자원  0"));
                    Assert.That(panel.Element<Label>("info-automation-0001").text, Is.EqualTo("자동화 1  보유 1\n가격 12"));
                    Assert.That(panel.Element<Label>("info-automation-0002").text, Is.EqualTo("자동화 2  보유 0\n가격 100"));
                    Assert.That(panel.Element<Label>("info-automation-0003").text, Is.EqualTo("자동화 3  보유 0\n가격 1 K"));
                    AssertVisibleQuantities(panel.Host);
                    Assert.That(button.enabledSelf, Is.False);
                    Assert.That(run.Current.Gameplay.State.Automations[0].Owned, Is.EqualTo(BigInteger.One));
                    Assert.That(run.Current.Gameplay.State.Automations[0].PurchaseIndex, Is.EqualTo(BigInteger.One));
                    Assert.That(run.Current.Gameplay.Facts.Automations[0].Purchases, Is.EqualTo(BigInteger.One));
                    Assert.That(run.Current.Gameplay.Facts.PurchaseSpent.ToString(), Is.EqualTo("10/1"));
                    Assert.That(run.Current.Gameplay.Facts.TapCount, Is.EqualTo(new BigInteger(10)));
                }
            }
        }

        [TestCase(500, "0/1", "0", false)]
        [TestCase(1000, "1/2", "0.5", true)]
        public void ProductionRateDisplay_DoesNotPromisePayoutBeforeCycleBoundary(long milliseconds, string balance, string displayedBalance, bool affordable)
        {
            using (var run = new ProductDomainTestData(initialKind: 0, production: "1/2", basePrice: "1/2"))
            {
                GameSessionTestData.Success(run.TickAt(milliseconds));
                var tree = AuthoredTree();
                using (var view = new PlayerGameplayView(tree, run.Product.Definition.Policy))
                {
                    view.Render(run.Read(), true);
                    Assert.That(tree.Q<Label>("player-production").text, Is.EqualTo("초당 생산  0.5"));
                    Assert.That(view.DisplayedBalance, Is.EqualTo("자원  " + displayedBalance));
                    Assert.That(tree.Q<Label>("info-automation-0001").text, Is.EqualTo("자동화 1  보유 1\n가격 0.5"));
                    Assert.That(tree.Q<Button>("buy-automation-0001").enabledSelf, Is.EqualTo(affordable));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo(balance));
                    Assert.That(run.Current.Gameplay.Facts.ProductionAcquired.ToString(), Is.EqualTo(balance));
                    AssertVisibleQuantities(tree);
                }
            }
        }

        [TestCase("feature-0007", "0")]
        [TestCase("feature-0008", "10")]
        public void ProductionAndPurchaseGates_DisplayAllowedRateAndRetainVisibleQuantity(string off, string displayedRate)
        {
            using (var run = new ProductDomainTestData(initialKind: 1, quantity: 2, off: off))
            {
                for (int i = 0; i < 10; i++) { GameSessionTestData.Success(run.TapAt(0)); }
                var tree = AuthoredTree();
                using (var view = new PlayerGameplayView(tree, run.Product.Definition.Policy))
                {
                    var query = run.Read();
                    Assert.That(query.DefinitionProductionRate.Value.ToString(), Is.EqualTo("10/1"));
                    view.Render(query, true);
                    Assert.That(tree.Q<Label>("player-production").text, Is.EqualTo("초당 생산  " + displayedRate));
                    Assert.That(tree.Q<Button>("buy-automation-0001").enabledSelf, Is.False);
                    Assert.That(tree.Q<Label>("info-automation-0002").text, Is.EqualTo("자동화 2  보유 2\n가격 100"));
                    AssertVisibleQuantities(tree);
                }
            }
        }

        [Test]
        public void RepeatedQueryAndRefresh_DoNotReadClocksPublishOrConsumeFirstCommandSequence()
        {
            using (var run = new ProductDomainTestData())
            {
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                run.Inputs.Clock.Counter = 10000; // A display refresh must not settle this elapsed interval.
                using (var view = new PlayerGameplayView(AuthoredTree(), run.Product.Definition.Policy))
                using (var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, view))
                {
                    for (int i = 0; i < 4; i++) { view.Render(run.Read(), true); controller.Refresh(); }
                    Assert.That(run.Current, Is.SameAs(before));
                    Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                    Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                    Assert.That(view.DisplayedBalance, Is.EqualTo("자원  0"));
                    run.Inputs.Clock.Counter = 0;
                    GameSessionTestData.Success(ProductCompositionTestData.Tap(run.Product, 0));
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("1/1"));
                    Assert.That(view.DisplayedBalance, Is.EqualTo("자원  1"));
                }
            }
        }

        private static VisualElement AuthoredTree()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
            Assert.That(asset, Is.Not.Null);
            return asset.CloneTree(); // Test-only clone; the product continues binding authored UIDocument elements.
        }

        private static void AssertVisibleQuantities(VisualElement tree)
        {
            foreach (string id in new[] { "automation-0001", "automation-0002", "automation-0003" })
            {
                Assert.That(tree.Q<Button>("buy-" + id).text, Is.EqualTo("1개 구매"), id + " must communicate quantity without hover");
            }
        }
    }
}
