using System;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public static class NumericSavePolicy
    {
        public static ExactValue Restore(object schema, object numerator, object denominator, NumericBudget budget)
        {
            if (budget == null)
            {
                throw new ArgumentNullException(nameof(budget));
            }

            budget.Consume();
            if (!(schema is int || schema is long) || Convert.ToInt64(schema, CultureInfo.InvariantCulture) != 1)
            {
                throw new PolicyException("UnsupportedNumericSchema");
            }

            string numeratorText = numerator as string;
            string denominatorText = denominator as string;
            if (!IsCanonicalDecimal(numeratorText, false) || !IsCanonicalDecimal(denominatorText, true))
            {
                throw new PolicyException("NonCanonical");
            }

            if (numeratorText.Length > ExactValue.MaximumDigits || denominatorText.Length > ExactValue.MaximumDigits)
            {
                throw new PolicyException("NumericLimitExceeded");
            }

            BigInteger n = BigInteger.Parse(numeratorText, CultureInfo.InvariantCulture);
            BigInteger d = BigInteger.Parse(denominatorText, CultureInfo.InvariantCulture);
            ExactValue value = ExactValue.Create(n, d);
            if (value.Numerator != n || value.Denominator != d)
            {
                throw new PolicyException("NonCanonical");
            }

            return value;
        }

        internal static bool IsCanonicalDecimal(string text, bool positive)
        {
            return text != null && Regex.IsMatch(text, positive ? @"\A[1-9][0-9]*\z" : @"\A(?:0|[1-9][0-9]*)\z");
        }

        // Only scalar numeric JSON; no file access or game-save durability claim.
        public static string Serialize(ExactValue value, NumericBudget budget)
        {
            var parts = CanonicalParts(value, budget);
            return "{\"numericSchema\":1,\"numerator\":\"" + parts.Numerator + "\",\"denominator\":\"" + parts.Denominator + "\"}";
        }

        internal static (string Numerator, string Denominator) CanonicalParts(ExactValue value, NumericBudget budget)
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

            return (value.Numerator.ToString(CultureInfo.InvariantCulture), value.Denominator.ToString(CultureInfo.InvariantCulture));
        }
    }
}
