namespace MorakMorak.Contracts
{
    public interface IPrototypePolicySource
    {
        FeatureValidationResult<PrototypePolicyDocument> Read();
    }
}
