using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class NumericPolicyTests
    {
        [TestCaseSource(typeof(PolicyCases), nameof(PolicyCases.Numeric))]
        public void NumericPolicy_FixedCase_MatchesValueOrError(Dictionary<string, object> document)
        {
            PolicyCases.AssertCase(document, () => Evaluate(document));
        }

        private static string Evaluate(Dictionary<string, object> document)
        {
            NumericBudget budget = new NumericBudget();
            NumericPolicy numbers = new NumericPolicy(budget);
            ExactValue left = null;
            ExactValue right = null;
            string leftBefore = null;
            string rightBefore = null;
            try
            {
                if (PolicyCases.Get(document, "a") != null)
                {
                    left = numbers.Parse(PolicyCases.Text(document, "a"));
                    leftBefore = left.ToString();
                }

                if (PolicyCases.Get(document, "b") != null)
                {
                    right = numbers.Parse(PolicyCases.Text(document, "b"));
                    rightBefore = right.ToString();
                }

                switch (PolicyCases.Text(document, "op"))
                {
                    case "Parse":
                        return left.ToString();
                    case "Add":
                        return numbers.Add(left, right).ToString();
                    case "Spend":
                    case "Subtract":
                        return numbers.Subtract(left, right).ToString();
                    case "Multiply":
                        return numbers.Multiply(left, right).ToString();
                    case "Divide":
                        return numbers.Divide(left, right).ToString();
                    case "Compare":
                        return numbers.Compare(left, right).ToString(CultureInfo.InvariantCulture);
                    case "Power":
                        return numbers.Power(left, PolicyCases.Text(document, "exponent")).ToString();
                    case "Count":
                        return numbers.RequireCount(left).ToString(CultureInfo.InvariantCulture) + "/1";
                    case "Probability":
                        return numbers.RequireProbability(left).ToString();
                    case "Budget":
                        long repeat = Convert.ToInt64(document["repeat"], CultureInfo.InvariantCulture);
                        for (long index = 0; index < repeat; index++)
                        {
                            numbers.Compare(left, left);
                        }

                        return "ok";
                    case "Sum":
                        ExactValue sum = ExactValue.Zero;
                        foreach (object value in (object[])document["values"])
                        {
                            sum = numbers.Add(sum, numbers.Parse((string)value));
                        }

                        return sum.ToString();
                    case "Format":
                        return NumberFormatter.Format(left, budget);
                    case "Serialize":
                        return NumericSavePolicy.Serialize(left, budget);
                    case "Restore":
                        return Restore(PolicyCases.Object(document["saved"]), budget).ToString();
                    case "RoundTrip":
                        return Restore(PolicyCases.Object(FixtureJson.Parse(NumericSavePolicy.Serialize(left, budget))), budget).ToString();
                    default:
                        throw new InvalidOperationException("Unknown numeric test operation");
                }
            }
            finally
            {
                if (leftBefore != null)
                {
                    Assert.That(left.ToString(), Is.EqualTo(leftBefore));
                }

                if (rightBefore != null)
                {
                    Assert.That(right.ToString(), Is.EqualTo(rightBefore));
                }
            }
        }

        private static ExactValue Restore(Dictionary<string, object> value, NumericBudget budget)
        {
            return NumericSavePolicy.Restore(PolicyCases.Get(value, "numericSchema"), PolicyCases.Get(value, "numerator"), PolicyCases.Get(value, "denominator"), budget);
        }
    }
}
