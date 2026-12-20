using System;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class PrototypeGameDefinitionLoader
    {
        private readonly IConfigurationCodec _codec;
        private readonly PrototypeGameDefinitionValidator _validator;
        private bool _busy;
        public PrototypeGameDefinition Current { get; private set; }

        public PrototypeGameDefinitionLoader(IConfigurationCodec codec, PrototypeGameDefinitionValidator validator)
        {
            if (codec == null || validator == null)
            {
                throw new ArgumentNullException("prototype loader dependencies");
            }
            _codec = codec; _validator = validator;
        }

        public FeatureValidationResult<PrototypeGameDefinition> Load(string configurationText, IPrototypePolicySource source,
            FeatureSupportInput support, ConfigurationLifetime lifetime, bool hasProgress = false) =>
            Load(configurationText, source, support, lifetime, out _, hasProgress);

        internal FeatureValidationResult<PrototypeGameDefinition> Load(string configurationText, IPrototypePolicySource source,
            FeatureSupportInput support, ConfigurationLifetime lifetime, out PrototypePolicyDocument document, bool hasProgress = false)
        {
            document = null;
            if (_busy)
            {
                return Fail("ConfigurationRequestInProgress");
            }
            if (lifetime != ConfigurationLifetime.Editing && lifetime != ConfigurationLifetime.Initializing)
            {
                return Fail("LiveConfigurationChangeNotSupported");
            }
            if (source == null)
            {
                return Fail("MissingPrototypePolicySource");
            }
            _busy = true;
            try
            {
                FeatureValidationResult<object> config = _codec.Parse(configurationText);
                if (!config.IsValid)
                {
                    return FeatureValidationResult<PrototypeGameDefinition>.Failure(config.Error);
                }
                FeatureValidationResult<PrototypePolicyDocument> policy = source.Read();
                if (policy == null)
                {
                    return Fail("MissingPrototypePolicyResult");
                }
                if (!policy.IsValid)
                {
                    return FeatureValidationResult<PrototypeGameDefinition>.Failure(policy.Error);
                }
                FeatureValidationResult<PrototypeGameDefinition> result = _validator.Bind(config.Value, policy.Value, support, Current, hasProgress);
                if (result.IsValid)
                {
                    Current = result.Value;
                    document = policy.Value;
                }
                return result;
            }
            finally
            {
                _busy = false;
            }
        }

        private static FeatureValidationResult<PrototypeGameDefinition> Fail(string code)
        {
            return FeatureValidationResult<PrototypeGameDefinition>.Failure(new FeatureDiagnostic(code, "prototypeSupply"));
        }
    }
}
