using System;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    public sealed class PlayerLayout
    {
        public bool IsSupported { get; }
        public double Top { get; }
        public double Center { get; }
        public double Bottom { get; }
        public PlayerLayout(PrototypePolicySnapshot policy, double width, double height)
        {
            IsSupported = !double.IsNaN(width) && !double.IsInfinity(width) && !double.IsNaN(height) && !double.IsInfinity(height)
                && width >= Units(policy.Layout["minimumWidth"]) && height >= Units(policy.Layout["minimumHeight"]);
            if (!IsSupported) { return; }
            double extra = height - Units(policy.Layout["minimumHeight"]);
            Top = Units(policy.Layout["topMinimum"]) + extra * Units(policy.Layout["topWeight"]);
            Center = Units(policy.Layout["centerMinimum"]) + extra * Units(policy.Layout["centerWeight"]);
            Bottom = height - Top - Center;
        }
        // Bounded UI dimensions/timings only. Gameplay comparisons and commands always retain ExactValue.
        public static double Units(ExactValue value)
        {
            double result = (double)value.Numerator / (double)value.Denominator;
            if (double.IsNaN(result) || double.IsInfinity(result) || result < 0) { throw new ArgumentException("Unsupported UI dimension"); }
            return result;
        }
    }
}
