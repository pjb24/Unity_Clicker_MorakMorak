using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class PrototypePolicyJsonCodec
    {
        public FeatureValidationResult<object> Parse(string text)
        {
            return StrictJson.Parse(text, PrototypePolicyLimits.MaximumCharacters, PrototypePolicyLimits.MaximumDepth,
                "PrototypePolicyJsonBudgetExceeded", "prototype");
        }
    }
}
