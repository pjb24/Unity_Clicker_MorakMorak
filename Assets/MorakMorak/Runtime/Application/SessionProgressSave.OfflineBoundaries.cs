using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private const string BoundaryField = "#/payload/ledger/intervals";

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineBoundaryOpen(ProgressSaveAdmission.Binding binding,
            Result basis, OfflinePolicySource policy, Guid? generationId = null, NumericBudget budget = null,
            Func<string, OfflinePolicySource> findHistoricalPolicy = null)
        {
            var error = CheckBoundaryBasis(binding, basis, policy);
            if (error != null) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(error); }

            var captured = binding.Session.CaptureOfflineBoundary(binding, budget);
            if (!captured.IsValid) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(captured.Error); }
            var capture = captured.Value.Capture;
            var sample = captured.Value.Observation;
            var ledger = basis.File.Original.Payload.Ledger;
            var interval = ledger.Intervals.FirstOrDefault(row => row.Start.BoundaryId == captured.Value.Id);
            if (interval != null)
            {
                if (!MatchesBoundary(interval.Start, sample, captured.Value.Role, capture.Lifecycle.Paused))
                {
                    return BoundaryFailure("OfflineStartEvidenceMismatch");
                }
                var recorded = ResolveBoundaryPolicy(binding, interval, policy, findHistoricalPolicy);
                if (!recorded.IsValid) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(recorded.Error); }
                if (!OfflineIntervalEligibility.MatchesPolicySource(interval.PolicySource, basis.File.Original.Payload.Provenance, recorded.Value))
                {
                    return BoundaryFailure("OfflinePolicySourceMismatch");
                }
                return CreateBoundaryCandidate(basis, interval, ledger.NextIntervalOrdinal, generationId, capture, isReplay: true);
            }
            if (ledger.Intervals.Any(row => row.End != null && row.End.BoundaryId == captured.Value.Id))
            {
                return BoundaryFailure("OfflineBoundaryIdCollision");
            }
            if (ledger.Intervals.Any(row => row.End == null)) { return BoundaryFailure("OfflineBoundaryAlreadyOpen"); }
            if (ledger.NextIntervalOrdinal == long.MaxValue) { return BoundaryFailure("OfflineIntervalSequenceExhausted"); }
            if (ledger.Intervals.Count == MaximumDetailedIntervals) { return BoundaryFailure("SaveHistoryBudgetExceeded"); }

            var successorId = generationId ?? Guid.NewGuid();
            var start = ToBoundary(captured.Value.Id, successorId.ToString("N"), captured.Value.Role, sample, capture.Lifecycle.Paused);
            var source = new PolicySource(capture.Provenance.DefinitionIdentity, capture.Provenance.SupportIdentity,
                policy.Policy.OfflinePolicySchema, policy.Version);
            var opened = new Interval(ledger.NextIntervalOrdinal, start, null, null, null, source,
                Array.Empty<DispositionSpan>(), ExactValue.Zero);
            return CreateBoundaryCandidate(basis, opened, ledger.NextIntervalOrdinal + 1, successorId, capture);
        }

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineBoundaryClose(ProgressSaveAdmission.Binding binding,
            Result basis, SessionAbsence absence, OfflinePolicySource policy, Guid? generationId = null, NumericBudget budget = null) =>
            PrepareOfflineBoundaryClose(binding, basis, absence, policy, generationId, budget, null, out _);

        private FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineBoundaryClose(ProgressSaveAdmission.Binding binding,
            Result basis, SessionAbsence absence, OfflinePolicySource policy, Guid? generationId, NumericBudget budget,
            Func<string, OfflinePolicySource> findHistoricalPolicy, out OfflinePolicySource effective)
        {
            effective = null;
            var error = CheckBoundaryBasis(binding, basis, policy);
            if (error != null) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(error); }
            if (!binding.Session.OwnsClosedOfflineAbsence(absence))
            {
                return BoundaryFailure("OfflineEndEvidenceUnavailable");
            }
            var interval = basis.File.Original.Payload.Ledger.Intervals.FirstOrDefault(row => row.Start.BoundaryId == absence.StartBoundaryId);
            if (interval == null) { return BoundaryFailure("OfflineStartEvidenceUnavailable"); }
            var recorded = ResolveBoundaryPolicy(binding, interval, policy, findHistoricalPolicy);
            if (!recorded.IsValid) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(recorded.Error); }
            effective = recorded.Value;
            return CloseBoundary(basis, absence, effective, generationId, budget);
        }

        private FeatureValidationResult<OfflinePolicySource> ResolveBoundaryPolicy(ProgressSaveAdmission.Binding binding, Interval interval,
            OfflinePolicySource current, Func<string, OfflinePolicySource> findHistoricalPolicy)
        {
            var version = interval.PolicySource.OfflinePolicyVersion;
            if (current.Version == version || findHistoricalPolicy == null)
            {
                return FeatureValidationResult<OfflinePolicySource>.Success(current);
            }

            OfflinePolicySource historical = null;
            var error = binding.Session.ConfirmOfflineBoundary(() =>
            {
                try { historical = findHistoricalPolicy(version); }
                catch (Exception failure)
                {
                    return new FeatureDiagnostic("OfflinePolicySourceUnavailable", BoundaryField + "/policySource", details: failure.GetType().Name);
                }
                if (!_admission.IsCurrentBinding(binding)) { return new FeatureDiagnostic("StorageAdmissionStale", BoundaryField); }
                if (historical == null) { return new FeatureDiagnostic("OfflinePolicySourceUnavailable", BoundaryField + "/policySource"); }
                return historical.Version == version ? null : new FeatureDiagnostic("OfflinePolicySourceMismatch", BoundaryField + "/policySource");
            });
            return error == null ? FeatureValidationResult<OfflinePolicySource>.Success(historical)
                : FeatureValidationResult<OfflinePolicySource>.Failure(error);
        }

        public FeatureValidationResult<OfflineBoundaryLedgerCandidate> PrepareOfflineSettlementBoundary(ProgressSaveAdmission.Binding binding,
            OfflineSettlementCandidate settlement, Guid? generationId = null, NumericBudget budget = null)
        {
            budget = budget ?? new NumericBudget();
            var validated = RevalidateOfflineSettlement(binding, settlement, budget);
            if (!validated.IsValid) { return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(validated.Error); }
            return CreateSettlementBoundary(validated.Value, generationId, budget);
        }

        private static FeatureValidationResult<OfflineBoundaryLedgerCandidate> CreateSettlementBoundary(OfflineSettlementCandidate settlement,
            Guid? generationId, NumericBudget budget)
        {
            var allocation = settlement.Head.Range.Allocation;
            var basis = settlement.Basis;
            if (allocation.Absence != null)
            {
                return CloseBoundary(basis, allocation.Absence, allocation.Policy, generationId, budget);
            }
            var interval = allocation.Evidence.Interval;
            if (interval.End == null) { return BoundaryFailure("OfflineEndEvidenceUnavailable"); }
            return CreateBoundaryCandidate(basis, interval, basis.File.Original.Payload.Ledger.NextIntervalOrdinal, generationId, isReplay: true);
        }

        private FeatureDiagnostic CheckBoundaryBasis(ProgressSaveAdmission.Binding binding, Result basis, OfflinePolicySource policy)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            if (policy == null) { return new FeatureDiagnostic("OfflinePolicySourceUnavailable", BoundaryField + "/policySource"); }
            return CheckVerifiedCurrent(binding, basis);
        }

        private FeatureDiagnostic CheckVerifiedCurrent(ProgressSaveAdmission.Binding binding, Result basis)
        {
            var diagnostic = binding.Check() ?? _admission.CheckSaveConditions(binding);
            if (diagnostic != null) { return diagnostic; }
            if (basis == null || basis.Status != Decision.ReadReady || basis.File.VerifiedRestore == null || basis.WriteBlock != null)
            {
                return new FeatureDiagnostic("OfflineProgressEvidenceUnavailable", BoundaryField);
            }
            diagnostic = binding.Owner.CheckOwner(basis.File.Original.Header.Owner);
            if (diagnostic != null) { return diagnostic; }
            var observation = basis.Observation;
            if (!observation.Observer.UsesStorage(_storage))
            {
                return new FeatureDiagnostic("StorageObservationMismatch", BoundaryField);
            }
            if (!_admission.MatchesConfirmedVersion(binding, basis.ReadVersion))
            {
                return new FeatureDiagnostic("OfflineProgressEvidenceMismatch", BoundaryField);
            }
            var original = basis.File.ValidationEvidence.Original;
            diagnostic = ProgressSaveCompatibility.CompareSources(original, binding.Source);
            if (diagnostic != null) { return diagnostic; }
            return binding.Session.ConfirmOfflineBoundary(() =>
            {
                try
                {
                    return observation.Observer.Confirm(observation, new StorageOperation(binding.Owner, Guid.NewGuid()))
                        ?? _admission.CheckSaveConditions(binding)
                        ?? (_admission.MatchesConfirmedVersion(binding, basis.ReadVersion) ? null
                            : new FeatureDiagnostic("OfflineProgressEvidenceMismatch", BoundaryField));
                }
                catch (Exception error)
                {
                    return new FeatureDiagnostic("StorageObservationUnavailable", BoundaryField, details: error.GetType().Name);
                }
            });
        }

        private static FeatureValidationResult<OfflineBoundaryLedgerCandidate> CloseBoundary(Result basis, SessionAbsence absence,
            OfflinePolicySource policy, Guid? generationId, NumericBudget budget)
        {
            var ledger = basis.File.Original.Payload.Ledger;
            var interval = ledger.Intervals.FirstOrDefault(row => row.Start.BoundaryId == absence.StartBoundaryId);
            if (interval == null)
            {
                return BoundaryFailure("OfflineStartEvidenceUnavailable");
            }
            var restart = absence.RestoreBasis;
            if (restart != null && (restart.File.Original.Payload.Ledger.LineageId != ledger.LineageId
                || (interval.End == null && restart.ReadVersion != basis.ReadVersion)))
            {
                return BoundaryFailure("OfflineStartEvidenceMismatch");
            }
            var start = interval.Start;
            if (!MatchesBoundary(start, absence.Start, start.Role, absence.WasPaused)
                || (restart == null && start.Role != BoundaryRole.Suspend))
            {
                return BoundaryFailure("OfflineStartEvidenceMismatch");
            }
            if (!OfflineIntervalEligibility.MatchesPolicySource(interval.PolicySource, basis.File.Original.Payload.Provenance, policy))
            {
                return BoundaryFailure("OfflinePolicySourceMismatch");
            }

            var role = restart == null ? BoundaryRole.Resume : BoundaryRole.Restart;
            if (interval.End != null)
            {
                return interval.End.BoundaryId == absence.EndBoundaryId && MatchesBoundary(interval.End, absence.End, role, absence.WasPaused)
                    ? CreateBoundaryCandidate(basis, interval, ledger.NextIntervalOrdinal, generationId, isReplay: true)
                    : BoundaryFailure("OfflineEndAlreadyRecorded");
            }
            if (ledger.Intervals.Any(row => row.Start.BoundaryId == absence.EndBoundaryId
                || (row.End != null && row.End.BoundaryId == absence.EndBoundaryId)))
            {
                return BoundaryFailure("OfflineBoundaryIdCollision");
            }
            var timing = OfflineUtcInterval.MeasureSamples(absence.Start, absence.End, budget);
            if (timing.Status == OfflineUtcStatus.Rejected)
            {
                return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(timing.Diagnostic);
            }
            var successorId = generationId ?? Guid.NewGuid();
            var end = ToBoundary(absence.EndBoundaryId, successorId.ToString("N"), role, absence.End, absence.WasPaused);
            var closed = new Interval(interval.Ordinal, start, end, timing.Diagnostic == null ? null : timing.Diagnostic.Code,
                timing.RawDuration, interval.PolicySource, interval.Spans, interval.Consumed);
            return CreateBoundaryCandidate(basis, closed, ledger.NextIntervalOrdinal, successorId);
        }

        private static FeatureValidationResult<OfflineBoundaryLedgerCandidate> CreateBoundaryCandidate(Result basis, Interval interval,
            long nextOrdinal, Guid? generationId, SessionProgressCapture openingCapture = null, bool isReplay = false)
        {
            var ledger = basis.File.Original.Payload.Ledger;
            if (ledger.GenerationSequence == long.MaxValue || ledger.PriorGenerations.Count == MaximumPriorGenerations)
            {
                return BoundaryFailure("SaveHistoryBudgetExceeded");
            }
            var next = generationId ?? Guid.NewGuid();
            string id = next.ToString("N");
            if (next == Guid.Empty || ledger.GenerationId == id || ledger.PriorGenerations.Any(link => link.GenerationId == id)
                || (ledger.Checkpoint.GenerationAnchor != null && ledger.Checkpoint.GenerationAnchor.GenerationId == id))
            {
                return BoundaryFailure("SaveGenerationIdCollision");
            }
            var successor = new GenerationLink(id, ledger.GenerationSequence + 1, ledger.GenerationId);
            return FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Success(new OfflineBoundaryLedgerCandidate(
                basis, successor, interval, nextOrdinal, isReplay, openingCapture));
        }

        private static Boundary ToBoundary(string id, string generation, BoundaryRole role, ProgressSaveObservation sample, bool paused) =>
            new Boundary(id, generation, sample.Revision, role, sample.UtcStatus, sample.UtcTicks, sample.Diagnostic, paused);

        private static bool MatchesBoundary(Boundary boundary, ProgressSaveObservation sample, BoundaryRole role, bool paused) =>
            sample != null && boundary.Role == role && boundary.Paused == paused && boundary.ObservationRevision == sample.Revision
            && boundary.UtcStatus == sample.UtcStatus && boundary.UtcTicks == sample.UtcTicks && boundary.Diagnostic == sample.Diagnostic;

        private static FeatureValidationResult<OfflineBoundaryLedgerCandidate> BoundaryFailure(string code) =>
            FeatureValidationResult<OfflineBoundaryLedgerCandidate>.Failure(new FeatureDiagnostic(code, BoundaryField));
    }
}
