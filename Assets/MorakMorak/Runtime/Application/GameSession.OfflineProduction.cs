using System;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        internal FeatureValidationResult<OfflineProductionProjection> CalculateOfflineProduction(OfflineHeadSlice head, NumericBudget budget) =>
            // The verified v1 payload has no effect state. The reader holds documents with unknown effect data.
            new OfflineProductionModel(_states).CalculateAtSimulation(head.Gameplay, head.Range.RawRange.ProductionIds,
                head.Duration, head.Range.Allocation.Policy.Policy.Rate, head.Simulation, effects: null, budget: budget);

        internal FeatureValidationResult<OfflineProductionAvailability> EvaluateOfflineProduction(ProgressSaveAdmission.Binding binding,
            GameplayStamp expected, Func<FeatureDiagnostic> checkStorage)
        {
            var context = binding.Check();
            if (context != null) { return Failure<OfflineProductionAvailability>(context); }

            var holder = _holder;
            var current = holder.Root.Gameplay.State.Stamp;
            if (expected == null || !current.SameExecution(expected))
            {
                return Failure<OfflineProductionAvailability>(Diagnostic("StaleFeatureEvaluation", "offline.evaluation"));
            }

            if (current.Revision != expected.Revision)
            {
                return Failure<OfflineProductionAvailability>(Diagnostic("StaleSessionRevision", "offline.evaluation"));
            }

            if (_restoreTicket != null)
            {
                return Failure<OfflineProductionAvailability>(Diagnostic("SessionRestoreInProgress", "offline.evaluation"));
            }

            var features = _configuration.CheckOfflineProduction(holder.Root.Applied);
            if (!features.IsValid) { return Failure<OfflineProductionAvailability>(features.Error); }

            FeatureDiagnostic storage = null;
            if (features.Value.AreAvailable)
            {
                _busy = true;
                try { storage = checkStorage(); }
                finally { _busy = false; }
            }

            return FeatureValidationResult<OfflineProductionAvailability>.Success(new OfflineProductionAvailability(features.Value, storage));
        }
    }
}
