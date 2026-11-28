using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ConfigurationRepository
    {
        private readonly FeatureConfigurationWorkspace _workspace;
        private readonly IConfigurationStore _store;
        public ConfigurationFileSnapshot LastLoadedFile
        {
            get;
            private set;
        }

        public ConfigurationRepository(FeatureConfigurationWorkspace workspace, IConfigurationStore store)
        {
            if (workspace == null || store == null)
            {
                throw new ArgumentNullException("configuration repository input");
            }

            _workspace = workspace;
            _store = store;
        }

        public FeatureValidationResult<PreparedFeatureConfiguration> Load(string key, IEnumerable<FeatureItemRequirement> items, FeatureCatalog catalog, FeatureDependencyGraph graph, FeatureSupportInput support, int policyRevision)
        {
            FeatureValidationResult<ConfigurationFileSnapshot> file = _store.Read(key);
            if (!file.IsValid)
            {
                return FeatureValidationResult<PreparedFeatureConfiguration>.Failure(file.Error);
            }

            FeatureValidationResult<PreparedFeatureConfiguration> result = _workspace.Open(file.Value.Text, items, catalog, graph, support, policyRevision);
            if (result.IsValid)
            {
                LastLoadedFile = file.Value;
            }

            return result;
        }

        public FeatureValidationResult<ConfigurationFileSnapshot> Save(string key, PreparedFeatureConfiguration candidate, string expectedVersion)
        {
            FeatureValidationResult<string> encoded = _workspace.Encode(candidate);
            if (!encoded.IsValid)
            {
                return FeatureValidationResult<ConfigurationFileSnapshot>.Failure(encoded.Error);
            }

            return _store.Commit(key, encoded.Value, expectedVersion);
        }
    }
}
