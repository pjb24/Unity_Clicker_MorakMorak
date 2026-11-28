namespace MorakMorak.Contracts
{
    // Dedicated authoring configuration root; never a progress-save port.
    public interface IConfigurationStore
    {
        FeatureValidationResult<ConfigurationFileSnapshot> Read(string key);
        FeatureValidationResult<ConfigurationFileSnapshot> Commit(string key, string validatedText, string expectedVersion);
    }
}
