namespace MorakMorak.Contracts
{
    public sealed class FeatureDependency
    {
        public string FeatureId
        {
            get;
        }

        public string RequiredFeatureId
        {
            get;
        }

        public FeatureRequirementKind Kind
        {
            get;
        }

        public FeatureDependency(string featureId, string requiredFeatureId, FeatureRequirementKind kind)
        {
            FeatureId = featureId;
            RequiredFeatureId = requiredFeatureId;
            Kind = kind;
        }
    }
}
