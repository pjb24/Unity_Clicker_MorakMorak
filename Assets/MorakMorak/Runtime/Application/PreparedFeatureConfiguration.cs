using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class PreparedFeatureConfiguration
    {
        internal readonly object Owner;
        internal readonly FeatureCatalog Catalog;
        internal readonly ConfigurationBundleIdentity Identity;
        public ConfigurationDraft Draft
        {
            get;
        }

        public FeatureConfigurationSnapshot Configuration
        {
            get;
        }

        public FeatureDependencyGraph Graph
        {
            get;
        }

        public FeatureAvailabilitySnapshot Preview
        {
            get;
        }

        internal PreparedFeatureConfiguration(object owner, ConfigurationDraft draft, FeatureCatalog catalog, FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph, FeatureAvailabilitySnapshot preview)
        {
            Owner = owner;
            Draft = draft;
            Catalog = catalog;
            Configuration = configuration;
            Graph = graph;
            Preview = preview;
            Identity = new ConfigurationBundleIdentity(configuration, graph, catalog);
        }
    }
}
