using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public static class ImplementedFeatureRegistry
    {
        public static FeatureSupportInput CreateProductSupport()
        {
            // No complete handlers/services/permission boundary are wired yet.
            // Add registrations only with their real composition and support-revision change.
            return new FeatureSupportInput(1, false, new FeatureSupportInput.Registration[0]);
        }
    }
}
