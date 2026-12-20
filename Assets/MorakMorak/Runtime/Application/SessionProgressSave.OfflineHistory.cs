using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        public FeatureValidationResult<OfflineHistoryWriteCandidate> PrepareOfflineHistoryCompaction(ProgressSaveAdmission.Binding binding,
            Result basis, Guid? generationId = null, ProgressSaveValidationWork work = null)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            var error = CheckVerifiedCurrent(binding, basis);
            if (error != null) { return FeatureValidationResult<OfflineHistoryWriteCandidate>.Failure(error); }

            var original = basis.File.Original;
            var pinnedIntervals = new HashSet<long>();
            var session = binding.Session.CaptureOfflineHistoryReferences(original.Payload.Ledger, pinnedIntervals);
            var pinnedGenerations = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in basis.Observation.Files)
            {
                if (file.File.Role != StorageFileRole.PreviousNormal || file.Original == null) { continue; }
                var previous = file.Original.Payload;
                pinnedGenerations.Add(previous.Ledger.GenerationId);
                foreach (var pending in previous.Time.Pending)
                {
                    if (pending.OfflineSpan != null) { pinnedIntervals.Add(pending.OfflineSpan.IntervalOrdinal); }
                }
            }

            work = work ?? new ProgressSaveValidationWork();
            var projection = OfflineHistoryCompaction.Prepare(original, basis.File.VerifiedRestore, generationId ?? Guid.NewGuid(),
                pinnedIntervals, pinnedGenerations, work);
            if (!projection.IsValid) { return CompactionFailure(projection.Error); }
            var encoded = _codec.Encode(projection.Value.Envelope, work);
            if (!encoded.IsValid) { return CompactionFailure(encoded.Error); }
            if (!HasSettlementByteLength(encoded.Value))
            {
                return CompactionFailure(encoded.Value != null && encoded.Value.Length > SavePolicyDocumentLimits.Progress.MaxUtf8Bytes
                    ? new FeatureDiagnostic("SaveInputBudgetExceeded", "bytes", details: "maxUtf8Bytes")
                    : new FeatureDiagnostic("InvalidSaveByteLength", "bytes"));
            }
            var write = new OfflineHistoryWriteCandidate(this, binding, basis, projection.Value, session, encoded.Value);
            var checkedBytes = ValidateOfflineHistoryWrite(write, encoded.Value, work);
            if (!checkedBytes.IsValid) { return CompactionFailure(checkedBytes.Error); }
            return _admission.IsCurrentBinding(binding) && binding.Session.MatchesOfflineHistoryReferences(write.Session)
                ? FeatureValidationResult<OfflineHistoryWriteCandidate>.Success(write)
                : FeatureValidationResult<OfflineHistoryWriteCandidate>.Failure(new FeatureDiagnostic("StaleSaveCapture", "#/payload/capture"));
        }

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateOfflineHistoryWrite(OfflineHistoryWriteCandidate write,
            byte[] bytes, ProgressSaveValidationWork work = null)
        {
            if (write == null || !ReferenceEquals(write.Coordinator, this))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("StaleSaveCapture", "#/payload/capture"));
            }
            if (!HasSettlementByteLength(bytes))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("InvalidSaveByteLength", "bytes"));
            }
            work = work ?? new ProgressSaveValidationWork();
            var immutableBytes = (byte[])bytes.Clone();
            var binding = write.Binding;
            var source = write.Basis.File.ValidationEvidence.Original;
            var decoded = _codec.ReadEnvelope(immutableBytes, binding.Owner, binding.Owner, work);
            var compatibility = new ProgressSaveCompatibility().Evaluate(decoded, binding.Owner, source, binding.Source, true, work);
            var checkedHistory = ProgressSaveCompatibility.ValidateCompactedWrite(compatibility, write.Projection);
            if (!checkedHistory.IsValid) { return checkedHistory; }
            var roundTrip = _codec.Encode(checkedHistory.Value, work);
            if (!roundTrip.IsValid) { return FeatureValidationResult<ProgressSaveEnvelope>.Failure(roundTrip.Error); }
            return write.MatchesBytes(immutableBytes) && write.MatchesBytes(roundTrip.Value) ? checkedHistory
                : FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("OfflineHistoryPayloadMismatch", "#/payload"));
        }

        private static FeatureValidationResult<OfflineHistoryWriteCandidate> CompactionFailure(FeatureDiagnostic error)
        {
            if (error.Code == "SaveInputBudgetExceeded" || error.Code == "SaveValidationBudgetExceeded" || error.Code == "NumericLimitExceeded")
            {
                error = new FeatureDiagnostic("SaveHistoryBudgetExceeded", error.Field, causeId: error.Code, details: error.Details);
            }
            return FeatureValidationResult<OfflineHistoryWriteCandidate>.Failure(error);
        }
    }
}
