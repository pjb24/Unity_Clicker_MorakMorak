namespace MorakMorak.Contracts
{
    public sealed class FeatureSelection
    {
        public string FeatureId { get; }
        public bool Requested { get; }
        public bool IsExplicit { get; }
        public bool IsImplementationSupported { get; }

        // This is local input status, not dependency evaluation or execution permission.
        public bool IsBlockedByOwnRequirements { get { return !Requested || !IsImplementationSupported; } }

        public FeatureSelection(string featureId, bool requested, bool isExplicit, bool isImplementationSupported)
        {
            FeatureId = featureId;
            Requested = requested;
            IsExplicit = isExplicit;
            IsImplementationSupported = isImplementationSupported;
        }
    }
}
