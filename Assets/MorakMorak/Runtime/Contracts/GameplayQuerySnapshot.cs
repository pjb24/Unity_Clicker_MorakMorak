using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class GameplayQuerySnapshot
    {
        public GameplaySnapshot Source { get; }
        public FeatureAvailabilitySnapshot Availability { get; }
        public IReadOnlyList<AutomationQuery> Automations { get; }
        public FeatureValidationResult<ExactValue> DefinitionProductionRate { get; }
        public FeatureValidationResult<ExactValue> AllowedProductionRate { get; }

        public GameplayQuerySnapshot(GameplaySnapshot source, FeatureAvailabilitySnapshot availability, IEnumerable<AutomationQuery> automations,
            FeatureValidationResult<ExactValue> definitionProductionRate, FeatureValidationResult<ExactValue> allowedProductionRate)
        {
            Source = source;
            Availability = availability;
            Automations = GameplayStateLimits.Copy(automations, PrototypePolicyLimits.MaximumAutomations);
            DefinitionProductionRate = definitionProductionRate;
            AllowedProductionRate = allowedProductionRate;
        }
    }
}
