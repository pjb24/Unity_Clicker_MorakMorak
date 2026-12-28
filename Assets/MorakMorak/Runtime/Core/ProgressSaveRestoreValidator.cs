using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Core.GameplayModelRules;

namespace MorakMorak.Core
{
    public sealed class ProgressSaveRestoreValidator
    {
        internal const string TimePath = "#/payload/time";
        internal const string PendingPath = TimePath + "/pending";
        internal const string InvalidAllocation = "InvalidOfflineAllocation";
        internal const string InconsistentHistory = "InconsistentSaveHistory";

        // Completes R3 after source validation. The caller supplies verified
        // history for an existing lineage, including independently confirmed receipt deltas.
        public FeatureValidationResult<ProgressSaveEnvelope> Validate(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, ProgressSaveEnvelope verifiedHistory = null)
        {
            return ValidateValues(candidate, gameplay, originalEvaluation, work,
                () => ProgressSaveHistoryWitness.Check(candidate, verifiedHistory, work));
        }

        public FeatureValidationResult<ProgressSaveEnvelope> Validate(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, ProgressSaveEnvelope verifiedHistory,
            out VerifiedProgressRestore verified)
        {
            VerifiedProgressRestore proof = null;
            var result = ValidateValues(candidate, gameplay, originalEvaluation, work, () =>
                ProgressSaveHistoryWitness.Check(candidate, verifiedHistory, work),
                (validator, consumed) => proof = new VerifiedProgressRestore(candidate, consumed, validator.OfflineProduction));
            verified = proof;
            return result;
        }

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateNormalWrite(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, ProgressSaveEnvelope verifiedPredecessor)
        {
            return ValidateValues(candidate, gameplay, originalEvaluation, work,
                () => ProgressSaveHistoryWitness.CheckNormalWrite(candidate, verifiedPredecessor, work));
        }

        // Startup can verify an unpruned ordinary lineage without an offline history witness.
        // The caller still verifies the current/backup generation relationship.
        public FeatureValidationResult<ProgressSaveEnvelope> ValidateOrdinaryStartup(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, out VerifiedProgressRestore verified)
        {
            VerifiedProgressRestore proof = null;
            var result = ValidateValues(candidate, gameplay, originalEvaluation, work, () =>
            {
                if (RequiresStartupHistory(candidate.Payload.Ledger))
                {
                    throw new FeatureInputReader.InputError(new FeatureDiagnostic("CompatibilityReviewRequired", "#/payload/ledger",
                        details: "StartupLedgerWitnessUnavailable"));
                }
            }, (validator, consumed) => proof = new VerifiedProgressRestore(candidate, consumed, validator.OfflineProduction));
            verified = proof;
            return result;
        }

        public static bool RequiresStartupHistory(ProgressSaveLedger ledger) =>
            ledger.Checkpoint.GenerationAnchor != null || ledger.Checkpoint.RetiredThroughIntervalOrdinal != 0
            || ledger.Receipts.Count != 0 || ledger.Intervals.Any(row => !row.Consumed.Equals(ExactValue.Zero)
                || (row.End != null && row.Spans.Any(span => span.Disposition != ProgressSaveLedger.DispositionKind.Excluded)));

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateSettlementWrite(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, ProgressSaveEnvelope verifiedPredecessor,
            ProgressSaveEnvelope projected)
        {
            return ValidateValues(candidate, gameplay, originalEvaluation, work,
                () => ProgressSaveHistoryWitness.CheckSettlementWrite(candidate, verifiedPredecessor, projected, work));
        }

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateCompactedWrite(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, OfflineHistoryCompaction projection)
        {
            if (projection == null) { throw new ArgumentNullException(nameof(projection)); }
            return ValidateValues(candidate, gameplay, originalEvaluation, work,
                () => ProgressSaveHistoryWitness.CheckCompactedWrite(candidate, projection, work),
                (validator, consumed) => Require(projection.OriginalProof.MatchesTotals(consumed, validator.OfflineProduction),
                    InconsistentHistory, "#/payload/ledger/checkpoint"));
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> ValidateValues(ProgressSaveEnvelope candidate, GameplayStateValidator gameplay,
            FeatureEvaluationStamp originalEvaluation, ProgressSaveValidationWork work, Action checkHistory,
            Action<ProgressSaveLedgerValidator, ExactValue> recordProof = null)
        {
            if (gameplay == null)
            {
                throw new ArgumentNullException(nameof(gameplay));
            }

            var checkedGameplay = gameplay.ValidateSaved(candidate, originalEvaluation, work);
            if (!checkedGameplay.IsValid)
            {
                return checkedGameplay;
            }

            return Result(() =>
            {
                CheckCapture(candidate.Payload, gameplay.Policy, work);
                var ledger = new ProgressSaveLedgerValidator(candidate.Payload, gameplay.Policy, work);
                var consumed = ledger.Validate();
                checkHistory();
                if (recordProof != null)
                {
                    recordProof(ledger, consumed);
                }
                return candidate;
            });
        }

        private static void CheckCapture(ProgressSavePayload payload, PrototypePolicySnapshot original, ProgressSaveValidationWork work)
        {
            const string capturePath = "#/payload/capture";
            const string observationPath = "#/payload/observation";
            const string lifecyclePath = "#/payload/lifecycle";
            var capture = payload.Capture;
            var observation = payload.Observation;
            var lifecycle = payload.Lifecycle;
            work.Visit(capturePath, 5);
            Require(capture.GameplayRevision >= 0, "InconsistentSaveCapture", capturePath + "/gameplayRevision");
            Require(capture.ObservationRevision >= 0 && capture.ObservationRevision == observation.Revision,
                "InconsistentSaveCapture", capturePath + "/observationRevision");
            work.Visit(observationPath, 6);
            CheckUtc(observation.UtcStatus, observation.UtcTicks, observation.Diagnostic, observationPath);
            work.Visit(lifecyclePath, 9);
            Require(!lifecycle.WallStartUtcTicks.HasValue || (lifecycle.Suspended && IsUtc(lifecycle.WallStartUtcTicks.Value)),
                "InvalidSaveProvenance", lifecyclePath + "/wallStartUtcTicks");
            Require(lifecycle.BoundaryDiagnostic == null || !string.IsNullOrWhiteSpace(lifecycle.BoundaryDiagnostic),
                "InvalidSaveProvenance", lifecyclePath + "/boundaryDiagnostic");
            Require(lifecycle.ExcludedWallDuration == null || lifecycle.ExcludedWallDuration.Numerator.Sign >= 0,
                "InvalidDuration", lifecyclePath + "/excludedWallDuration");

            CheckPending(payload.Time, original, payload.Provenance.DefinitionIdentity, capture.GameplayRevision, work);
        }

        public FeatureValidationResult<ProgressSaveTime> ValidateQueueProjection(ProgressSavePayload predecessor, PrototypePolicySnapshot original,
            IReadOnlyList<ProgressSaveLedger.Interval> intervals, ProgressSaveTime time, long gameplayRevision, ProgressSaveValidationWork work)
        {
            return Result(() =>
            {
                Require(predecessor != null && original != null && intervals != null && time != null && work != null,
                    "InvalidShape", PendingPath);
                Require(intervals.Count <= ProgressSaveLedger.MaximumDetailedIntervals, "SaveHistoryBudgetExceeded", "#/payload/ledger/intervals");
                CheckPending(time, original, predecessor.Provenance.DefinitionIdentity, gameplayRevision, work);
                new ProgressSaveLedgerValidator(predecessor, original, work).ValidateQueueProjection(intervals, time);
                return time;
            });
        }

        private static void CheckPending(ProgressSaveTime time, PrototypePolicySnapshot original, string definitionIdentity,
            long gameplayRevision, ProgressSaveValidationWork work)
        {
            work.Visit(TimePath, 9);
            Require(IsNonnegative(time.ActivePlay), "InconsistentGameTime", TimePath + "/activePlay");
            Require(IsNonnegative(time.Simulation), "InconsistentGameTime", TimePath + "/simulation");
            Require(time.LastCompletedReceipt >= 0, "InvalidTimeSequence", TimePath + "/lastCompletedReceipt");
            Require(IsNonnegative(time.HeadConsumed), "InvalidProgress", TimePath + "/headConsumed");
            if (time.Pending.Count == 0)
            {
                Require(time.HeadConsumed.Numerator.IsZero, "InvalidProgress", TimePath + "/headConsumed");
                return;
            }

            var numbers = new NumericPolicy(work, PendingPath);
            long receipt = time.LastCompletedReceipt;
            for (int index = 0; index < time.Pending.Count; index++)
            {
                string path = Item(PendingPath, index);
                work.Visit(path, 16);
                var segment = time.Pending[index];
                Require(segment != null, "InvalidShape", path);
                Require(receipt < long.MaxValue && segment.Receipt == receipt + 1, "InvalidTimeSequence", path + "/receipt");
                receipt = segment.Receipt;
                Require(segment.Route >= ProgressSaveTime.PendingRoute.Running && segment.Route <= ProgressSaveTime.PendingRoute.OfflineAccepted,
                    "InvalidTimeRoute", path + "/route");
                Require(segment.Duration != null && segment.Duration.Numerator.Sign > 0, "InvalidDuration", path + "/duration");
                if (index == 0)
                {
                    Require(numbers.Compare(time.HeadConsumed, segment.Duration) < 0, "InvalidProgress", TimePath + "/headConsumed");
                }

                Require(segment.Context != null && segment.Context.DefinitionIdentity == definitionIdentity,
                    "InconsistentSaveCapture", path + "/context/definitionIdentity");
                Require(segment.Context.Revision >= 0 && segment.Context.Revision <= gameplayRevision,
                    "InconsistentSaveCapture", path + "/context/revision");
                CheckTargets(segment.ProductionIds, original, work, path + "/productionIds");
                bool offline = segment.Route == ProgressSaveTime.PendingRoute.OfflineAccepted;
                Require(offline == (segment.OfflineSpan != null), "InvalidTimeSequence", path + "/offlineSpan");
                if (offline)
                {
                    var span = segment.OfflineSpan;
                    CheckSpan(span, numbers, work, path + "/offlineSpan");
                    Require(numbers.Compare(segment.Duration, numbers.Subtract(span.To, span.From)) == 0,
                        "InvalidTimeSequence", path + "/offlineSpan");
                }
            }
        }

        internal static HashSet<string> CheckTargets(IReadOnlyList<string> targets, PrototypePolicySnapshot original, ProgressSaveValidationWork work, string path)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < targets.Count; index++)
            {
                work.Visit(path, 3);
                string target = targets[index];
                Require(target != null && original.Automations.ContainsKey(target), "UnknownContentReference", Item(path, index), target);
                Require(set.Add(target), "DuplicateGameplayContent", Item(path, index), target);
            }

            return set;
        }

        internal static void CheckSpan(ProgressSaveTime.OfflineSpan span, NumericPolicy numbers, ProgressSaveValidationWork work, string path)
        {
            work.Visit(path, 7);
            Require(span != null && span.IntervalOrdinal > 0, InvalidAllocation, path + "/intervalOrdinal");
            Require(IsNonnegative(span.From) && IsNonnegative(span.To) && numbers.Compare(span.From, span.To) < 0,
                InvalidAllocation, path);
        }

        internal static void CheckUtc(ProgressSaveObservation.Measurement status, long? ticks, string diagnostic, string path)
        {
            bool measured = status == ProgressSaveObservation.Measurement.Measured;
            Require((measured && ticks.HasValue && IsUtc(ticks.Value) && diagnostic == null) ||
                (status == ProgressSaveObservation.Measurement.Unmeasured && !ticks.HasValue && !string.IsNullOrWhiteSpace(diagnostic)),
                "InvalidSaveProvenance", path + "/utcTicks");
        }

        internal static bool IsNonnegative(ExactValue value)
        {
            return value != null && value.Numerator.Sign >= 0;
        }

        internal static string Item(string path, int index)
        {
            return path + "/" + index.ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsUtc(long ticks)
        {
            return ticks >= 0 && ticks <= DateTime.MaxValue.Ticks;
        }
    }
}
