using System;

namespace MorakMorak.Contracts
{
    // A failed validation never exposes a partial candidate.
    public sealed class FeatureValidationResult<T> where T : class
    {
        public T Value { get; }
        public FeatureDiagnostic Error { get; }
        public bool IsValid { get { return Error == null; } }

        private FeatureValidationResult(T value, FeatureDiagnostic error)
        {
            Value = value;
            Error = error;
        }

        public static FeatureValidationResult<T> Success(T value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            return new FeatureValidationResult<T>(value, null);
        }

        public static FeatureValidationResult<T> Failure(FeatureDiagnostic error)
        {
            if (error == null)
            {
                throw new ArgumentNullException(nameof(error));
            }

            return new FeatureValidationResult<T>(null, error);
        }
    }
}
