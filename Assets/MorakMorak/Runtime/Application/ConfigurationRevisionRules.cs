using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public static class ConfigurationRevisionRules
    {
        public static FeatureValidationResult<ConfigurationRevision> Next(int current)
        {
            if (current < 0 || current == int.MaxValue)
            {
                return FeatureValidationResult<ConfigurationRevision>.Failure(new FeatureDiagnostic("ConfigurationRevisionExhausted", "revision"));
            }

            return FeatureValidationResult<ConfigurationRevision>.Success(new ConfigurationRevision(current + 1));
        }

        public sealed class ConfigurationRevision
        {
            public int Value
            {
                get;
            }

            internal ConfigurationRevision(int value)
            {
                Value = value;
            }
        }
    }
}
