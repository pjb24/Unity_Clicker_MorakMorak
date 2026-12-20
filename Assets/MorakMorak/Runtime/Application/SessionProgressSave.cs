using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Application.ProgressSaveWritePreparation;
using static MorakMorak.Application.ProgressSaveStorageObserver;

namespace MorakMorak.Application
{
    public sealed partial class SessionProgressSave
    {
        private const string Field = "storage.sessionSave";
        private readonly ProgressSaveAdmission _admission;
        private readonly IStoragePort _storage;
        private readonly IProgressSaveDocumentCodec _codec;
        private readonly ProgressSaveWritePreparation _writer;
        internal ProgressSaveAdmission Admission => _admission;

        public SessionProgressSave(ProgressSaveAdmission admission, IStoragePort storage, IProgressSaveDocumentCodec codec)
        {
            _admission = admission ?? throw new ArgumentNullException(nameof(admission));
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _writer = new ProgressSaveWritePreparation(storage, _codec);
        }

        public sealed class Work
        {
            private int _started;

            internal Work(SessionProgressSave owner, ProgressSaveAdmission.Ticket ticket, SessionProgressCapture capture, Request request)
            {
                Owner = owner;
                Ticket = ticket;
                Capture = capture;
                Request = request;
            }

            internal SessionProgressSave Owner { get; }
            internal Request Request { get; }
            internal bool TryStart() => Interlocked.Exchange(ref _started, 1) == 0;
            internal Outcome ExecutionOutcome { get; set; }
            public ProgressSaveAdmission.Ticket Ticket { get; }
            public SessionProgressCapture Capture { get; }
        }

        public sealed class Outcome
        {
            internal Outcome(Work work, PublicationStatus status, EvidenceState evidence, FeatureDiagnostic diagnostic,
                FeatureDiagnostic releaseDiagnostic = null, StagingResult staging = null, PrepublicationResult prepublication = null,
                FinalizationResult finalization = null)
            {
                Work = work;
                Status = status;
                Evidence = status == PublicationStatus.NotApplied && evidence == EvidenceState.Clear
                    ? SaveResultPolicy.FailureEvidence(diagnostic) : evidence;
                Diagnostic = diagnostic;
                ReleaseDiagnostic = releaseDiagnostic;
                Staging = staging;
                Prepublication = prepublication;
                Finalization = finalization;
            }

            public Work Work { get; }
            public PublicationStatus Status { get; }
            public EvidenceState Evidence { get; }
            public FeatureDiagnostic Diagnostic { get; }
            public FeatureDiagnostic ReleaseDiagnostic { get; }
            public StagingResult Staging { get; }
            public PrepublicationResult Prepublication { get; }
            public FinalizationResult Finalization { get; }
            public SaveFollowUp FollowUp => SaveResultPolicy.Classify(this);
        }

        // The session owner supplies the verified file basis for the admitted save and explicitly
        // chooses expected-absent creation or normal rotation. The worker receives only sealed values.
        public FeatureValidationResult<Work> Seal(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode,
            ProgressSaveRecovery.Result basis, NumericBudget budget = null) => Seal(ticket, mode, basis, budget, observeForeground: false);

        internal FeatureValidationResult<Work> Seal(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode,
            ProgressSaveRecovery.Result basis, NumericBudget budget, bool observeForeground,
            OfflinePolicySource openingPolicy = null, OfflineBoundaryLedgerCandidate closingBoundary = null,
            bool openObservation = false)
        {
            if (ticket == null || basis == null)
            {
                throw new ArgumentNullException(ticket == null ? nameof(ticket) : nameof(basis));
            }

            var diagnostic = ticket.Binding.Check();
            if (diagnostic != null)
            {
                return FeatureValidationResult<Work>.Failure(diagnostic);
            }

            if (!_admission.TryStartSaveWorkflow(ticket))
            {
                return FeatureValidationResult<Work>.Failure(new FeatureDiagnostic("StorageSaveTicketUnavailable", Field));
            }

            Work work = null;
            FeatureDiagnostic failure = null;
            try
            {
                diagnostic = CheckBasis(ticket, mode, basis);
                if (diagnostic != null)
                {
                    failure = diagnostic;
                    return FeatureValidationResult<Work>.Failure(failure);
                }

                if (observeForeground && ticket.SealedCapture == null && ticket.Binding.Session.HasSaveForeground
                    && !ticket.Binding.Session.Lifecycle.TimeFaulted)
                {
                    budget = budget ?? new NumericBudget();
                    var observation = ticket.Binding.Session.Observe(budget);
                    if (!observation.IsSuccessful)
                    {
                        failure = observation.Error;
                        return FeatureValidationResult<Work>.Failure(failure);
                    }
                }

                if (closingBoundary != null && !CanCloseSavedBoundary(basis, closingBoundary))
                {
                    failure = new FeatureDiagnostic("OfflineApprovalRequired", BoundaryField);
                    return FeatureValidationResult<Work>.Failure(failure);
                }
                var capture = _admission.Capture(ticket, budget, closingBoundary == null ? (long?)null : closingBoundary.Interval.Ordinal);
                if (!capture.IsValid)
                {
                    failure = capture.Error;
                    return FeatureValidationResult<Work>.Failure(failure);
                }

                var envelope = BuildEnvelope(capture.Value, basis.Candidate);
                if (!envelope.IsValid)
                {
                    failure = envelope.Error;
                    return FeatureValidationResult<Work>.Failure(failure);
                }

                if (closingBoundary != null)
                {
                    envelope = CloseSavedBoundary(capture.Value, basis, closingBoundary);
                }
                else if (openingPolicy != null && (capture.Value.Lifecycle.Suspended || openObservation))
                {
                    envelope = OpenSavedBoundary(ticket.Binding, capture.Value, envelope.Value, openingPolicy, budget);
                }
                if (!envelope.IsValid)
                {
                    failure = envelope.Error;
                    return FeatureValidationResult<Work>.Failure(failure);
                }

                var observed = basis.Observation.Files;
                var current = observed.First(file => file.File.Equals(StorageFileId.Current)).Read.State;
                var previous = observed.First(file => file.File.Equals(StorageFileId.PreviousNormal)).Read.State;
                bool boundaryWrite = closingBoundary != null || (openingPolicy != null && (capture.Value.Lifecycle.Suspended || openObservation)
                    && envelope.Value.Payload.Ledger.Intervals.Any(row => row.Start.GenerationId == envelope.Value.Payload.Ledger.GenerationId));
                var request = CreateSaveRequest(ticket, mode, basis, current, previous, envelope.Value, boundaryWrite);
                if (!_admission.TryMarkSaveSealed(ticket))
                {
                    failure = new FeatureDiagnostic("StorageWriteTicketInactive", Field);
                    return FeatureValidationResult<Work>.Failure(failure);
                }

                work = new Work(this, ticket, capture.Value, request);
                return FeatureValidationResult<Work>.Success(work);
            }
            finally
            {
                if (work == null)
                {
                    ticket.SealFailure = failure;
                    var followUp = SaveResultPolicy.ClassifyFailure(failure);
                    _admission.Complete(ticket, SaveResultPolicy.FailureEvidence(failure),
                        followUp == SaveFollowUp.ActionRequired ? failure : null);
                }
            }
        }

        public Outcome Execute(Work work)
        {
            if (work == null)
            {
                throw new ArgumentNullException(nameof(work));
            }

            if (!ReferenceEquals(work.Owner, this) || !work.TryStart())
            {
                return new Outcome(work, PublicationStatus.NotApplied, EvidenceState.Clear,
                    new FeatureDiagnostic("StorageSaveWorkUnavailable", Field));
            }

            Outcome result = null;
            try
            {
                result = ExecuteFileWork(work);
                work.ExecutionOutcome = result;
                return result;
            }
            finally
            {
                var evidence = result == null ? EvidenceState.UnresolvedEvidence : result.Evidence;
                var action = result != null && result.FollowUp == SaveFollowUp.ActionRequired ? result.Diagnostic : null;
                _admission.Complete(work.Ticket, evidence, action, result != null && result.Status == PublicationStatus.WriteConfirmed);
            }
        }

        public bool TryAdopt(Outcome outcome)
        {
            if (!OwnsOutcome(outcome))
            {
                return false;
            }

            bool confirmed = outcome.Status == PublicationStatus.WriteConfirmed;
            return _admission.TryAdoptCompletion(outcome.Work.Ticket, confirmed ? outcome.Work.Capture : null,
                confirmed ? outcome.Finalization.Verification.Current.Value.State.Version : null);
        }

        internal bool OwnsOutcome(Outcome outcome) =>
            outcome != null && ReferenceEquals(outcome.Work.Owner, this) && ReferenceEquals(outcome.Work.ExecutionOutcome, outcome);

        internal FeatureValidationResult<ProgressSaveRecovery.Result> ReadConfirmedBasis(Outcome outcome)
        {
            var verification = outcome.Finalization.Verification;
            var prepared = verification.Publication.Request.Staged.Prepared;
            var binding = outcome.Work.Ticket.Binding;
            var source = binding.Source;
            var envelope = verification.VerifiedCurrent;
            var checkedSource = new ProgressSaveCompatibility().Evaluate(
                FeatureValidationResult<ProgressSaveEnvelope>.Success(envelope), binding.Owner, source, source, true);
            var checkedRead = new ProgressSaveCompatibility().ValidateRestore(checkedSource, prepared.Candidate, out var proof);
            if (!checkedRead.IsValid) { return FeatureValidationResult<ProgressSaveRecovery.Result>.Failure(checkedRead.Error); }

            var current = new ObservedFile(StorageFileId.Current, FileStatus.Valid, verification.Current.Value, original: envelope,
                candidate: checkedRead.Value, pendingHeadBlock: checkedSource.PendingHeadBlock,
                validationEvidence: new Evidence(source, prepared.Candidate), verifiedRestore: proof);
            var old = prepared.OriginalCurrent;
            var previous = old == null
                ? new ObservedFile(StorageFileId.PreviousNormal, FileStatus.Absent, verification.Previous.Value)
                : new ObservedFile(StorageFileId.PreviousNormal, FileStatus.Valid, verification.Previous.Value, original: old.Original,
                    candidate: old.Candidate, pendingHeadBlock: old.PendingHeadBlock, validationEvidence: old.ValidationEvidence,
                    verifiedRestore: old.VerifiedRestore);
            var observation = new Observation(prepared.Observation.Observer, new StorageOperation(binding.Owner, Guid.NewGuid()),
                source, verification.Directory.Value, new List<ObservedFile> { current, previous }, null, null);
            return FeatureValidationResult<ProgressSaveRecovery.Result>.Success(new ProgressSaveRecovery.Result(Decision.ReadReady, observation, current));
        }

        // Reassessment can remove the action hold only for the original ticket and a newly
        // confirmed, compatible file basis. It never clears publication-outcome evidence.
        public FeatureDiagnostic ReassessAction(ProgressSaveAdmission.Binding binding, ProgressSaveAdmission.Ticket failed,
            ProgressSaveRecovery.Result basis)
        {
            var diagnostic = binding.Check();
            if (diagnostic != null)
            {
                return diagnostic;
            }

            if (failed == null || basis == null || !ReferenceEquals(_admission.GetSaveActionHold(binding), failed))
            {
                return new FeatureDiagnostic("StorageActionTicketMismatch", Field);
            }

            var observation = basis.Observation;
            diagnostic = binding.Owner.CheckOwner(observation.Operation.Owner) ?? basis.WriteBlock;
            if (diagnostic != null)
            {
                return diagnostic;
            }

            bool compatible = basis.Status == Decision.ReadReady && _admission.MatchesConfirmedVersion(binding, basis.ReadVersion)
                || basis.Status == Decision.NoData && _admission.LastConfirmedCapture(binding) == null;
            if (!compatible || observation.Operation.OperationId == failed.Operation.OperationId
                || !ReferenceEquals(observation.Target, binding.Source) || !observation.Observer.UsesStorage(_storage))
            {
                return new FeatureDiagnostic("StorageActionEvidenceMismatch", Field);
            }

            diagnostic = observation.Observer.Confirm(observation);
            return diagnostic ?? (_admission.ClearSaveActionHold(binding, failed) ? null
                : new FeatureDiagnostic("StorageActionTicketMismatch", Field));
        }

        public bool HasUnsavedProgress(ProgressSaveAdmission.Binding binding) =>
            !binding.Session.MatchesProgressCapture(binding.Owner, binding.Source, _admission.LastConfirmedCapture(binding));

        public OfflineIntervalEligibility EvaluateOfflineInterval(ProgressSaveAdmission.Binding binding, GameplayStamp expected,
            ProgressSaveRecovery.Result history, long intervalOrdinal, OfflinePolicySource policy, ProgressSaveRecovery.Result start = null)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            return OfflineIntervalEligibility.Evaluate(binding, _storage, history, intervalOrdinal, policy, start,
                () => EvaluateOfflineProduction(binding, expected), history != null && _admission.MatchesConfirmedVersion(binding, history.ReadVersion));
        }

        public FeatureValidationResult<OfflineProductionAvailability> EvaluateOfflineProduction(ProgressSaveAdmission.Binding binding, GameplayStamp expected)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }

            if (!_admission.IsCurrentBinding(binding))
            {
                return FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
            }

            var result = binding.Session.EvaluateOfflineProduction(binding, expected, () => CheckOfflineStorage(binding));
            return _admission.IsCurrentBinding(binding) ? result
                : FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
        }

        public FeatureValidationResult<IReadOnlyList<OfflineQueueRange>> QueueOfflineInterval(ProgressSaveAdmission.Binding binding,
            GameplayStamp expected, OfflineIntervalAllocation allocation, NumericBudget budget = null)
        {
            var admitted = CheckOfflineQueueAdmission(binding, expected, allocation);
            return admitted.IsValid ? binding.Session.QueueOffline(expected, allocation, admitted.Value, budget)
                : FeatureValidationResult<IReadOnlyList<OfflineQueueRange>>.Failure(admitted.Error);
        }

        public FeatureValidationResult<OfflineHeadSlice> PrepareOfflineHead(ProgressSaveAdmission.Binding binding, GameplayStamp expected,
            OfflineIntervalAllocation allocation, ExactValue expectedFrom, ExactValue duration, NumericBudget budget = null)
        {
            var admitted = CheckOfflineQueueAdmission(binding, expected, allocation);
            return admitted.IsValid ? binding.Session.PrepareOfflineHead(expected, allocation, admitted.Value, expectedFrom, duration, budget)
                : FeatureValidationResult<OfflineHeadSlice>.Failure(admitted.Error);
        }

        public FeatureValidationResult<OfflineProductionCalculation> PrepareOfflineProduction(ProgressSaveAdmission.Binding binding, GameplayStamp expected,
            OfflineIntervalAllocation allocation, ExactValue expectedFrom, ExactValue duration, NumericBudget budget = null)
        {
            budget = budget ?? new NumericBudget();
            var head = PrepareOfflineHead(binding, expected, allocation, expectedFrom, duration, budget);
            if (!head.IsValid) { return FeatureValidationResult<OfflineProductionCalculation>.Failure(head.Error); }

            var calculation = binding.Session.CalculateOfflineProduction(head.Value, budget);
            return calculation.IsValid
                ? FeatureValidationResult<OfflineProductionCalculation>.Success(new OfflineProductionCalculation(head.Value, calculation.Value))
                : FeatureValidationResult<OfflineProductionCalculation>.Failure(calculation.Error);
        }

        public FeatureValidationResult<OfflineSettlementCandidate> PrepareOfflineSettlement(ProgressSaveAdmission.Binding binding, GameplayStamp expected,
            OfflineIntervalAllocation allocation, ExactValue expectedFrom, ExactValue duration, NumericBudget budget = null)
        {
            budget = budget ?? new NumericBudget();
            var head = PrepareOfflineHead(binding, expected, allocation, expectedFrom, duration, budget);
            return head.IsValid ? binding.Session.CalculateOfflineSettlement(binding, head.Value, budget)
                : FeatureValidationResult<OfflineSettlementCandidate>.Failure(head.Error);
        }

        public FeatureValidationResult<OfflineSettlementCandidate> RevalidateOfflineSettlement(ProgressSaveAdmission.Binding binding,
            OfflineSettlementCandidate candidate, NumericBudget budget = null)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            if (candidate == null || !ReferenceEquals(candidate.Binding, binding) || !binding.Session.MatchesOfflineHead(candidate.Head))
            {
                return FeatureValidationResult<OfflineSettlementCandidate>.Failure(new FeatureDiagnostic("StaleOfflineSettlement", "offline.settlement"));
            }
            var head = candidate.Head;
            var checkedCandidate = PrepareOfflineSettlement(binding, head.Gameplay.State.Stamp, head.Range.Allocation, head.Span.From, head.Duration, budget);
            if (checkedCandidate.IsValid && !ReferenceEquals(checkedCandidate.Value.Head.QueueVersion, head.QueueVersion))
            {
                return FeatureValidationResult<OfflineSettlementCandidate>.Failure(new FeatureDiagnostic("StaleOfflineSettlement", "offline.settlement"));
            }
            return checkedCandidate;
        }

        private FeatureValidationResult<OfflineProductionAvailability> CheckOfflineQueueAdmission(ProgressSaveAdmission.Binding binding,
            GameplayStamp expected, OfflineIntervalAllocation allocation)
        {
            if (binding == null) { throw new ArgumentNullException(nameof(binding)); }
            if (!_admission.IsCurrentBinding(binding))
            {
                return FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
            }
            var evidence = allocation == null ? null : allocation.Evidence;
            if (evidence == null || !evidence.HasVerifiedStart || !evidence.HasVerifiedPolicy || evidence.Status != OfflineEligibilityStatus.Eligible
                || allocation.Timing.Status != OfflineUtcStatus.Forward || evidence.History.Status != Decision.ReadReady)
            {
                return FeatureValidationResult<OfflineProductionAvailability>.Failure(
                    (evidence == null ? null : evidence.Diagnostic) ?? new FeatureDiagnostic("OfflineApprovalRequired", "offline.queue"));
            }

            var history = evidence.History.Observation;
            var mismatch = binding.Owner.CheckOwner(history.Operation.Owner);
            if (mismatch != null || !history.Observer.UsesStorage(_storage))
            {
                return FeatureValidationResult<OfflineProductionAvailability>.Failure(mismatch
                    ?? new FeatureDiagnostic("StorageObservationMismatch", "offline.queue"));
            }
            var absence = allocation.Absence;
            if (absence != null && absence.RestoreBasis == null)
            {
                var capture = _admission.LastConfirmedCapture(binding);
                if (expected == null || capture == null || !ReferenceEquals(capture.SessionScope, expected.Owner)
                    || !capture.Lifecycle.Suspended || capture.Lifecycle.WallStartUtcTicks != absence.Start.UtcTicks
                    || capture.Capture.ObservationRevision != absence.Start.Revision
                    || !_admission.MatchesConfirmedVersion(binding, evidence.History.ReadVersion))
                {
                    return FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("OfflineStartEvidenceMismatch", "offline.queue"));
                }
            }
            var admitted = binding.Session.EvaluateOfflineProduction(binding, expected, () =>
            {
                try
                {
                    return CheckOfflineStorage(binding) ?? history.Observer.Confirm(history, new StorageOperation(binding.Owner, Guid.NewGuid()))
                        ?? _admission.CheckSaveConditions(binding);
                }
                catch (Exception error)
                {
                    return new FeatureDiagnostic("StorageObservationUnavailable", "offline.queue", details: error.GetType().Name);
                }
            });
            if (!admitted.IsValid) { return admitted; }
            if (!_admission.IsCurrentBinding(binding))
            {
                return FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("StorageAdmissionStale", Field));
            }
            return admitted.Value.IsAvailable ? admitted : FeatureValidationResult<OfflineProductionAvailability>.Failure(
                admitted.Value.StorageDiagnostic ?? new FeatureDiagnostic("OfflineCurrentFeatureBlocked", "offline.queue"));
        }

        private FeatureDiagnostic CheckOfflineStorage(ProgressSaveAdmission.Binding binding)
        {
            var diagnostic = _admission.CheckSaveConditions(binding);
            if (diagnostic != null) { return diagnostic; }

            return ProgressSaveWritePreparation.CheckPublicationCapabilities(_storage, binding.Owner, StorageGuarantees.AtomicReplaceWithBackup)
                ?? _admission.CheckSaveConditions(binding);
        }

        private Outcome ExecuteFileWork(Work work)
        {
            bool publicationEntered = false;
            try
            {
                return Write(work, ref publicationEntered);
            }
            catch (Exception error)
            {
                return new Outcome(work, publicationEntered ? PublicationStatus.OutcomeUnknown : PublicationStatus.NotApplied,
                    publicationEntered ? EvidenceState.PublicationOutcomeUnknown : EvidenceState.UnresolvedEvidence,
                    new FeatureDiagnostic("StorageSessionSaveInterrupted", Field, details: error.GetType().Name));
            }
        }

        private Outcome Write(Work work, ref bool publicationEntered)
        {
            var context = _admission.GetWriteContext(work.Ticket.Operation);
            if (context == null)
            {
                return Failed(work, new FeatureDiagnostic("StorageWriteTicketInactive", Field));
            }

            var prepared = _writer.Prepare(work.Request, context.Target, context.LocalSaveServiceAvailable,
                _admission.IsActiveWriteTicket, context.EvidenceState);
            if (prepared.Candidate == null)
            {
                return Failed(work, prepared.Diagnostic, prepared.ReleaseDiagnostic);
            }

            var staged = _writer.Stage(prepared.Candidate);
            if (staged.Verified == null)
            {
                bool evidence = staged.ReleaseDiagnostic != null || (staged.Write != null
                    && (staged.Write.Status != StorageMutationStatus.NotApplied || staged.Observed != null));
                return new Outcome(work, PublicationStatus.NotApplied, evidence ? EvidenceState.UnresolvedEvidence : EvidenceState.Clear,
                    staged.Diagnostic, staged.ReleaseDiagnostic, staging: staged);
            }

            var ready = _writer.ConfirmForPublication(staged.Verified, _admission.GetWriteContext);
            if (ready.Ready == null)
            {
                return new Outcome(work, PublicationStatus.NotApplied, EvidenceState.UnresolvedEvidence,
                    ready.Diagnostic, ready.ReleaseDiagnostic, staging: staged, prepublication: ready);
            }

            publicationEntered = true;
            var published = _writer.Publish(ready.Ready);
            var final = _writer.FinalizePublication(_writer.VerifyPublication(published));
            return new Outcome(work, final.Status, final.EvidenceState, final.Diagnostic, final.ReleaseDiagnostic, finalization: final);
        }

        private FeatureDiagnostic CheckBasis(ProgressSaveAdmission.Ticket ticket, StoragePublishMode mode, ProgressSaveRecovery.Result basis)
        {
            var observation = basis.Observation;
            var diagnostic = ticket.Operation.Owner.CheckOwner(observation.Operation.Owner) ?? basis.WriteBlock;
            if (diagnostic != null)
            {
                return diagnostic;
            }

            if (!observation.Observer.UsesStorage(_storage) || !ReferenceEquals(observation.Target, ticket.Binding.Source))
            {
                return new FeatureDiagnostic("StorageObservationMismatch", Field);
            }

            if (mode == StoragePublishMode.Rotate && basis.Status == Decision.ReadReady
                && !_admission.MatchesConfirmedVersion(ticket.Binding, basis.ReadVersion))
            {
                return new FeatureDiagnostic("StorageSaveBaselineUnbound", Field);
            }

            if (mode == StoragePublishMode.Create && basis.Status == Decision.NoData)
            {
                return _admission.IsInitialCreationApproved(ticket) ? null : new FeatureDiagnostic("StorageNewGameApprovalRequired", Field);
            }

            return mode == StoragePublishMode.Rotate && basis.Status == Decision.ReadReady
                ? null : new FeatureDiagnostic("StorageWriteIntentMismatch", Field);
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> BuildEnvelope(SessionProgressCapture capture, ProgressSaveEnvelope predecessor)
        {
            string generation = Guid.NewGuid().ToString("N");
            var old = predecessor == null ? null : predecessor.Payload.Ledger;
            ProgressSaveLedger ledger;
            if (old == null)
            {
                ledger = new ProgressSaveLedger(Guid.NewGuid().ToString("N"), generation, 1, null, 1,
                    new ProgressSaveLedger.HistoryCheckpoint(0, ExactValue.Zero, Array.Empty<ProgressSaveLedger.ProductionDelta>(), null),
                    Array.Empty<ProgressSaveLedger.GenerationLink>(), Array.Empty<ProgressSaveLedger.Interval>(),
                    Array.Empty<ProgressSaveLedger.SettlementReceipt>());
            }
            else
            {
                if (old.GenerationSequence == long.MaxValue || old.PriorGenerations.Count == ProgressSaveLedger.MaximumPriorGenerations)
                {
                    return FeatureValidationResult<ProgressSaveEnvelope>.Failure(new FeatureDiagnostic("SaveHistoryBudgetExceeded", "#/payload/ledger/priorGenerations"));
                }

                var link = new ProgressSaveLedger.GenerationLink(old.GenerationId, old.GenerationSequence, old.ParentGenerationId);
                ledger = new ProgressSaveLedger(old.LineageId, generation, old.GenerationSequence + 1, old.GenerationId,
                    old.NextIntervalOrdinal, old.Checkpoint, old.PriorGenerations.Append(link), old.Intervals, old.Receipts);
            }

            var payload = new ProgressSavePayload(capture.Provenance, capture.State, capture.Facts, capture.Time,
                capture.Observation, capture.Lifecycle, capture.Capture, ledger);
            return FeatureValidationResult<ProgressSaveEnvelope>.Success(
                new ProgressSaveEnvelope(ProgressSaveEnvelopeHeader.ForWrite(capture.Owner, capture.ContentRevision), payload));
        }

        private static Outcome Failed(Work work, FeatureDiagnostic diagnostic, FeatureDiagnostic release = null) =>
            new Outcome(work, PublicationStatus.NotApplied, release == null ? EvidenceState.Clear : EvidenceState.UnresolvedEvidence, diagnostic, release);
    }
}
