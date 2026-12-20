namespace MorakMorak.Contracts
{
    public interface IOfflinePolicyCodec
    {
        FeatureValidationResult<OfflinePolicyProfile> Parse(string text);
    }
}
