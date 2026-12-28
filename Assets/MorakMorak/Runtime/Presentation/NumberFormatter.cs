using System;
using System.Globalization;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    public static class NumberFormatter
    {
        public static string Format(ExactValue value, NumericBudget budget, bool wholeOnly = false)
        {
            if (value == null || budget == null)
            {
                throw new ArgumentNullException("value or budget");
            }

            budget.Consume();
            if (value.Numerator.Sign < 0)
            {
                throw new PolicyException("InvalidSign");
            }

            if (value.Numerator.IsZero)
            {
                return "0";
            }

            if (!wholeOnly && value.Numerator * 100 < value.Denominator)
            {
                return "<.01";
            }

            BigInteger integer = value.Numerator / value.Denominator;
            int group = integer.IsZero ? 0 : (ExactValue.Digits(integer) - 1) / 3;
            BigInteger divisor = value.Denominator * BigInteger.Pow(10, 3 * group);
            BigInteger whole = value.Numerator / divisor;
            int places = wholeOnly ? 0 : whole < 10 ? 2 : whole < 100 ? 1 : 0;
            BigInteger scaled = value.Numerator * BigInteger.Pow(10, places) / divisor;
            string number = scaled.ToString(CultureInfo.InvariantCulture).PadLeft(places + 1, '0');
            if (places > 0)
            {
                number = number.Insert(number.Length - places, ".").TrimEnd('0').TrimEnd('.');
            }

            string suffix = Suffix(group);
            return suffix.Length == 0 ? number : number + " " + suffix;
        }

        private static string Suffix(int group)
        {
            if (group <= 3)
            {
                return new[]{"", "K", "M", "B"}[group];
            }

            int index = group - 3;
            string result = "";
            while (index > 0)
            {
                index--;
                result = (char)('a' + index % 26) + result;
                index /= 26;
            }

            return result;
        }
    }
}
