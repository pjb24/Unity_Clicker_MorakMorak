using System;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    // Read-only adapter. The existing store owns rooted paths, UTF-8 and bounded file IO.
    public sealed class PrototypePolicyFileReader : IPrototypePolicySource
    {
        private readonly IConfigurationStore _store;
        private readonly string _key;

        public PrototypePolicyFileReader(IConfigurationStore store, string key = "PrototypePolicy.json")
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            _store = store;
            _key = key;
        }

        public FeatureValidationResult<object> Read(string relativeKey)
        {
            FeatureValidationResult<PrototypePolicyDocument> document = ReadDocument(relativeKey);
            return document.IsValid ? FeatureValidationResult<object>.Success(document.Value.Input) : FeatureValidationResult<object>.Failure(document.Error);
        }

        public FeatureValidationResult<PrototypePolicyDocument> Read()
        {
            return ReadDocument(_key);
        }

        public FeatureValidationResult<PrototypePolicyDocument> ReadDocument(string relativeKey)
        {
            FeatureValidationResult<ConfigurationFileSnapshot> read = _store.Read(relativeKey);
            if (!read.IsValid)
            {
                return FeatureValidationResult<PrototypePolicyDocument>.Failure(read.Error);
            }

            FeatureValidationResult<object> parsed = new PrototypePolicyJsonCodec().Parse(read.Value.Text);
            return parsed.IsValid ? FeatureValidationResult<PrototypePolicyDocument>.Success(new PrototypePolicyDocument(relativeKey,
                read.Value.Version, read.Value.Text, parsed.Value)) : FeatureValidationResult<PrototypePolicyDocument>.Failure(parsed.Error);
        }
    }
}
