using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPointerModelTests
    {
        [TestCase(0, true)]
        [TestCase(12, true)]
        [TestCase(12.001, false)]
        [TestCase(-12, true)]
        [TestCase(-13, false)]
        public void MaximumDisplacement_UsesInclusiveBoundaryAndStickyCancellation(double distance, bool accepted)
        {
            var input = new PlayerPointerModel(12);
            Assert.That(input.Down(1, 20, 20, "tap", true), Is.True);
            input.Move(1, 20 + distance, 20, "tap");
            Assert.That(input.Up(1, 20, 20, "tap"), Is.EqualTo(accepted ? "tap" : null));
            Assert.That(input.Up(1, 20, 20, "tap"), Is.Null);
        }
        [Test]
        public void DiagonalDistance_UsesSquaredEuclideanDistance()
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, "tap", true);
            input.Move(1, 9, 9, "tap");
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
        }
        [TestCase("tap", null)]
        [TestCase("tap", "automation-0001")]
        [TestCase("automation-0001", "tap")]
        public void LeavingOwnedRegion_CannotBecomeValidByReturning(string start, string outside)
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, start, true);
            input.Move(1, 1, 1, outside);
            Assert.That(input.Up(1, 0, 0, start), Is.Null);
        }
        [TestCase(null, true)]
        [TestCase("tap", false)]
        [TestCase("automation-0001", false)]
        public void InformationOrNonPrimaryPointer_LocksOutOtherPointers(string first, bool primary)
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, first, primary);
            Assert.That(input.Down(2, 0, 0, "tap", true), Is.False);
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
            Assert.That(input.Up(2, 0, 0, "tap"), Is.Null);
            Assert.That(input.Down(3, 0, 0, "tap", true), Is.True);
            Assert.That(input.Up(3, 0, 0, "tap"), Is.EqualTo("tap"));
        }
        [Test]
        public void FirstPointer_RemainsOwnerAndNeverTransfersUntilAllReleased()
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, "tap", true);
            input.Down(2, 0, 0, "tap", true);
            Assert.That(input.Up(1, 0, 0, "tap"), Is.EqualTo("tap"));
            Assert.That(input.Down(3, 0, 0, "tap", true), Is.False);
            Assert.That(input.Up(2, 0, 0, "tap"), Is.Null);
            Assert.That(input.Up(3, 0, 0, "tap"), Is.Null);
            Assert.That(input.HeldCount, Is.Zero);
        }
        [Test]
        public void SecondPointerUp_DoesNotConsumeTheFirstPointer()
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, "tap", true); input.Down(2, 0, 0, "tap", true);
            Assert.That(input.Up(2, 0, 0, "tap"), Is.Null);
            Assert.That(input.Up(1, 0, 0, "tap"), Is.EqualTo("tap"));
        }
        [Test]
        public void HoldDuplicateDownAndUpWithoutDown_DoNotGenerateExtraActions()
        {
            var input = new PlayerPointerModel(12);
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
            input.Down(1, 0, 0, "tap", true);
            Assert.That(input.Down(1, 0, 0, "tap", true), Is.False);
            for (int i = 0; i < 50; i++) { input.Move(1, 0, 0, "tap"); }
            Assert.That(input.Up(1, 0, 0, "tap"), Is.EqualTo("tap"));
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
        }
        [TestCase(false)]
        [TestCase(true)]
        public void CancellationAndReset_RejectOldUpAndPermitANewGesture(bool reset)
        {
            var input = new PlayerPointerModel(12); input.Down(1, 0, 0, "tap", true);
            if (reset) { input.Reset(); } else { input.Cancel(); }
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
            input.Down(1, 0, 0, "automation-0001", true);
            Assert.That(input.Up(1, 0, 0, "automation-0001"), Is.EqualTo("automation-0001"));
        }
        [Test]
        public void InvalidCoordinates_CannotProduceAnAction()
        {
            var input = new PlayerPointerModel(12);
            Assert.That(input.Down(1, double.NaN, 0, "tap", true), Is.False);
            Assert.That(input.Up(1, 0, 0, "tap"), Is.Null);
            input.Down(1, 0, 0, "tap", true);
            Assert.That(input.Up(1, double.PositiveInfinity, 0, "tap"), Is.Null);
        }
    }
}
