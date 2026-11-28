using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    // Trusted composition supplies support; authors cannot enable it through featureFlags.
    public sealed class FeatureSupportInput
    {
        public object Revision { get; }
        public bool IsTestScope { get; }
        public IReadOnlyList<Registration> Registrations { get; }

        public FeatureSupportInput(object revision, bool isTestScope, IEnumerable<Registration> registrations)
        {
            Revision = revision;
            IsTestScope = isTestScope;
            if (registrations != null)
            {
                Registrations = new List<Registration>(registrations).AsReadOnly();
            }
        }

        public sealed class Registration
        {
            public string FeatureId { get; }
            public string ImplementationKey { get; }

            public Registration(string featureId, string implementationKey)
            {
                FeatureId = featureId;
                ImplementationKey = implementationKey;
            }
        }
    }
}
