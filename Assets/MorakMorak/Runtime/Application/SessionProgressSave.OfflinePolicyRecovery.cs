using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        internal FeatureValidationResult<OfflineIntervalAllocation> PrepareLiveOfflineAllocation(ProgressSaveAdmission.Binding binding,
            GameplayStamp expected, Result history, SessionAbsence absence, Interval interval, OfflinePolicySource currentPolicy,
            Func<string, OfflinePolicySource> findHistoricalPolicy)
        {
            var recorded = ResolveBoundaryPolicy(binding, interval, currentPolicy, findHistoricalPolicy);
            if (!recorded.IsValid) { return FeatureValidationResult<OfflineIntervalAllocation>.Failure(recorded.Error); }
            var eligibility = EvaluateOfflineInterval(binding, expected, history, interval.Ordinal, recorded.Value);
            if (eligibility.Status == OfflineEligibilityStatus.Held && !absence.IsExcluded)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(eligibility.Diagnostic
                    ?? new FeatureDiagnostic("OfflineApprovalRequired", "offline.interval"));
            }
            return OfflineIntervalAllocation.Prepare(absence, eligibility);
        }

        // Resolve historical policy only for a recorded partition on the confirmed lineage.
        // Subsequent queue and head admission recheck the current session and each production target.
        public FeatureValidationResult<OfflineIntervalAllocation> PrepareRecoveredOfflineAllocation(ProgressSaveAdmission.Binding binding,
            GameplayStamp expected, Result history, long ordinal, OfflinePolicySource currentPolicy,
            Func<string, OfflinePolicySource> findHistoricalPolicy = null, NumericBudget budget = null)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            var error = CheckVerifiedCurrent(binding, history);
            if (error != null) { return FeatureValidationResult<OfflineIntervalAllocation>.Failure(error); }

            var ledger = history.File.Original.Payload.Ledger;
            if (ordinal > 0 && ordinal <= ledger.Checkpoint.RetiredThroughIntervalOrdinal)
            {
                return RecoveredAllocationFailure("RetiredInterval");
            }
            var interval = ledger.Intervals.FirstOrDefault(row => row.Ordinal == ordinal);
            if (interval == null) { return RecoveredAllocationFailure("OfflineIntervalUnavailable"); }
            if (interval.End == null || interval.RawDuration == null || !interval.Spans.Any(span => span.Disposition == DispositionKind.Approved))
            {
                return RecoveredAllocationFailure("OfflineApprovalRequired");
            }

            string version = interval.PolicySource.OfflinePolicyVersion;
            var historical = currentPolicy;
            if (historical == null || historical.Version != version)
            {
                try { historical = findHistoricalPolicy == null ? null : findHistoricalPolicy(version); }
                catch (Exception exception)
                {
                    return FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic("OfflinePolicySourceUnavailable",
                        "offline.interval.policySource", details: exception.GetType().Name));
                }
                if (historical == null)
                {
                    return RecoveredAllocationFailure(currentPolicy != null && findHistoricalPolicy == null
                        ? "OfflinePolicySourceMismatch" : "OfflinePolicySourceUnavailable");
                }
                // The lookup can run caller code. Reconfirm the slot before using its result.
                if (findHistoricalPolicy != null)
                {
                    error = CheckVerifiedCurrent(binding, history);
                    if (error != null) { return FeatureValidationResult<OfflineIntervalAllocation>.Failure(error); }
                }
            }

            var eligibility = OfflineIntervalEligibility.EvaluateRecoveredPartition(history, interval, historical, binding.Source,
                () => EvaluateOfflineProduction(binding, expected));
            if (eligibility.Status != OfflineEligibilityStatus.Eligible)
            {
                return FeatureValidationResult<OfflineIntervalAllocation>.Failure(eligibility.Diagnostic);
            }
            budget = budget ?? new NumericBudget();
            var allocation = OfflineIntervalAllocation.Prepare(OfflineUtcInterval.Measure(eligibility, budget: budget), budget);
            if (!allocation.IsValid) { return allocation; }
            if (allocation.Value.RemainingApproved.Numerator.IsZero) { return RecoveredAllocationFailure("OfflineApprovalRequired"); }
            return allocation;
        }

        private static FeatureValidationResult<OfflineIntervalAllocation> RecoveredAllocationFailure(string code) =>
            FeatureValidationResult<OfflineIntervalAllocation>.Failure(new FeatureDiagnostic(code, "offline.interval"));
    }
}
