using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;

namespace MorakMorak.Bootstrap
{
    public sealed class PrototypeProductProgress
    {
        private readonly ProgressSaveAdmission _admission;
        private readonly PrototypeProductPolicies _policies;

        private PrototypeProductProgress(ProgressSaveAdmission admission, ProgressSaveAdmission.Binding binding,
            SessionProgressSave save, SessionProgressRestore restore, SessionSaveRequests requests, PrototypeProductPolicies policies)
        {
            _admission = admission;
            _policies = policies;
            Binding = binding;
            Save = save;
            Restore = restore;
            Requests = requests;
        }

        public ProgressSaveAdmission.Binding Binding { get; }
        public SessionProgressSave Save { get; }
        public SessionProgressRestore Restore { get; }
        public SessionSaveRequests Requests { get; }

        internal static FeatureValidationResult<PrototypeProductProgress> Prepare(ProgressSaveAdmission admission, ProgressSaveKey owner,
            GameSession session, ProgressSaveSource source, IClockSource clock, IStoragePort storage, PrototypeProductPolicies policies)
        {
            var codec = new ProgressSaveDocumentWriter();
            var save = new SessionProgressSave(admission, storage, codec);
            var restore = new SessionProgressRestore(admission, storage, codec);
            var binding = admission.BindExclusive(owner, session, source);
            if (!binding.IsValid) { return FeatureValidationResult<PrototypeProductProgress>.Failure(binding.Error); }

            try
            {
                var requests = new SessionSaveRequests(binding.Value, save, clock, policies.Save);
                return FeatureValidationResult<PrototypeProductProgress>.Success(
                    new PrototypeProductProgress(admission, binding.Value, save, restore, requests, policies));
            }
            catch
            {
                admission.Detach(binding.Value);
                throw;
            }
        }

        internal bool ConfirmBinding() => _admission.ConfirmExclusive(Binding);

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineOpening(ProgressSaveRecovery.Result basis, NumericBudget budget = null) =>
            Save.PrepareOfflineBoundaryOpen(Binding, basis, _policies.Offline, budget: budget, findHistoricalPolicy: _policies.FindOfflinePolicy);

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflinePartition(ProgressSaveRecovery.Result basis,
            SessionAbsence absence, ProgressSaveRecovery.Result start = null, NumericBudget budget = null) =>
            Save.PrepareOfflineBoundaryPartition(Binding, basis, absence, _policies.Offline, start, budget: budget,
                findHistoricalPolicy: _policies.FindOfflinePolicy);

        public FeatureValidationResult<OfflineIntervalAllocation> PrepareRecoveredAllocation(GameplayStamp expected,
            ProgressSaveRecovery.Result history, long ordinal, NumericBudget budget = null) =>
            Save.PrepareRecoveredOfflineAllocation(Binding, expected, history, ordinal, _policies.Offline, _policies.FindOfflinePolicy, budget);
    }
}
