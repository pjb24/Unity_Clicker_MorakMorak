using System;
using System.Globalization;
using System.Numerics;

namespace MorakMorak.Contracts
{
    public sealed class ExactValue : IEquatable<ExactValue>
    {
        public const int MaximumDigits = 4096;
        public const int MaximumTemporaryDigits = 8193;
        public static readonly ExactValue Zero = new ExactValue(BigInteger.Zero, BigInteger.One);
        public static readonly ExactValue One = new ExactValue(BigInteger.One, BigInteger.One);
        public BigInteger Numerator
        {
            get;
        }

        public BigInteger Denominator
        {
            get;
        }

        private ExactValue(BigInteger numerator, BigInteger denominator)
        {
            Numerator = numerator;
            Denominator = denominator;
        }

        public static ExactValue Create(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
            {
                throw new PolicyException("ZeroDenominator");
            }

            if (denominator.Sign < 0)
            {
                throw new PolicyException("InvalidSign");
            }

            if (Digits(numerator) > MaximumTemporaryDigits || Digits(denominator) > MaximumTemporaryDigits)
            {
                throw new PolicyException("NumericLimitExceeded");
            }

            if (numerator.IsZero)
            {
                return Zero;
            }

            BigInteger divisor = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            numerator /= divisor;
            denominator /= divisor;
            if (Digits(numerator) > MaximumDigits || Digits(denominator) > MaximumDigits)
            {
                throw new PolicyException("NumericLimitExceeded");
            }

            return new ExactValue(numerator, denominator);
        }

        public static int Digits(BigInteger value)
        {
            return BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).Length;
        }

        public bool Equals(ExactValue other)
        {
            return other != null && Numerator == other.Numerator && Denominator == other.Denominator;
        }

        public override bool Equals(object other)
        {
            return Equals(other as ExactValue);
        }

        public override int GetHashCode()
        {
            return Numerator.GetHashCode() ^ Denominator.GetHashCode();
        }

        public override string ToString()
        {
            return Numerator.ToString(CultureInfo.InvariantCulture) + "/" + Denominator.ToString(CultureInfo.InvariantCulture);
        }
    }
}
