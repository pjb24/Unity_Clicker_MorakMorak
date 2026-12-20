using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        public FeatureValidationResult<OfflineSettlementWriteCandidate> PrepareOfflineSettlementWrite(ProgressSaveAdmission.Binding binding,
            OfflineSettlementCandidate settlement, Guid? generationId = null, NumericBudget budget = null)
        {
            var queue = PrepareOfflineSettlementQueue(binding, settlement, generationId, budget);
            if (!queue.IsValid) { return FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(queue.Error); }
            var envelope = binding.Session.CreateOfflineSettlementEnvelope(binding, queue.Value);
            if (!envelope.IsValid) { return FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(envelope.Error); }

            var work = new ProgressSaveValidationWork();
            var encoded = _codec.Encode(envelope.Value, work);
            if (!encoded.IsValid) { return FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(encoded.Error); }
            if (!HasSettlementByteLength(encoded.Value))
            {
                return FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(SettlementByteLengthError());
            }
            var write = new OfflineSettlementWriteCandidate(this, queue.Value, envelope.Value, encoded.Value);
            var checkedBytes = ValidateOfflineSettlementWrite(write, encoded.Value, work);
            if (!checkedBytes.IsValid) { return FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(checkedBytes.Error); }
            return _admission.IsCurrentBinding(binding) && binding.Session.MatchesOfflineHead(queue.Value.Settlement.Head)
                ? FeatureValidationResult<OfflineSettlementWriteCandidate>.Success(write)
                : FeatureValidationResult<OfflineSettlementWriteCandidate>.Failure(new FeatureDiagnostic("StaleOfflineSettlement", "offline.settlement"));
        }

        public FeatureValidationResult<ProgressSaveEnvelope> ValidateOfflineSettlementWrite(OfflineSettlementWriteCandidate write,
            byte[] bytes, ProgressSaveValidationWork work = null)
        {
            if (write == null || !ReferenceEquals(write.Coordinator, this))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("StaleOfflineSettlement", "offline.settlement"));
            }
            if (!HasSettlementByteLength(bytes))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(SettlementByteLengthError());
            }
            work = work ?? new ProgressSaveValidationWork();
            var immutableBytes = (byte[])bytes.Clone();
            var binding = write.Queue.Settlement.Binding;
            var source = binding.Source;
            var decoded = _codec.ReadEnvelope(immutableBytes, binding.Owner, binding.Owner, work);
            var compatibility = new ProgressSaveCompatibility().Evaluate(decoded, binding.Owner, source, source, true, work);
            var verified = ProgressSaveCompatibility.ValidateSettlementWrite(compatibility, write.Queue.Boundary.Basis.File.Original, write.Envelope);
            if (!verified.IsValid) { return verified; }
            var roundTrip = _codec.Encode(verified.Value, work);
            if (!roundTrip.IsValid) { return FeatureValidationResult<ProgressSaveEnvelope>.Failure(roundTrip.Error); }
            return write.MatchesBytes(immutableBytes) && write.MatchesBytes(roundTrip.Value) ? verified
                : FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("OfflineSettlementPayloadMismatch", "#/payload"));
        }

        private static bool HasSettlementByteLength(byte[] bytes) =>
            bytes != null && bytes.Length != 0 && bytes.Length <= SavePolicyDocumentLimits.Progress.MaxUtf8Bytes;

        private static FeatureDiagnostic SettlementByteLengthError() =>
            new FeatureDiagnostic("InvalidSaveByteLength", "offline.settlement");
    }
}
