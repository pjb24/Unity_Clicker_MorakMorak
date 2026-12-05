namespace MorakMorak.Contracts
{
    public interface IPrototypePolicyCodec
    {
        FeatureValidationResult<object> Parse(string text);
        FeatureValidationResult<string> Encode(PrototypePolicySnapshot policy);
        FeatureValidationResult<string> EditNumber(string text, string automationId, string field, string value, int revision);
    }
}
