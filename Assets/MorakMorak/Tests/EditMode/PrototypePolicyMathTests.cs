using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypePolicyMathTests
    {
        [TestCase(0, "10/1")]
        [TestCase(1, "12/1")]
        [TestCase(2, "72/5")]
        [TestCase(3, "432/25")]
        public void DefaultPrice_MatchesIndependentFixedFractions(int index, string expected)
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            Assert.That(PrototypePolicyMath.Price(row, index, new NumericBudget()).ToString(), Is.EqualTo(expected));
            Assert.That(row.InitialCount, Is.EqualTo(BigInteger.Zero));
        }

        [Test]
        public void IndependentKindsAndChangedParameters_DoNotUseFixedPricesOrOwnedCount()
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["basePrice"] = "3/2";
            PrototypePolicyTestData.Automation(input)["growthRatio"] = "5/4";
            PrototypePolicyTestData.Automation(input)["initialCount"] = "99";
            PrototypePolicySnapshot policy = PrototypePolicyTestData.Valid(input);
            Assert.That(PrototypePolicyMath.Price(policy.Automations["automation-0001"], 2, new NumericBudget()).ToString(), Is.EqualTo("75/32"));
            Assert.That(PrototypePolicyMath.Price(policy.Automations["automation-0002"], 0, new NumericBudget()).ToString(), Is.EqualTo("100/1"));
        }

        [TestCase(-1L)]
        [TestCase(2147483648L)]
        public void Price_InvalidExponent_IsExplicitFailure(long index)
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Price(row, new BigInteger(index), new NumericBudget())).Code, Is.EqualTo("InvalidPurchaseIndex"));
        }

        [Test]
        public void Price_NumericBoundary_DoesNotFreezeOrApproximateNextPrice()
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            ExactValue edge = PrototypePolicyMath.Price(row, 5263, new NumericBudget());
            Assert.That(edge.Numerator.ToString().Length, Is.EqualTo(4096));
            Assert.That(edge.Denominator.ToString().Length, Is.EqualTo(3678));
            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Price(row, 5264, new NumericBudget())).Code, Is.EqualTo("NumericLimitExceeded"));
            Assert.That(row.BasePrice.ToString(), Is.EqualTo("10/1"));
        }

        [Test]
        public void SharedBudget_PriceDoesNotResetBudgetBeforeFollowingComparison()
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            NumericBudget budget = new NumericBudget();
            for (int index = 0; index < 1020; index++)
            {
                budget.Consume();
            }

            ExactValue price = PrototypePolicyMath.Price(row, 0, budget);
            Assert.That(price.ToString(), Is.EqualTo("10/1"));
            Assert.That(budget.Operations, Is.EqualTo(1024));
            Assert.That(Assert.Throws<PolicyException>(() => new NumericPolicy(budget).Compare(price, price)).Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Price(row, 0, budget)).Code, Is.EqualTo("OperationBudgetExceeded"));
        }

        [Test]
        public void SameTruncatedPriceAndBalance_StillRejectExactInsufficientBalance()
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["basePrice"] = "4/5";
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid(input).Automations["automation-0001"];
            ExactValue price = PrototypePolicyMath.Price(row, 2, new NumericBudget());
            ExactValue balance = PrototypePolicyTestData.Number("23/20");
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            Assert.That(numbers.Compare(balance, price), Is.LessThan(0));
            Assert.That(numbers.Subtract(price, balance).ToString(), Is.EqualTo("1/500"));
            Assert.That(price.ToString(), Is.EqualTo("144/125"));
            Assert.That(NumberFormatter.Format(price, new NumericBudget()), Is.EqualTo("1.15"));
            Assert.That(NumberFormatter.Format(balance, new NumericBudget()), Is.EqualTo("1.15"));
        }

        [TestCase("0", "0", "0/1", "0/1")]
        [TestCase("999/1000", "0", "999/1000", "0/1")]
        [TestCase("1", "1", "0/1", "1/1")]
        [TestCase("1001/1000", "1", "1/1000", "1/1")]
        [TestCase("10", "10", "0/1", "10/1")]
        public void Production_ExactCycleBoundaryAndRemainder(string elapsed, string completed, string progress, string amount)
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            PrototypeProductionProjection result = PrototypePolicyMath.Production(row, ExactValue.Zero, PrototypePolicyTestData.Number(elapsed), 1, new NumericBudget());
            Assert.That(result.Completed.ToString(), Is.EqualTo(completed));
            Assert.That(result.Progress.ToString(), Is.EqualTo(progress));
            Assert.That(result.Production.ToString(), Is.EqualTo(amount));
        }

        [Test]
        public void Production_IndependentProgress_PreventsNewCopiesReceivingEarlierElapsed()
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            PrototypeProductionProjection old = PrototypePolicyMath.Production(row, ExactValue.Zero, ExactValue.One, 1, new NumericBudget());
            PrototypeProductionProjection added = PrototypePolicyMath.Production(row, ExactValue.Zero, PrototypePolicyTestData.Number("3/5"), 1, new NumericBudget());
            Assert.That(old.Production.ToString(), Is.EqualTo("1/1"));
            Assert.That(added.Production.ToString(), Is.EqualTo("0/1"));
            Assert.That(added.Progress.ToString(), Is.EqualTo("3/5"));
            PrototypeProductionProjection later = PrototypePolicyMath.Production(row, added.Progress, PrototypePolicyTestData.Number("2/5"), 1, new NumericBudget());
            Assert.That(later.Production.ToString(), Is.EqualTo("1/1"));
        }

        [Test]
        public void Production_FractionalSplitAndBatch_ConservePayoutAndProgress()
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["periodSeconds"] = "5";
            PrototypePolicyTestData.Automation(input)["production"] = "1/3";
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid(input).Automations["automation-0001"];
            ExactValue progress = PrototypePolicyTestData.Number("1/3");
            ExactValue total = ExactValue.Zero;
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            foreach (string part in new[] { "2/3", "7/2", "11/2" })
            {
                PrototypeProductionProjection step = PrototypePolicyMath.Production(row, progress, PrototypePolicyTestData.Number(part), 2, new NumericBudget());
                progress = step.Progress;
                total = numbers.Add(total, step.Production);
            }

            PrototypeProductionProjection batch = PrototypePolicyMath.Production(row, PrototypePolicyTestData.Number("1/3"), PrototypePolicyTestData.Number("29/3"), 2, new NumericBudget());
            Assert.That(total.ToString(), Is.EqualTo("4/3"));
            Assert.That(progress.ToString(), Is.EqualTo("0/1"));
            Assert.That(batch.Production, Is.EqualTo(total));
            Assert.That(batch.Progress, Is.EqualTo(progress));
        }

        [Test]
        public void Production_LongElapsedAndTinyPayout_UseExactCountsWithoutLosingSmallAmount()
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["periodSeconds"] = "1/3";
            PrototypePolicyTestData.Automation(input)["production"] = "1/7";
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid(input).Automations["automation-0001"];
            PrototypeProductionProjection result = PrototypePolicyMath.Production(row, ExactValue.Zero, PrototypePolicyTestData.Number("6000000000001/6"), 3, new NumericBudget());
            Assert.That(result.Completed.ToString(), Is.EqualTo("3000000000000"));
            Assert.That(result.Production.ToString(), Is.EqualTo("9000000000000/7"));
            Assert.That(result.Progress.ToString(), Is.EqualTo("1/6"));
            ExactValue balance = ExactValue.Create(BigInteger.Pow(10, 100), 1);
            PrototypeProductionProjection small = PrototypePolicyMath.Production(row, ExactValue.Zero, ExactValue.One, 2, new NumericBudget());
            ExactValue increased = new NumericPolicy(new NumericBudget()).Add(balance, small.Production);
            Assert.That(increased.Numerator, Is.EqualTo(7 * BigInteger.Pow(10, 100) + 6));
            Assert.That(increased.Denominator, Is.EqualTo(new BigInteger(7)));
        }

        [TestCase("1", "0", 1L, "InvalidProgress")]
        [TestCase("0", "-1", 1L, "InvalidSign")]
        [TestCase("0", "1", 0L, "InvalidCount")]
        [TestCase("0", "1", -1L, "InvalidCount")]
        public void Production_InvalidInputs_PreserveDefinition(string progressText, string elapsedText, long quantity, string code)
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            // ExactValue permits signed intermediate values; duration validation owns the sign.
            ExactValue elapsed = elapsedText == "-1" ? ExactValue.Create(-1, 1) : PrototypePolicyTestData.Number(elapsedText);
            string expected = code == "InvalidSign" ? "InvalidDuration" : code;
            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Production(row, PrototypePolicyTestData.Number(progressText), elapsed, quantity, new NumericBudget())).Code, Is.EqualTo(expected));
            Assert.That(row.PeriodSeconds.ToString(), Is.EqualTo("1/1"));
        }

        [Test]
        public void Production_PeriodTransitionOrExhaustedBudget_DoesNotConsumeCallerProgress()
        {
            PrototypePolicySnapshot.Automation row = PrototypePolicyTestData.Valid().Automations["automation-0001"];
            ExactValue progress = PrototypePolicyTestData.Number("2/5");
            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Production(row, progress, ExactValue.One, 1, new NumericBudget(), PrototypePolicyTestData.Number("2"))).Code, Is.EqualTo("UnsupportedPeriodTransition"));
            NumericBudget budget = new NumericBudget();
            for (int index = 0; index < NumericBudget.MaximumOperations; index++)
            {
                budget.Consume();
            }

            Assert.That(Assert.Throws<PolicyException>(() => PrototypePolicyMath.Production(row, progress, ExactValue.One, 1, budget)).Code, Is.EqualTo("OperationBudgetExceeded"));
            Assert.That(progress.ToString(), Is.EqualTo("2/5"));
        }
    }
}
