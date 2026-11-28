namespace MorakMorak.Contracts
{
    public sealed class FeatureDefinition
    {
        public string Id { get; }
        public string DocumentName { get; }
        public bool IsRequiredFoundation { get; }

        public FeatureDefinition(string id, string documentName, bool isRequiredFoundation)
        {
            Id = id;
            DocumentName = documentName;
            IsRequiredFoundation = isRequiredFoundation;
        }
    }
}
