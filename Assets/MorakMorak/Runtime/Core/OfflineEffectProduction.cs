using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    internal sealed class OfflineEffectProduction
    {
        private readonly ProductionGroup _group;
        private readonly ExactValue _rate;
        private readonly NumericPolicy _numbers;
        private ExactValue _progress;
        private ExactValue _paid = ExactValue.Zero;
        private BigInteger _completed;

        private OfflineEffectProduction(ProductionGroup group, ExactValue rate, NumericPolicy numbers)
        {
            _group = group;
            _progress = group.Progress;
            _rate = rate;
            _numbers = numbers;
        }

        internal static OfflineProductionProjection.Item Calculate(ProductionGroup group, ExactValue begin, ExactValue end,
            IReadOnlyList<OfflineProductionEffect> windows, ExactValue rate, NumericPolicy numbers)
        {
            var calculation = new OfflineEffectProduction(group, rate, numbers);
            var cursor = begin;
            var multiplier = ExactValue.One;
            foreach (var boundary in Boundaries(windows))
            {
                if (numbers.Compare(boundary.At, begin) <= 0)
                {
                    multiplier = boundary.Multiplier;
                    continue;
                }
                if (numbers.Compare(boundary.At, end) > 0) { break; }

                calculation.Advance(cursor, boundary.At, multiplier, boundary.Multiplier);
                cursor = boundary.At;
                multiplier = boundary.Multiplier;
            }
            if (!cursor.Equals(end)) { calculation.Advance(cursor, end, multiplier, multiplier); }

            var weighted = numbers.Multiply(GameplayModelRules.CountValue(calculation._completed, numbers),
                GameplayModelRules.CountValue(group.Quantity, numbers));
            return new OfflineProductionProjection.Item(calculation._completed, calculation._progress,
                new ProgressSaveLedger.ProductionDelta(group.AutomationId, weighted.Numerator, calculation._paid));
        }

        private void Advance(ExactValue start, ExactValue end, ExactValue during, ExactValue atEnd)
        {
            var elapsed = _numbers.Subtract(end, start);
            var cycle = new TimePolicy(_numbers).AdvanceCycle(_group.Period, _progress, elapsed);
            _completed = GameplayModelRules.AddCounts(_completed, cycle.Completed, _numbers);
            _progress = cycle.Progress;
            // A completion at the boundary uses the newly effective payout.
            if (cycle.Completed.Sign > 0 && cycle.Progress.Equals(ExactValue.Zero) && !during.Equals(atEnd))
            {
                AddPayout(cycle.Completed - BigInteger.One, during);
                AddPayout(BigInteger.One, atEnd);
            }
            else
            {
                AddPayout(cycle.Completed, during);
            }
        }

        private void AddPayout(BigInteger count, ExactValue multiplier)
        {
            if (count.IsZero || _rate.Equals(ExactValue.Zero)) { return; }
            var units = _numbers.Multiply(GameplayModelRules.CountValue(count, _numbers), GameplayModelRules.CountValue(_group.Quantity, _numbers));
            var production = multiplier.Equals(ExactValue.One) ? _group.Production : _numbers.Multiply(_group.Production, multiplier);
            _paid = _numbers.Add(_paid, PrototypePolicyMath.CompletedPayout(units, production, _rate, _numbers));
        }

        private static IEnumerable<(ExactValue At, ExactValue Multiplier)> Boundaries(IReadOnlyList<OfflineProductionEffect> windows)
        {
            for (int index = 0; index < windows.Count; index++)
            {
                var window = windows[index];
                yield return (window.Start, window.Multiplier);
                if (index == windows.Count - 1 || !window.Expires.Equals(windows[index + 1].Start))
                {
                    yield return (window.Expires, ExactValue.One);
                }
            }
        }
    }
}
