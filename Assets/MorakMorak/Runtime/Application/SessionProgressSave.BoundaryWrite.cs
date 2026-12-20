using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Contracts.ProgressSaveLedger;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private static FeatureValidationResult<ProgressSaveEnvelope> OpenSavedBoundary(ProgressSaveAdmission.Binding binding,
            SessionProgressCapture capture, ProgressSaveEnvelope envelope, OfflinePolicySource policy, NumericBudget budget)
        {
            var ledger = envelope.Payload.Ledger;
            if (ledger.Intervals.Any(row => row.End == null))
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("OfflineBoundaryAlreadyOpen", BoundaryField));
            }
            var opening = binding.Session.CaptureOfflineBoundary(binding, budget);
            if (!opening.IsValid) { return FeatureValidationResult<ProgressSaveEnvelope>.Failure(opening.Error); }
            var sample = opening.Value.Observation;
            if (sample.UtcStatus != ProgressSaveObservation.Measurement.Measured)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope);
            }
            if (ledger.NextIntervalOrdinal == long.MaxValue || ledger.Intervals.Count == MaximumDetailedIntervals)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("SaveHistoryBudgetExceeded", BoundaryField));
            }
            var source = new PolicySource(capture.Provenance.DefinitionIdentity, capture.Provenance.SupportIdentity,
                policy.Policy.OfflinePolicySchema, policy.Version);
            var start = ToBoundary(opening.Value.Id, ledger.GenerationId, opening.Value.Role, sample, capture.Lifecycle.Paused);
            var interval = new Interval(ledger.NextIntervalOrdinal, start, null, null, null, source,
                Array.Empty<DispositionSpan>(), ExactValue.Zero);
            return WithBoundaryLedger(capture, new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId,
                ledger.GenerationSequence, ledger.ParentGenerationId, ledger.NextIntervalOrdinal + 1, ledger.Checkpoint,
                ledger.PriorGenerations, ledger.Intervals.Append(interval), ledger.Receipts));
        }

        private static bool CanCloseSavedBoundary(ProgressSaveRecovery.Result basis, OfflineBoundaryLedgerCandidate closure) =>
            ReferenceEquals(basis, closure.Basis) && closure.Interval.End != null && !closure.RequiresAllocation
                && closure.Interval.Spans.All(span => span.Disposition == DispositionKind.Excluded);

        private static FeatureValidationResult<ProgressSaveEnvelope> CloseSavedBoundary(SessionProgressCapture capture,
            ProgressSaveRecovery.Result basis, OfflineBoundaryLedgerCandidate closure)
        {
            var old = basis.File.Original.Payload.Ledger;
            return WithBoundaryLedger(capture, new ProgressSaveLedger(closure.LineageId, closure.Successor.GenerationId,
                closure.Successor.Sequence, closure.Successor.ParentGenerationId, closure.NextIntervalOrdinal, old.Checkpoint,
                closure.PriorGenerations, closure.Intervals, old.Receipts));
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> WithBoundaryLedger(SessionProgressCapture capture, ProgressSaveLedger ledger) =>
            FeatureValidationResult<ProgressSaveEnvelope>.Success(new ProgressSaveEnvelope(
                ProgressSaveEnvelopeHeader.ForWrite(capture.Owner, capture.ContentRevision),
                new ProgressSavePayload(capture.Provenance, capture.State, capture.Facts, capture.Time, capture.Observation,
                    capture.Lifecycle, capture.Capture, ledger)));

        private Request CreateSaveRequest(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode, ProgressSaveRecovery.Result basis,
            StorageFileState current, StorageFileState previous, ProgressSaveEnvelope envelope, bool boundaryWrite)
        {
            if (!boundaryWrite) { return new Request(ticket.Operation, ticket.Binding, mode, basis, current, previous, envelope); }
            // Encoding belongs to the storage job, including this witnessed boundary candidate.
            return new Request(ticket.Operation, ticket.Binding, mode, basis, current, previous, envelope, sealedBytes: null,
                validateSealedBytes: (bytes, work) =>
                {
                    var source = ticket.Binding.Source;
                    var read = _codec.ReadEnvelope(bytes, ticket.Binding.Owner, ticket.Binding.Owner, work);
                    var check = new ProgressSaveCompatibility();
                    var compatible = check.Evaluate(read, ticket.Binding.Owner, source, source, true, work);
                    var verified = check.ValidateRestore(compatible, envelope);
                    if (!verified.IsValid) { return verified; }
                    var canonical = _codec.Encode(envelope, work);
                    if (!canonical.IsValid) { return FeatureValidationResult<ProgressSaveEnvelope>.Failure(canonical.Error); }
                    return bytes.SequenceEqual(canonical.Value) ? verified : FeatureValidationResult<ProgressSaveEnvelope>.Failure(
                        new FeatureDiagnostic("StorageBoundaryCandidateMismatch", BoundaryField));
                });
        }
    }
}
