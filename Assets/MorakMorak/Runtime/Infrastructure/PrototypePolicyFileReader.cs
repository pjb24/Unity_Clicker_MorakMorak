using System;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    // Read-only adapter. The existing store owns rooted paths, UTF-8 and bounded file IO.
    public sealed class PrototypePolicyFileReader
    {
        private readonly IConfigurationStore _store;

        public PrototypePolicyFileReader(IConfigurationStore store)
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }

            _store = store;
        }

        public FeatureValidationResult<object> Read(string relativeKey)
        {
            FeatureValidationResult<ConfigurationFileSnapshot> read = _store.Read(relativeKey);
            if (!read.IsValid)
            {
                return FeatureValidationResult<object>.Failure(read.Error);
            }

            return new PrototypePolicyJsonCodec().Parse(read.Value.Text);
        }
    }
}
