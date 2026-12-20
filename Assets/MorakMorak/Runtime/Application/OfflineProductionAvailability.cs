using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class OfflineProductionFeatures
    {
        internal OfflineProductionFeatures(FeatureEvaluationStamp evaluation, FeatureAvailabilityState offline, FeatureAvailabilityState production,
            FeatureAvailabilityState save, IReadOnlyList<FeatureItemAvailabilityState> productionItems)
        {
            Evaluation = evaluation;
            Offline = offline;
            AutomaticProduction = production;
            LocalSave = save;
            ProductionItems = productionItems;
        }

        public FeatureEvaluationStamp Evaluation { get; }
        public FeatureAvailabilityState Offline { get; }
        public FeatureAvailabilityState AutomaticProduction { get; }
        public FeatureAvailabilityState LocalSave { get; }
        public IReadOnlyList<FeatureItemAvailabilityState> ProductionItems { get; }
        public bool AreAvailable => Offline.IsAvailable && AutomaticProduction.IsAvailable && LocalSave.IsAvailable;

        internal static FeatureValidationResult<OfflineProductionFeatures> FromEvaluation(FeatureCatalog catalog, FeatureAvailabilitySnapshot availability)
        {
            var offline = FindFeature(catalog, availability, "OfflineProduction");
            var production = FindFeature(catalog, availability, "AutomaticProduction");
            var save = FindFeature(catalog, availability, "LocalSave");
            if (offline == null || production == null || save == null)
            {
                string missing = offline == null ? "OfflineProduction" : production == null ? "AutomaticProduction" : "LocalSave";
                return FeatureValidationResult<OfflineProductionFeatures>.Failure(
                    new FeatureDiagnostic("MissingFeatureRole", "offline.features", details: missing));
            }

            var items = availability.Items.Where(item => item.Requirement.OwnerFeatureId == production.FeatureId
                && item.Requirement.ContentId != null).ToArray();
            return FeatureValidationResult<OfflineProductionFeatures>.Success(
                new OfflineProductionFeatures(availability.Stamp, offline, production, save, Array.AsReadOnly(items)));
        }

        private static FeatureAvailabilityState FindFeature(FeatureCatalog catalog, FeatureAvailabilitySnapshot availability, string role)
        {
            foreach (var definition in catalog.Definitions.Values)
            {
                if (definition.DocumentName == role && availability.Features.TryGetValue(definition.Id, out var state))
                {
                    return state;
                }
            }

            return null;
        }
    }

    // A current-session result for the requested evaluation. A settlement must still
    // check the historical interval, the input values and its own save admission.
    public sealed class OfflineProductionAvailability
    {
        internal OfflineProductionAvailability(OfflineProductionFeatures features, FeatureDiagnostic storageDiagnostic)
        {
            Features = features;
            StorageDiagnostic = storageDiagnostic;
            PermittedProductionIds = IsAvailable
                ? Array.AsReadOnly(features.ProductionItems.Where(item => item.IsAvailable).Select(item => item.Requirement.ContentId).ToArray())
                : Array.AsReadOnly(Array.Empty<string>());
        }

        public OfflineProductionFeatures Features { get; }
        public FeatureDiagnostic StorageDiagnostic { get; }
        public bool IsAvailable => Features.AreAvailable && StorageDiagnostic == null;
        public IReadOnlyList<string> PermittedProductionIds { get; }
    }
}
