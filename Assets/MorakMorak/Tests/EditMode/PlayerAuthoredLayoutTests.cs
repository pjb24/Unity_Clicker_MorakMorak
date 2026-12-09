using System.Reflection;
using MorakMorak.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerAuthoredLayoutTests
    {
        // Actual Yoga/panel bounds may be snapped to the pixel grid. These are logical units, not device pixels.
        private const float GeometryTolerance = 1;

        [TestCase(280, 384, 64, 160, 160)]
        [TestCase(360, 480, 81.28f, 202.24f, 196.48f)]
        [TestCase(360, 640, 110.08f, 272.64f, 257.28f)]
        [TestCase(360, 750, 129.88f, 321.04f, 299.08f)]
        public void AuthoredRegions_FillSupportedPortraitBoundsWithoutOverlap(int width, int height, float topHeight, float tapHeight, float bottomHeight)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                Resize(panel, width, height);
                var root = panel.View.Root;
                var top = panel.Element<VisualElement>("player-top");
                var tap = panel.Element<VisualElement>("player-tap");
                var bottom = panel.Element<ScrollView>("player-bottom");
                Assert.That(panel.View.InputBlocked, Is.False);
                Assert.That(root.layout.width, Is.EqualTo(width).Within(GeometryTolerance));
                Assert.That(root.layout.height, Is.EqualTo(height).Within(GeometryTolerance));
                Assert.That(top.layout.yMin, Is.EqualTo(0).Within(GeometryTolerance));
                Assert.That(top.layout.height, Is.EqualTo(topHeight).Within(GeometryTolerance));
                Assert.That(tap.layout.height, Is.EqualTo(tapHeight).Within(GeometryTolerance));
                Assert.That(bottom.layout.height, Is.EqualTo(bottomHeight).Within(GeometryTolerance));
                Assert.That(tap.layout.yMin, Is.EqualTo(top.layout.yMax).Within(GeometryTolerance));
                Assert.That(bottom.layout.yMin, Is.EqualTo(tap.layout.yMax).Within(GeometryTolerance));
                Assert.That(bottom.layout.yMax, Is.EqualTo(height).Within(GeometryTolerance));
                Contains(root.worldBound, top.worldBound); Contains(root.worldBound, tap.worldBound); Contains(root.worldBound, bottom.worldBound);
                Contains(top.worldBound, panel.Element<Label>("player-balance").worldBound);
                Contains(top.worldBound, panel.Element<Label>("player-production").worldBound);
                for (int i = 1; i <= 3; i++)
                {
                    var row = panel.Element<VisualElement>("row-automation-000" + i);
                    var info = panel.Element<Label>("info-automation-000" + i);
                    var buy = panel.Element<Button>("buy-automation-000" + i);
                    Assert.That(row.layout.height, Is.GreaterThanOrEqualTo(80));
                    AssertTouchTarget(buy);
                    Contains(row.worldBound, info.worldBound); Contains(row.worldBound, buy.worldBound);
                    Assert.That(info.worldBound.xMax, Is.LessThanOrEqualTo(buy.worldBound.xMin + GeometryTolerance));
                    Assert.That(row.worldBound.width, Is.LessThanOrEqualTo(bottom.contentViewport.worldBound.width + GeometryTolerance));
                }
            }
        }

        [TestCase(279, 384)]
        [TestCase(280, 383)]
        public void BelowSupportedBoundary_ShowsCoverAndRejectsInput(int width, int height)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                Resize(panel, width, height);
                var cover = panel.Element<VisualElement>("player-overlay");
                Assert.That(panel.View.InputBlocked, Is.True);
                Assert.That(cover.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Contains(cover.worldBound, panel.View.Root.worldBound);
                panel.Controller.Down(71, 0, 0, "tap");
                Assert.That(panel.Controller.Up(71, 0, 0, "tap"), Is.Null);
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                Resize(panel, 280, 384);
                Assert.That(panel.View.InputBlocked, Is.False);
                Assert.That(cover.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Resize(panel, width, height);
                Assert.That(panel.View.InputBlocked, Is.True);
                Assert.That(cover.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Resize(panel, 280, 384);
                Assert.That(panel.View.InputBlocked, Is.False);
                Assert.That(cover.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            }
        }

        [Test]
        public void MinimumSize_ScrollReachesLastPurchaseWithoutChangingStateOrReadingClocks()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                Resize(panel, 280, 384);
                var scroll = panel.Element<ScrollView>("player-bottom");
                var last = panel.Element<Button>("buy-automation-0003");
                Assert.That(scroll.contentContainer.layout.height, Is.GreaterThan(scroll.contentViewport.layout.height));
                Assert.That(last.worldBound.yMax, Is.GreaterThan(scroll.contentViewport.worldBound.yMax));
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                scroll.ScrollTo(last); Validate(panel.Host);
                Assert.That(scroll.scrollOffset.y, Is.GreaterThan(0));
                Assert.That(scroll.scrollOffset.x, Is.EqualTo(0).Within(GeometryTolerance));
                Contains(scroll.contentViewport.worldBound, last.worldBound);
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
            }
        }

        [Test]
        public void LongEnlargedRow_ExpandsVerticallyAndKeepsPurchaseReachableInsideFooter()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                Resize(panel, 280, 384);
                var row = panel.Element<VisualElement>("row-automation-0001");
                var info = panel.Element<Label>("info-automation-0001");
                var buy = panel.Element<Button>("buy-automation-0001");
                var scroll = panel.Element<ScrollView>("player-bottom");
                // Fixture input stresses the existing authored wrapping rule; it does not replace product UI/styles.
                info.text = "긴 자동화 이름과 보유 수량 정보\n추가 설명과 생산 주기 정보\n길어진 가격과 사용 제한 사유\n추가 안내와 상세 정보\n마지막 정보 줄";
                info.style.fontSize = 24;
                Validate(panel.Host);
                Assert.That(row.layout.height, Is.GreaterThan(80));
                Contains(row.worldBound, info.worldBound); Contains(row.worldBound, buy.worldBound);
                Assert.That(info.worldBound.xMax, Is.LessThanOrEqualTo(buy.worldBound.xMin + GeometryTolerance));
                Assert.That(panel.Element<VisualElement>("row-automation-0002").worldBound.yMin,
                    Is.GreaterThanOrEqualTo(row.worldBound.yMax - GeometryTolerance));
                Assert.That(row.worldBound.width, Is.LessThanOrEqualTo(scroll.contentViewport.worldBound.width + GeometryTolerance));
                AssertTouchTarget(buy);
                scroll.ScrollTo(buy); Validate(panel.Host);
                Contains(scroll.contentViewport.worldBound, buy.worldBound);
                Assert.That(scroll.contentViewport.worldBound.yMin,
                    Is.GreaterThanOrEqualTo(panel.Element<VisualElement>("player-tap").worldBound.yMax - GeometryTolerance));
            }
        }

        [Test]
        public void FeedbackAtMinimumSize_StaysInsideTapAndPreservesRegionBounds()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                Resize(panel, 280, 384);
                var tap = panel.Element<VisualElement>("player-tap");
                var top = panel.Element<VisualElement>("player-top");
                var bottom = panel.Element<ScrollView>("player-bottom");
                Rect tapBefore = tap.worldBound, topBefore = top.worldBound, bottomBefore = bottom.worldBound;
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                panel.View.SetPressed("tap");
                panel.View.ShowSuccess("tap", ExactValue.One);
                Validate(panel.Host);
                var amount = panel.Element<Label>("player-amount");
                Assert.That(amount.text, Is.Not.Empty);
                Assert.That(amount.layout.width, Is.GreaterThan(0));
                Assert.That(amount.layout.height, Is.GreaterThan(0));
                Contains(tap.worldBound, amount.worldBound);
                Contains(tap.worldBound, panel.Element<Label>("player-action").worldBound);
                SameBounds(tapBefore, tap.worldBound); SameBounds(topBefore, top.worldBound); SameBounds(bottomBefore, bottom.worldBound);
                panel.View.CancelFeedback(); Validate(panel.Host);
                Assert.That(amount.text, Is.Empty);
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
            }
        }

        private static void Resize(PlayerGameplayControllerTests.InputPanel panel, int width, int height)
        {
            panel.Host.style.width = width; panel.Host.style.height = height;
            // InputPanel's authored CloneTree container has fixed fixture dimensions; resize it along with the host.
            panel.View.Root.parent.style.width = width; panel.View.Root.parent.style.height = height;
            panel.View.UpdateSafeArea(new Rect(0, 0, width, height));
            Validate(panel.Host);
            // GeometryChanged updates the blocked class after the first style/layout pass.
            // Settle that authored USS change before reading resolvedStyle; no frame wait or product override.
            Validate(panel.Host);
        }
        private static void Validate(VisualElement host)
        {
            var method = host.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(host.panel, null);
        }
        private static void AssertTouchTarget(Button button)
        {
            Assert.That(button.layout.width, Is.GreaterThanOrEqualTo(48));
            Assert.That(button.layout.height, Is.GreaterThanOrEqualTo(48));
        }
        private static void Contains(Rect outer, Rect inner)
        {
            Assert.That(inner.width, Is.GreaterThan(0)); Assert.That(inner.height, Is.GreaterThan(0));
            Assert.That(inner.xMin, Is.GreaterThanOrEqualTo(outer.xMin - GeometryTolerance));
            Assert.That(inner.yMin, Is.GreaterThanOrEqualTo(outer.yMin - GeometryTolerance));
            Assert.That(inner.xMax, Is.LessThanOrEqualTo(outer.xMax + GeometryTolerance));
            Assert.That(inner.yMax, Is.LessThanOrEqualTo(outer.yMax + GeometryTolerance));
        }
        private static void SameBounds(Rect expected, Rect actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(GeometryTolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(GeometryTolerance));
            Assert.That(actual.width, Is.EqualTo(expected.width).Within(GeometryTolerance));
            Assert.That(actual.height, Is.EqualTo(expected.height).Within(GeometryTolerance));
        }
    }
}
