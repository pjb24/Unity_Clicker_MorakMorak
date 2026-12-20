using System;
using System.Numerics;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    internal static class GameplayModelRules
    {
        internal static void Require(bool condition, string code, string field, string target = null)
        {
            if (!condition)
            {
                FeatureInputReader.Fail(code, field, target);
            }
        }

        internal static FeatureValidationResult<T> Result<T>(Func<T> operation) where T : class
        {
            try
            {
                return FeatureValidationResult<T>.Success(operation());
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<T>.Failure(error.Diagnostic);
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return FeatureValidationResult<T>.Failure(error.Diagnostic);
            }
            catch (PolicyException error)
            {
                return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(error.Code, "gameplay"));
            }
        }

        internal static void Amount(ExactValue value, NumericPolicy numbers, string field, bool positive = false)
        {
            Require(value != null, "InvalidGameplayInput", field);
            int sign = numbers.Compare(value, ExactValue.Zero);
            Require(sign >= 0 && (!positive || sign > 0), "InvalidGameplayAmount", field);
        }

        internal static ExactValue CountValue(BigInteger count, NumericPolicy numbers)
        {
            ExactValue value = ExactValue.Create(count, 1);
            numbers.RequireCount(value);
            return value;
        }

        internal static BigInteger AddCounts(BigInteger left, BigInteger right, NumericPolicy numbers)
        {
            return numbers.RequireCount(numbers.Add(CountValue(left, numbers), CountValue(right, numbers)));
        }

        internal static void Equal(ExactValue left, ExactValue right, NumericPolicy numbers, string field)
        {
            Require(numbers.Compare(left, right) == 0, "InconsistentGameState", field);
        }
    }
}
