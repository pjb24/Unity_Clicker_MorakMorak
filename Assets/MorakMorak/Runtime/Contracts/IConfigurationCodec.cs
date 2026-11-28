namespace MorakMorak.Contracts
{
    public interface IConfigurationCodec
    {
        FeatureValidationResult<object> Parse(string text);
        FeatureValidationResult<string> Encode(FeatureConfigurationSnapshot configuration);
    }
}
