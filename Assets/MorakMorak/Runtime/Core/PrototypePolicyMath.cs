using System;
using System.Globalization;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Definition projections only; never a wallet, command handler or session publisher.
    public static class PrototypePolicyMath
    {
        public static ExactValue Price(PrototypePolicySnapshot.Automation automation, BigInteger purchaseIndex, NumericBudget budget)
        {
            if (automation == null)
            {
                throw new ArgumentNullException(nameof(automation));
            }

            if (purchaseIndex.Sign < 0 || purchaseIndex > int.MaxValue)
            {
                throw new PolicyException("InvalidPurchaseIndex");
            }

            NumericPolicy numbers = new NumericPolicy(budget);
            if (numbers.Compare(automation.BasePrice, ExactValue.Zero) <= 0 || numbers.Compare(automation.GrowthRatio, ExactValue.One) <= 0)
            {
                throw new PolicyException("InvalidPricePolicy");
            }

            ExactValue power = numbers.Power(automation.GrowthRatio, purchaseIndex.ToString(CultureInfo.InvariantCulture));
            ExactValue price = numbers.Multiply(automation.BasePrice, power);
            if (price.Denominator.IsOne)
            {
                return price;
            }

            budget.Consume();
            return ExactValue.Create(price.Numerator / price.Denominator, BigInteger.One);
        }

        public static PrototypeProductionProjection Production(PrototypePolicySnapshot.Automation automation, ExactValue progress,
            ExactValue elapsed, BigInteger quantity, NumericBudget budget, ExactValue previousPeriod = null)
        {
            return ProjectProduction(automation, progress, elapsed, quantity, budget, previousPeriod, ExactValue.One, out _);
        }

        public static OfflineProductionProjection.Item OfflineProduction(PrototypePolicySnapshot.Automation automation, ExactValue progress,
            ExactValue elapsed, BigInteger quantity, NumericBudget budget, ExactValue rate, ExactValue previousPeriod = null)
        {
            if (rate == null || rate.Numerator.Sign < 0)
            {
                throw new PolicyException("InvalidOfflinePolicy");
            }

            var production = ProjectProduction(automation, progress, elapsed, quantity, budget, previousPeriod, rate, out var unitCycles);
            return new OfflineProductionProjection.Item(production.Completed, production.Progress,
                new ProgressSaveLedger.ProductionDelta(automation.Id, unitCycles, production.Production));
        }

        private static PrototypeProductionProjection ProjectProduction(PrototypePolicySnapshot.Automation automation, ExactValue progress,
            ExactValue elapsed, BigInteger quantity, NumericBudget budget, ExactValue previousPeriod, ExactValue rate, out BigInteger unitCycles)
        {
            if (automation == null)
            {
                throw new ArgumentNullException(nameof(automation));
            }

            if (quantity.Sign <= 0)
            {
                throw new PolicyException("InvalidCount");
            }

            NumericPolicy numbers = new NumericPolicy(budget);
            if (numbers.Compare(automation.Production, ExactValue.Zero) <= 0)
            {
                throw new PolicyException("NonPositivePrototypeNumber");
            }

            TimePolicy.CycleResult cycle = new TimePolicy(numbers).AdvanceCycle(automation.PeriodSeconds, progress, elapsed, previousPeriod);
            ExactValue totalQuantity = numbers.Multiply(ExactValue.Create(cycle.Completed, 1), ExactValue.Create(quantity, 1));
            unitCycles = totalQuantity.Numerator;
            return new PrototypeProductionProjection(cycle.Completed, cycle.Progress, CompletedPayout(totalQuantity, automation.Production, rate, numbers));
        }

        internal static ExactValue CompletedPayout(ExactValue unitCycles, ExactValue production, ExactValue rate, NumericPolicy numbers)
        {
            if (rate.Equals(ExactValue.Zero))
            {
                return ExactValue.Zero;
            }
            var payout = numbers.Multiply(unitCycles, production);
            return rate.Equals(ExactValue.One) ? payout : numbers.Multiply(payout, rate);
        }
    }
}
