using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public enum OfflineEligibilityStatus { Eligible, Excluded, Held }

    // Keeps the verified reads and their original bytes pinned for later time allocation.
    // Eligibility does not replace recorded dispositions or change the consumed prefix.
    public sealed class OfflineIntervalEligibility
    {
        private const string Field = "offline.interval";

        private OfflineIntervalEligibility(Result history, Result start, OfflinePolicySource policy)
        {
            History = history;
            Start = start;
            Policy = policy;
            Status = OfflineEligibilityStatus.Held;
        }

        public Result History { get; private set; }
        public Result Start { get; private set; }
        public ProgressSaveLedger.Interval Interval { get; private set; }
        public bool HasVerifiedStart { get; private set; }
        public bool HasVerifiedPolicy { get; private set; }
        public OfflinePolicySource Policy { get; }
        public OfflineProductionFeatures HistoricalFeatures { get; private set; }
        public OfflineProductionAvailability Current { get; private set; }
        public OfflineEligibilityStatus Status { get; private set; }
        public FeatureDiagnostic Diagnostic { get; private set; }
        public IReadOnlyList<Item> Items { get; private set; } = Array.Empty<Item>();
        internal ProgressSavePayload StartCapture { get; private set; }
        internal bool UsesRecordedPartition { get; private set; }

        internal OfflineIntervalEligibility RebaseCompaction(Result basis, ProgressSaveLedger.Interval interval)
        {
            var rebased = (OfflineIntervalEligibility)MemberwiseClone();
            rebased.History = basis;
            rebased.Interval = interval;
            return rebased;
        }

        public sealed class Item
        {
            internal Item(string id, OfflineEligibilityStatus status, FeatureDiagnostic diagnostic,
                FeatureItemAvailabilityState historical, FeatureItemAvailabilityState current)
            {
                ContentId = id;
                Status = status;
                Diagnostic = diagnostic;
                Historical = historical;
                Current = current;
            }

            public string ContentId { get; }
            public OfflineEligibilityStatus Status { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureItemAvailabilityState Historical { get; }
            public FeatureItemAvailabilityState Current { get; }
        }

        internal static OfflineIntervalEligibility Evaluate(ProgressSaveAdmission.Binding binding, IStoragePort storage,
            Result history, long ordinal, OfflinePolicySource policy, Result start,
            Func<FeatureValidationResult<OfflineProductionAvailability>> readCurrent, bool confirmedCurrent)
        {
            bool findOriginalStart = start == null;
            start = start ?? history;
            var result = new OfflineIntervalEligibility(history, start, policy);
            var error = CheckRead(history, binding.Owner, storage);
            if (error != null) { return result.Hold(error); }

            var saved = history.File.Original.Payload;
            if (ordinal > 0 && ordinal <= saved.Ledger.Checkpoint.RetiredThroughIntervalOrdinal)
            {
                return result.Hold(new FeatureDiagnostic("RetiredInterval", Field));
            }
            var interval = saved.Ledger.Intervals.FirstOrDefault(row => row.Ordinal == ordinal);
            if (interval == null)
            {
                return result.Hold(new FeatureDiagnostic("OfflineIntervalUnavailable", Field));
            }

            result.Interval = interval;
            error = CheckRead(start, binding.Owner, storage);
            if (error != null) { return result.Hold(error); }

            var startFile = start.File;
            var original = startFile.Original.Payload;
            if (findOriginalStart && confirmedCurrent && !MatchesStart(interval.Start, original, saved.Ledger))
            {
                var previous = history.Observation.Files.FirstOrDefault(file => file.File.Equals(StorageFileId.PreviousNormal)
                    && file.VerifiedRestore != null && MatchesStart(interval.Start, file.Original.Payload, saved.Ledger));
                if (previous != null)
                {
                    result.Start = null;
                    startFile = previous;
                    original = previous.Original.Payload;
                }
                else if (history.File.VerifiedRestore != null && interval.End != null && interval.RawDuration != null
                    && interval.Spans.Count != 0 && saved.Time.Pending.Any(row => row.OfflineSpan != null && row.OfflineSpan.IntervalOrdinal == ordinal))
                {
                    result.Start = null;
                    return result.EvaluateRecordedPartition(binding.Source, readCurrent);
                }
            }
            bool sameGeneration = original.Ledger.GenerationId == saved.Ledger.GenerationId;
            if ((sameGeneration && start.ReadVersion != history.ReadVersion) || !MatchesStart(interval.Start, original, saved.Ledger))
            {
                return result.Hold(new FeatureDiagnostic("OfflineStartEvidenceMismatch", Field + ".start"));
            }

            result.HasVerifiedStart = true;
            result.StartCapture = original;
            error = CheckPolicy(interval.PolicySource, original.Provenance, policy);
            if (error != null) { return result.Hold(error); }
            result.HasVerifiedPolicy = true;

            var origin = startFile.ValidationEvidence.Original;
            var features = OfflineProductionFeatures.FromEvaluation(origin.Catalog, origin.Availability);
            if (!features.IsValid) { return result.Hold(features.Error); }
            result.HistoricalFeatures = features.Value;

            var current = readCurrent();
            if (!current.IsValid) { return result.Hold(current.Error); }
            result.Current = current.Value;

            // Apply the existing source compatibility contract. No settings change or byte
            // substitution grants compatibility by itself.
            error = ProgressSaveCompatibility.CompareSources(origin, binding.Source)
                ?? ProgressSaveCompatibility.CompareSources(history.File.ValidationEvidence.Original, binding.Source);
            if (error != null) { return result.Hold(error); }

            if (!features.Value.AreAvailable)
            {
                result.Status = OfflineEligibilityStatus.Excluded;
                result.Diagnostic = new FeatureDiagnostic("OfflineHistoricalFeatureBlocked", Field);
            }
            else if (!current.Value.IsAvailable)
            {
                result.Hold(current.Value.StorageDiagnostic ?? new FeatureDiagnostic("OfflineCurrentFeatureBlocked", Field));
            }
            else
            {
                result.Status = OfflineEligibilityStatus.Eligible;
            }

            result.Items = result.EvaluateItems(original.State.Automations);
            return result;
        }

        // A verified numbered span already carries an approval. Resume that fixed
        // partition even when its original start file has rotated out of C/B.
        private OfflineIntervalEligibility EvaluateRecordedPartition(ProgressSaveSource target,
            Func<FeatureValidationResult<OfflineProductionAvailability>> readCurrent)
        {
            var origin = History.File.ValidationEvidence.Original;
            var error = CheckPolicy(Interval.PolicySource, origin.Provenance, Policy)
                ?? ProgressSaveCompatibility.CompareSources(origin, target);
            if (error != null) { return Hold(error); }
            HasVerifiedStart = true;
            HasVerifiedPolicy = true;
            UsesRecordedPartition = true;
            var current = readCurrent();
            if (!current.IsValid) { return Hold(current.Error); }
            Current = current.Value;
            if (!Current.IsAvailable) { return Hold(Current.StorageDiagnostic ?? new FeatureDiagnostic("OfflineCurrentFeatureBlocked", Field)); }
            Status = OfflineEligibilityStatus.Eligible;
            return this;
        }

        internal static OfflineIntervalEligibility EvaluateRecoveredPartition(Result history, ProgressSaveLedger.Interval interval,
            OfflinePolicySource policy, ProgressSaveSource target, Func<FeatureValidationResult<OfflineProductionAvailability>> readCurrent)
        {
            return new OfflineIntervalEligibility(history, null, policy) { Interval = interval }
                .EvaluateRecordedPartition(target, readCurrent);
        }

        private OfflineIntervalEligibility Hold(FeatureDiagnostic diagnostic)
        {
            Status = OfflineEligibilityStatus.Held;
            Diagnostic = diagnostic;
            return this;
        }

        private IReadOnlyList<Item> EvaluateItems(IEnumerable<AutomationState> automations)
        {
            var pastItems = HistoricalFeatures.ProductionItems.ToDictionary(item => item.Requirement.ContentId, StringComparer.Ordinal);
            var liveItems = Current.Features.ProductionItems.ToDictionary(item => item.Requirement.ContentId, StringComparer.Ordinal);
            var results = new List<Item>();
            foreach (var automation in automations)
            {
                var id = automation.ContentId;
                pastItems.TryGetValue(id, out var past);
                liveItems.TryGetValue(id, out var live);
                if (past == null)
                {
                    results.Add(new Item(id, OfflineEligibilityStatus.Held, new FeatureDiagnostic("UnknownItemRequirement", Field, id), null, live));
                }
                else if (!HistoricalFeatures.AreAvailable || !past.IsAvailable || automation.Owned.IsZero)
                {
                    var code = automation.Owned.IsZero ? "OfflineNoOwnedAutomation" : "OfflineHistoricalItemBlocked";
                    results.Add(new Item(id, OfflineEligibilityStatus.Excluded, new FeatureDiagnostic(code, Field, id), past, live));
                }
                else if (Status == OfflineEligibilityStatus.Held || live == null || !live.IsAvailable)
                {
                    results.Add(new Item(id, OfflineEligibilityStatus.Held, Diagnostic
                        ?? new FeatureDiagnostic(live == null ? "UnknownItemRequirement" : "OfflineCurrentItemBlocked", Field, id), past, live));
                }
                else
                {
                    results.Add(new Item(id, OfflineEligibilityStatus.Eligible, null, past, live));
                }
            }

            return results.AsReadOnly();
        }

        private static FeatureDiagnostic CheckRead(Result basis, ProgressSaveKey owner, IStoragePort storage)
        {
            if (basis == null) { return new FeatureDiagnostic("OfflineProgressEvidenceUnavailable", Field); }

            var observation = basis.Observation;
            var ownerError = observation.Operation.Owner.CheckOwner(owner);
            if (ownerError != null) { return ownerError; }
            if (!observation.Observer.UsesStorage(storage))
            {
                return new FeatureDiagnostic("StorageObservationMismatch", Field);
            }

            if (basis.Status == Decision.BackupAvailable || basis.Status == Decision.BackupReady || basis.Status == Decision.SuccessorReady)
            {
                return new FeatureDiagnostic("OfflineBackupLineageUnresolved", Field);
            }

            if (basis.Status != Decision.ReadReady || basis.File.ValidationEvidence == null)
            {
                return basis.Diagnostic ?? new FeatureDiagnostic("OfflineProgressEvidenceUnavailable", Field);
            }

            return basis.File.Original.Header.Owner.CheckOwner(owner) ?? basis.WriteBlock;
        }

        private static bool MatchesStart(ProgressSaveLedger.Boundary boundary, ProgressSavePayload start, ProgressSaveLedger history)
        {
            var ledger = start.Ledger;
            bool roleMatches = start.Lifecycle.Suspended ? boundary.Role == ProgressSaveLedger.BoundaryRole.Suspend
                : boundary.Role == ProgressSaveLedger.BoundaryRole.Observation;
            if (!roleMatches || boundary.GenerationId != ledger.GenerationId || boundary.ObservationRevision != start.Capture.ObservationRevision
                || boundary.Paused != start.Lifecycle.Paused || ledger.LineageId != history.LineageId)
            {
                return false;
            }

            return ledger.GenerationId == history.GenerationId ? ledger.GenerationSequence == history.GenerationSequence
                && ledger.ParentGenerationId == history.ParentGenerationId
                : history.PriorGenerations.Any(link => link.GenerationId == ledger.GenerationId && link.Sequence == ledger.GenerationSequence
                    && link.ParentGenerationId == ledger.ParentGenerationId);
        }

        private static FeatureDiagnostic CheckPolicy(ProgressSaveLedger.PolicySource recorded, ProgressSaveProvenance original, OfflinePolicySource policy)
        {
            if (recorded == null || policy == null)
            {
                return new FeatureDiagnostic("OfflinePolicySourceUnavailable", Field + ".policySource");
            }

            return MatchesPolicySource(recorded, original, policy)
                ? null : new FeatureDiagnostic("OfflinePolicySourceMismatch", Field + ".policySource");
        }

        internal static bool MatchesPolicySource(ProgressSaveLedger.PolicySource recorded, ProgressSaveProvenance original, OfflinePolicySource policy) =>
            recorded != null && policy != null && recorded.DefinitionIdentity == original.DefinitionIdentity
            && recorded.SupportIdentity == original.SupportIdentity && recorded.OfflinePolicySchema == policy.Policy.OfflinePolicySchema
            && recorded.OfflinePolicyVersion == policy.Version;
    }
}
