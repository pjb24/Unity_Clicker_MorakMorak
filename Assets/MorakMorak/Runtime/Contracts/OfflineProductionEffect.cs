namespace MorakMorak.Contracts
{
    public sealed class OfflineProductionEffect
    {
        public OfflineProductionEffect(string id, string featureId, string sourceVersion, string definitionIdentity, string automationId,
            ExactValue start, ExactValue expires, ExactValue multiplier)
        {
            Id = id;
            FeatureId = featureId;
            SourceVersion = sourceVersion;
            DefinitionIdentity = definitionIdentity;
            AutomationId = automationId;
            Start = start;
            Expires = expires;
            Multiplier = multiplier;
        }

        public string Id { get; }
        public string FeatureId { get; }
        public string SourceVersion { get; }
        public string DefinitionIdentity { get; }
        public string AutomationId { get; }
        public ExactValue Start { get; }
        public ExactValue Expires { get; }
        public ExactValue Multiplier { get; }

        // Remaining is the full duration before start, and zero from expiry onward.
        public sealed class Timer
        {
            public Timer(OfflineProductionEffect effect, string status, ExactValue remaining)
            {
                Effect = effect;
                Status = status;
                Remaining = remaining;
            }

            public OfflineProductionEffect Effect { get; }
            public string Status { get; }
            public ExactValue Remaining { get; }
        }
    }
}
