namespace MorakMorak.Contracts
{
    public interface IRawConfigurationStore : IConfigurationStore
    {
        FeatureValidationResult<ConfigurationFileSnapshot> CommitRaw(string key, string validatedText, byte[] originalBytes, string expectedVersion);
    }
}
