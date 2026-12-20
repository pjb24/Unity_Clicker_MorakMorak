using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        public sealed class OfflineAdoptionOutcome
        {
            internal OfflineAdoptionOutcome(OfflinePublicationOutcome publication, Result basis, ExactValue acquired,
                IReadOnlyList<OfflineQueueRange> stagedRanges, IReadOnlyList<FeatureDiagnostic> notifications, FeatureDiagnostic adoptionReleaseDiagnostic)
            {
                Publication = publication;
                Basis = basis;
                Acquired = acquired;
                StagedRanges = stagedRanges;
                Notifications = notifications;
                AdoptionReleaseDiagnostic = adoptionReleaseDiagnostic;
            }

            public OfflinePublicationOutcome Publication { get; }
            public Result Basis { get; }
            public ProgressSaveKey Owner => Publication.Owner;
            public Guid OperationId => Publication.Staging.Ticket.Operation.OperationId;
            public ProgressSaveLedger.SettlementReceipt Receipt => Publication.ConfirmedReceipt;
            public ExactValue Acquired { get; }
            public IReadOnlyList<OfflineQueueRange> StagedRanges { get; }
            public IReadOnlyList<FeatureDiagnostic> Notifications { get; }
            public FeatureDiagnostic AdoptionReleaseDiagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic => AdoptionReleaseDiagnostic ?? Publication.ReleaseDiagnostic;
        }

        public FeatureValidationResult<OfflineAdoptionOutcome> AdoptOfflineWrite(OfflinePublicationOutcome outcome, NumericBudget budget = null)
        {
            if (outcome == null || outcome.Status != ProgressSaveWritePreparation.PublicationStatus.WriteConfirmed || !outcome.AwaitingAdoption
                || !ReferenceEquals(outcome.Staging.Owner, this))
            {
                return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(new FeatureDiagnostic("OfflineFileConfirmationRequired", OfflineWriteField));
            }
            var staged = outcome.Staging;
            var ticket = staged.Ticket;
            var session = ticket.Binding.Session;
            if (!session.IsOwnerThread)
            {
                return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(new FeatureDiagnostic("SessionThreadMismatch", OfflineWriteField));
            }
            if (!outcome.TryBeginAdoption())
            {
                return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(new FeatureDiagnostic("OfflineAdoptionAlreadyAttempted", OfflineWriteField));
            }

            var context = _admission.GetWriteContext(ticket.Operation);
            if (context == null)
            {
                _admission.DeferOfflineFileAdoption(ticket);
                return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(StaleOfflineWrite());
            }
            bool adopted = false;
            StorageLease lease = null;
            FeatureDiagnostic release = null;
            Result basis = null;
            try
            {
                if (staged.Settlement != null)
                {
                    var readiness = CheckOfflineStorage(ticket.Binding);
                    if (readiness != null) { return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(readiness); }
                }
                var operation = new StorageOperation(ticket.Binding.Owner, Guid.NewGuid());
                var prepared = PrepareAdoptionBasis(outcome, context, operation);
                if (!prepared.IsValid) { return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(prepared.Error); }
                basis = prepared.Value;

                var acquired = _storage.AcquireLease(operation);
                if (!acquired.IsValid) { return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(acquired.Error); }
                lease = acquired.Value;
                if (!ReferenceEquals(lease.Operation, operation))
                {
                    return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(new FeatureDiagnostic("StorageLeaseMismatch", OfflineWriteField));
                }
                var diagnostic = _storage.CheckLease(lease) ?? basis.Observation.Observer.ConfirmUnderLease(basis.Observation, _storage, lease)
                    ?? _storage.CheckLease(lease)
                    ?? (staged.Settlement == null ? null : CheckOfflineStorage(ticket.Binding))
                    ?? _admission.CommitOfflineAdoption(ticket, basis, staged.Settlement, staged.History, budget ?? new NumericBudget());
                if (diagnostic != null) { return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(diagnostic); }
                adopted = true;
            }
            catch (Exception error) when (error is TimeoutException || error is OperationCanceledException)
            {
                return FeatureValidationResult<OfflineAdoptionOutcome>.Failure(new FeatureDiagnostic("StorageSessionSaveInterrupted", OfflineWriteField,
                    details: error.GetType().Name));
            }
            finally
            {
                if (lease != null) { release = _writer.ReleasePublicationLease(lease); }
                if (adopted)
                {
                    if (release != null) { ticket.OfflinePublicationHousekeeping = true; }
                    var evidence = release == null ? outcome.Evidence : EvidenceState.UnresolvedEvidence;
                    _admission.Complete(ticket, evidence, null, writeConfirmed: true);
                }
                else { _admission.DeferOfflineFileAdoption(ticket); }
            }

            var settlement = staged.Settlement;
            var ranges = session.StagedOfflineRanges;
            var notifications = session.NotifyOfflineAdoption(settlement != null);
            return FeatureValidationResult<OfflineAdoptionOutcome>.Success(new OfflineAdoptionOutcome(outcome, basis,
                settlement == null ? null : settlement.Queue.Settlement.Projection.Production.Acquired, ranges, notifications, release));
        }

        private static FeatureValidationResult<Result> PrepareAdoptionBasis(OfflinePublicationOutcome outcome,
            ProgressSaveWritePreparation.WriteContext context, StorageOperation operation)
        {
            if (outcome.ReconciledBasis != null) { return FeatureValidationResult<Result>.Success(outcome.ReconciledBasis); }
            var verification = outcome.Finalization.Verification;
            var prepared = verification.Publication.Request.Staged.Prepared;
            var previous = prepared.OriginalCurrent;
            var candidate = verification.VerifiedCurrent;
            var compatibility = new ProgressSaveCompatibility();
            var original = outcome.Staging.Settlement == null ? previous.ValidationEvidence.Original : context.Target;
            var checkedSource = compatibility.Evaluate(FeatureValidationResult<ProgressSaveEnvelope>.Success(candidate), operation.Owner,
                original, context.Target, context.LocalSaveServiceAvailable);
            var checkedEnvelope = compatibility.ValidateRestore(checkedSource, prepared.Candidate, out var proof);
            if (!checkedEnvelope.IsValid) { return FeatureValidationResult<Result>.Failure(checkedEnvelope.Error); }

            var current = new ObservedFile(StorageFileId.Current, FileStatus.Valid, verification.Current.Value, original: candidate,
                candidate: candidate, pendingHeadBlock: checkedSource.PendingHeadBlock, validationEvidence: new Evidence(original, prepared.Candidate),
                verifiedRestore: proof);
            var backup = new ObservedFile(StorageFileId.PreviousNormal, FileStatus.Valid, verification.Previous.Value, original: previous.Original,
                candidate: previous.Candidate, pendingHeadBlock: previous.PendingHeadBlock, validationEvidence: previous.ValidationEvidence,
                verifiedRestore: previous.VerifiedRestore);
            var observation = new Observation(prepared.Observation.Observer, operation, context.Target, verification.Directory.Value,
                new List<ObservedFile> { current, backup }, null, null);
            return FeatureValidationResult<Result>.Success(new Result(Decision.ReadReady, observation, current));
        }
    }
}
