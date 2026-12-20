using System;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class NumericPolicy
    {
        private readonly NumericBudget _budget;
        private readonly ProgressSaveValidationWork _saveWork;
        private readonly string _saveField;
        internal NumericBudget Budget { get { return _budget; } }
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        public NumericPolicy(NumericBudget budget)
        {
            if (budget == null)
            {
                throw new ArgumentNullException(nameof(budget));
            }

            _budget = budget;
        }

        internal NumericPolicy(ProgressSaveValidationWork work, string field)
        {
            _saveWork = work;
            _saveField = field;
        }

        public ExactValue Parse(string text)
        {
            Consume();
            if (text == null)
            {
                throw new PolicyException("InvalidSyntax");
            }

            if (text.Length > 8194)
            {
                throw new PolicyException("NumericLimitExceeded");
            }

            Match fraction = Regex.Match(text, @"\A([+-]?[0-9]+)/([+-]?[0-9]+)\z");
            BigInteger numerator;
            BigInteger denominator;
            if (fraction.Success)
            {
                string numeratorText = fraction.Groups[1].Value;
                string denominatorText = fraction.Groups[2].Value;
                CheckCoefficient(numeratorText.TrimStart('+', '-'));
                CheckCoefficient(denominatorText.TrimStart('+', '-'));
                numerator = BigInteger.Parse(numeratorText, Culture);
                denominator = BigInteger.Parse(denominatorText, Culture);
            }
            else
            {
                Match number = Regex.Match(text, @"\A([+-]?)([0-9]+)(?:\.([0-9]+))?(?:[eE]([+-]?[0-9]+))?\z");
                if (!number.Success)
                {
                    throw new PolicyException("InvalidSyntax");
                }

                string coefficient = number.Groups[2].Value + number.Groups[3].Value;
                CheckCoefficient(coefficient);
                int exponent = 0;
                if (number.Groups[4].Success && (!int.TryParse(number.Groups[4].Value, NumberStyles.AllowLeadingSign, Culture, out exponent) || exponent < -4095 || exponent > 4095))
                {
                    throw new PolicyException("NumericLimitExceeded");
                }

                numerator = BigInteger.Parse(number.Groups[1].Value + coefficient, Culture);
                denominator = BigInteger.One;
                int power = exponent - number.Groups[3].Length;
                if (!numerator.IsZero)
                {
                    if (power >= 0)
                    {
                        if (ExactValue.Digits(numerator) + power > ExactValue.MaximumTemporaryDigits)
                        {
                            throw new PolicyException("NumericLimitExceeded");
                        }

                        numerator *= BigInteger.Pow(10, power);
                    }
                    else
                    {
                        if (-power + 1 > ExactValue.MaximumTemporaryDigits)
                        {
                            throw new PolicyException("NumericLimitExceeded");
                        }

                        denominator = BigInteger.Pow(10, -power);
                    }
                }
            }

            if (numerator.Sign < 0)
            {
                throw new PolicyException("InvalidSign");
            }

            return ExactValue.Create(numerator, denominator);
        }

        public ExactValue Add(ExactValue left, ExactValue right)
        {
            Use(left, right);
            return ExactValue.Create(left.Numerator * right.Denominator + right.Numerator * left.Denominator, left.Denominator * right.Denominator);
        }

        public ExactValue Subtract(ExactValue left, ExactValue right)
        {
            Use(left, right);
            BigInteger numerator = left.Numerator * right.Denominator - right.Numerator * left.Denominator;
            if (numerator.Sign < 0)
            {
                throw new PolicyException("NegativeResult");
            }

            return ExactValue.Create(numerator, left.Denominator * right.Denominator);
        }

        public ExactValue Multiply(ExactValue left, ExactValue right)
        {
            Use(left, right);
            return ExactValue.Create(left.Numerator * right.Numerator, left.Denominator * right.Denominator);
        }

        public ExactValue Divide(ExactValue left, ExactValue right)
        {
            Use(left, right);
            if (right.Numerator.IsZero)
            {
                throw new PolicyException("DivideByZero");
            }

            return ExactValue.Create(left.Numerator * right.Denominator, left.Denominator * right.Numerator);
        }

        public int Compare(ExactValue left, ExactValue right)
        {
            Use(left, right);
            return (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);
        }

        public ExactValue Power(ExactValue value, string exponentText)
        {
            Use(value, value);
            int exponent;
            if (exponentText == null || exponentText.Length > 10 || !Regex.IsMatch(exponentText, @"\A[0-9]+\z") || !int.TryParse(exponentText, NumberStyles.None, Culture, out exponent))
            {
                throw new PolicyException("InvalidCount");
            }

            ExactValue result = ExactValue.One;
            ExactValue factor = value;
            while (exponent > 0)
            {
                if (exponent % 2 != 0)
                {
                    result = Multiply(result, factor);
                }

                exponent /= 2;
                if (exponent > 0)
                {
                    factor = Multiply(factor, factor);
                }
            }

            return result;
        }

        public BigInteger RequireCount(ExactValue value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            Consume();
            if (value.Numerator.Sign < 0 || value.Denominator != BigInteger.One)
            {
                throw new PolicyException("InvalidCount");
            }

            return value.Numerator;
        }

        public ExactValue RequireProbability(ExactValue value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            Consume();
            if (value.Numerator.Sign < 0 || value.Numerator > value.Denominator)
            {
                throw new PolicyException("InvalidProbability");
            }

            return value;
        }

        private static void CheckCoefficient(string text)
        {
            if (text.Length > ExactValue.MaximumDigits)
            {
                throw new PolicyException("NumericLimitExceeded");
            }
        }

        private void Use(ExactValue left, ExactValue right)
        {
            if (left == null || right == null)
            {
                throw new ArgumentNullException("operand");
            }

            Consume();
        }

        private void Consume()
        {
            if (_saveWork != null)
            {
                _saveWork.TakeNumericBatch(_saveField).Consume();
                return;
            }

            _budget.Consume();
        }
    }
}
