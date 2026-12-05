namespace MorakMorak.Contracts
{
    public sealed class PrototypeGameDefinition
    {
        public FeatureConfigurationSnapshot Configuration { get; }
        public PrototypePolicySnapshot Policy { get; }
        public int RegistryRevision { get; }
        public string PolicySourceKey { get; }
        public string PolicySourceVersion { get; }
        public string PolicyIdentity { get; }
        public string DefinitionIdentity { get; }
        public ThemeSelectionSnapshot PresentationSelection { get; }

        public PrototypeGameDefinition(FeatureConfigurationSnapshot configuration, PrototypePolicySnapshot policy, int registryRevision,
            string sourceKey, string sourceVersion, string policyIdentity, string definitionIdentity, ThemeSelectionSnapshot selection)
        {
            Configuration = configuration;
            Policy = policy;
            RegistryRevision = registryRevision;
            PolicySourceKey = sourceKey;
            PolicySourceVersion = sourceVersion;
            PolicyIdentity = policyIdentity;
            DefinitionIdentity = definitionIdentity;
            PresentationSelection = selection;
        }
    }
}
