using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerLayoutTests
    {
        [TestCase(280, 384, 64, 160, 160)]
        [TestCase(360, 480, 81.28, 202.24, 196.48)]
        [TestCase(360, 640, 110.08, 272.64, 257.28)]
        [TestCase(360, 750, 129.88, 321.04, 299.08)]
        public void PolicyLayout_MatchesIndependentPhaseOneExamples(double width, double height, double top, double center, double bottom)
        {
            var policy = PrototypePolicyTestData.Valid();
            var layout = new PlayerLayout(policy, width, height);
            Assert.That(layout.IsSupported, Is.True);
            Assert.That(layout.Top, Is.EqualTo(top).Within(0.000001));
            Assert.That(layout.Center, Is.EqualTo(center).Within(0.000001));
            Assert.That(layout.Bottom, Is.EqualTo(bottom).Within(0.000001));
            Assert.That(layout.Top + layout.Center + layout.Bottom, Is.EqualTo(height).Within(0.000001));
        }
        [TestCase(279, 640)]
        [TestCase(360, 383)]
        [TestCase(0, 0)]
        [TestCase(-1, 640)]
        public void BelowMinimum_BlocksInsteadOfOverlapping(double width, double height)
        {
            var layout = new PlayerLayout(PrototypePolicyTestData.Valid(), width, height);
            Assert.That(layout.IsSupported, Is.False);
            Assert.That(layout.Top + layout.Center + layout.Bottom, Is.Zero);
        }
    }
}
