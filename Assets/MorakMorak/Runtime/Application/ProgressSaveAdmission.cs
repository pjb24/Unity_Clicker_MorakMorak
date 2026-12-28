using System;
using System.Collections.Generic;
using System.Threading;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    // Share one coordinator across all sessions using a storage service.
    public sealed class ProgressSaveAdmission
    {
        private const string Field = "storage.admission";
        private readonly object _gate = new object();
        private readonly Dictionary<string, Lane> _lanes = new Dictionary<string, Lane>(StringComparer.Ordinal);
        private readonly Dictionary<GameSession, Binding> _bindings = new Dictionary<GameSession, Binding>();

        public enum OperationKind { Save, Read, ReplaceSession, OfflineWrite, Repair }
        public enum AdmissionStatus { Started, Pending, Deferred }
        public enum PendingResolution { None, Canceled, Superseded, Unchanged }

        public sealed class Binding
        {
            internal Binding(ProgressSaveKey owner, GameSession session, ProgressSaveSource source)
            {
                Owner = owner;
                Session = session;
                Source = source;
            }

            public ProgressSaveKey Owner { get; }
            public GameSession Session { get; }
            public ProgressSaveSource Source { get; }
            internal FeatureDiagnostic Check() => Session.CheckProgressContext(Owner, Source);
        }

        public sealed class Intent
        {
            internal Intent(Binding binding, string reason, bool automatic, bool lifecycle)
            {
                Binding = binding;
                Id = Guid.NewGuid();
                Reason = reason;
                IsAutomatic = automatic;
                IsLifecycle = lifecycle;
            }

            public Guid Id { get; }
            public Binding Binding { get; }
            public string Reason { get; }
            public bool IsAutomatic { get; }
            public bool IsLifecycle { get; }
            public PendingResolution Resolution { get; internal set; }
        }

        public sealed class Ticket
        {
            private int _resultDelivered;

            internal Ticket(Binding binding, OperationKind kind, IReadOnlyList<Intent> intents)
            {
                Binding = binding;
                Kind = kind;
                Intents = intents;
                Operation = new StorageOperation(binding.Owner, Guid.NewGuid());
            }

            public Binding Binding { get; }
            public OperationKind Kind { get; }
            public IReadOnlyList<Intent> Intents { get; }
            public StorageOperation Operation { get; }
            internal SessionProgressCapture SealedCapture { get; set; }
            internal bool SaveWorkflowStarted { get; set; }
            internal bool SaveWorkflowSealed { get; set; }
            internal FeatureDiagnostic SealFailure { get; set; }
            internal bool RestoreReadOnly { get; set; }
            internal bool RestoreBusy { get; set; }
            internal bool OfflineFileConfirmed { get; set; }
            internal bool OfflinePublicationHousekeeping { get; set; }
            internal bool OfflineAdopted { get; set; }
            internal bool TryDeliverResult() => Interlocked.Exchange(ref _resultDelivered, 1) == 0;
        }

        public sealed class Result
        {
            internal Result(AdmissionStatus status, Intent intent = null, Ticket ticket = null, FeatureDiagnostic diagnostic = null)
            {
                Status = status;
                Intent = intent;
                Ticket = ticket;
                Diagnostic = diagnostic;
            }

            public AdmissionStatus Status { get; }
            public Intent Intent { get; }
            public Ticket Ticket { get; }
            public FeatureDiagnostic Diagnostic { get; }
        }

        private sealed class Lane
        {
            internal Binding Binding;
            internal Ticket Active;
            internal Ticket Completed;
            internal Ticket RetiredSave;
            internal Ticket ActionHold;
            internal FeatureDiagnostic ActionDiagnostic;
            internal bool Cancelled;
            internal bool ServiceAvailable;
            internal EvidenceState Evidence;
            internal Ticket OfflineEvidenceTicket;
            internal ProgressSaveRecovery.Result OfflineRestoreBasis;
            internal SessionProgressCapture LastConfirmedCapture;
            internal string LastConfirmedVersion;
            internal bool NewGameApproved;
            internal readonly List<Intent> Pending = new List<Intent>();
        }

        public FeatureValidationResult<Binding> Bind(ProgressSaveKey owner, GameSession session, ProgressSaveSource source,
            bool serviceAvailable, out IReadOnlyList<Intent> superseded) =>
            Bind(owner, session, source, serviceAvailable, exclusive: false, out superseded);

        // A product candidate reserves the slot while the host attempts attachment.
        public FeatureValidationResult<Binding> BindExclusive(ProgressSaveKey owner, GameSession session, ProgressSaveSource source) =>
            Bind(owner, session, source, serviceAvailable: true, exclusive: true, out _);

        private FeatureValidationResult<Binding> Bind(ProgressSaveKey owner, GameSession session, ProgressSaveSource source,
            bool serviceAvailable, bool exclusive, out IReadOnlyList<Intent> superseded)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            superseded = Array.Empty<Intent>();
            var diagnostic = session.CheckProgressContext(owner, source);
            if (diagnostic != null)
            {
                return FeatureValidationResult<Binding>.Failure(diagnostic);
            }

            lock (_gate)
            {
                _bindings.TryGetValue(session, out var previous);
                if (previous != null && previous.Owner.LogicalPath == owner.LogicalPath && ReferenceEquals(previous.Source, source))
                {
                    SetConditions(_lanes[owner.LogicalPath], serviceAvailable, _lanes[owner.LogicalPath].Evidence);
                    return FeatureValidationResult<Binding>.Success(previous);
                }

                if (exclusive && (previous != null || (_lanes.TryGetValue(owner.LogicalPath, out var occupied) && occupied.Binding != null)))
                {
                    return FeatureValidationResult<Binding>.Failure(new FeatureDiagnostic("StorageAdmissionAlreadyBound", Field));
                }

                var removed = new List<Intent>();
                if (previous != null)
                {
                    Retire(previous, removed);
                }

                if (!_lanes.TryGetValue(owner.LogicalPath, out var lane))
                {
                    lane = new Lane();
                    _lanes.Add(owner.LogicalPath, lane);
                }
                else if (lane.Binding != null)
                {
                    Retire(lane.Binding, removed, keepLane: true);
                }

                var binding = new Binding(owner, session, source);
                if (!exclusive) { lane.RetiredSave = null; }
                lane.Binding = binding;
                lane.ServiceAvailable = serviceAvailable;
                _bindings.Add(session, binding);
                superseded = removed.AsReadOnly();
                return FeatureValidationResult<Binding>.Success(binding);
            }
        }

        public bool ConfirmExclusive(Binding binding)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                if (lane == null) { return false; }
                // A published replacement revokes the retired ticket at subsequent admission checks.
                lane.RetiredSave = null;
                return true;
            }
        }

        public IReadOnlyList<Intent> Detach(Binding binding)
        {
            lock (_gate)
            {
                var removed = new List<Intent>();
                if (CurrentLane(binding) != null)
                {
                    Retire(binding, removed);
                }

                return removed.AsReadOnly();
            }
        }

        internal IReadOnlyList<Intent> DetachClosedSession(Binding binding)
        {
            lock (_gate)
            {
                var removed = new List<Intent>();
                var lane = CurrentLane(binding);
                if (lane != null)
                {
                    var active = lane.Active;
                    if (active != null && ReferenceEquals(active.Binding, binding))
                    {
                        if (active.RestoreReadOnly && !active.RestoreBusy)
                        {
                            binding.Session.ExitRestoreBoundary(active);
                            Complete(active);
                        }
                        else if (active.Kind == OperationKind.Save && !active.SaveWorkflowStarted)
                        {
                            active.SealFailure = new FeatureDiagnostic("SessionClosed", Field);
                            Complete(active);
                        }
                        else if (active.SaveWorkflowSealed && !lane.Cancelled)
                        {
                            lane.RetiredSave = active;
                        }
                    }

                    Retire(binding, removed);
                }

                return removed.AsReadOnly();
            }
        }

        public FeatureDiagnostic UpdateConditions(Binding binding, bool serviceAvailable, EvidenceState evidence)
        {
            var diagnostic = binding.Check();
            if (diagnostic != null)
            {
                return diagnostic;
            }

            lock (_gate)
            {
                var lane = CurrentLane(binding);
                if (lane == null)
                {
                    return Stale();
                }

                SetConditions(lane, serviceAvailable, evidence);
                return null;
            }
        }

        public Result Request(Binding binding, OperationKind kind, string reason) => Request(binding, kind, reason, automatic: false);

        internal Result RequestAutomaticSave(Binding binding, bool waitForCompletion = false) =>
            Request(binding, OperationKind.Save, "AutomaticForeground", automatic: true, waitForCompletion: waitForCompletion);

        internal Result RequestLifecycleSave(Binding binding, string reason, bool closing, bool waitForCompletion = false) =>
            Request(binding, OperationKind.Save, reason, automatic: false, lifecycle: true, closing: closing,
                waitForCompletion: waitForCompletion);

        internal Result RequestManualSave(Binding binding, string reason, bool waitForCompletion) =>
            Request(binding, OperationKind.Save, reason, automatic: false, waitForCompletion: waitForCompletion);

        internal Result RequestRestore(Binding binding, string reason) =>
            Request(binding, OperationKind.ReplaceSession, reason, automatic: false, restoreReadOnly: true);

        internal Result RequestOfflineWrite(Binding binding) =>
            Request(binding, OperationKind.OfflineWrite, "OfflineWrite", automatic: false);

        internal Result RequestRepair(Binding binding) =>
            Request(binding, OperationKind.Repair, "ExplicitRepair", automatic: false);

        internal bool IsCurrentBinding(Binding binding)
        {
            lock (_gate) { return CurrentLane(binding) != null; }
        }

        internal FeatureDiagnostic CheckSaveConditions(Binding binding)
        {
            lock (_gate) { return CheckConditions(CurrentLane(binding), OperationKind.Save); }
        }

        private Result Request(Binding binding, OperationKind kind, string reason, bool automatic, bool lifecycle = false,
            bool closing = false, bool restoreReadOnly = false, bool waitForCompletion = false)
        {
            if (kind != OperationKind.Save && kind != OperationKind.Read && kind != OperationKind.ReplaceSession
                && kind != OperationKind.OfflineWrite && kind != OperationKind.Repair)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("A storage request requires a reason.", nameof(reason));
            }

            var diagnostic = binding.Check();
            if (diagnostic != null)
            {
                return Deferred(diagnostic);
            }

            lock (_gate)
            {
                var lane = CurrentLane(binding);
                diagnostic = CheckConditions(lane, kind, restoreReadOnly);
                if (diagnostic != null)
                {
                    return Deferred(diagnostic);
                }

                if (automatic && !lane.NewGameApproved && lane.LastConfirmedVersion == null)
                {
                    return Deferred(new FeatureDiagnostic("StorageSaveBasisUnavailable", Field));
                }

                bool recoveryRead = kind == OperationKind.Read && lane.Evidence != EvidenceState.Clear;
                if (closing && lane.Active == null && !waitForCompletion)
                {
                    var intent = new Intent(binding, reason, automatic, lifecycle);
                    lane.Pending.Add(intent);
                    var intents = lane.Pending.ToArray();
                    lane.Pending.Clear();
                    return Start(lane, kind, Array.AsReadOnly(intents), intent);
                }

                if (lane.Active == null && !waitForCompletion && (lane.Pending.Count == 0 || recoveryRead))
                {
                    var intent = new Intent(binding, reason, automatic, lifecycle);
                    return Start(lane, kind, Array.AsReadOnly(new[] { intent }), intent, restoreReadOnly);
                }

                if (!closing && kind == OperationKind.Save && (lane.Active == null
                    || (ReferenceEquals(lane.Active.Binding, binding) && !lane.Cancelled && lane.Active.Kind != OperationKind.ReplaceSession)))
                {
                    var previous = automatic ? lane.Pending.Find(intent => intent.IsAutomatic) : null;
                    if (previous != null)
                    {
                        return new Result(AdmissionStatus.Pending, previous);
                    }

                    var intent = new Intent(binding, reason, automatic, lifecycle);
                    lane.Pending.Add(intent);
                    return new Result(AdmissionStatus.Pending, intent);
                }

                return Deferred(new FeatureDiagnostic("StorageAdmissionBusy", Field));
            }
        }

        // The session owner drains an intent after completion, using the holder current at that point.
        public Result TakePending(Binding binding) => TakePending(binding, skipUnchangedAutomatic: false);

        internal Result TakePending(Binding binding, bool skipUnchangedAutomatic)
        {
            var diagnostic = binding.Check();
            if (diagnostic != null)
            {
                return Deferred(diagnostic);
            }

            lock (_gate)
            {
                var lane = CurrentLane(binding);
                diagnostic = CheckConditions(lane, OperationKind.Save);
                if (diagnostic != null)
                {
                    return Deferred(diagnostic);
                }

                if (lane.Active != null)
                {
                    return Deferred(new FeatureDiagnostic("StorageAdmissionBusy", Field));
                }

                if (skipUnchangedAutomatic)
                {
                    lane.Pending.RemoveAll(intent =>
                    {
                        if (!intent.IsAutomatic)
                        {
                            return false;
                        }

                        intent.Resolution = PendingResolution.Unchanged;
                        return true;
                    });
                }

                if (lane.Pending.Count == 0)
                {
                    return Deferred(new FeatureDiagnostic("StorageIntentAbsent", Field));
                }

                var intents = lane.Pending.ToArray();
                lane.Pending.Clear();
                return Start(lane, OperationKind.Save, Array.AsReadOnly(intents));
            }
        }

        public FeatureValidationResult<SessionProgressCapture> Capture(Ticket ticket, NumericBudget budget = null) => Capture(ticket, budget, null);

        internal FeatureValidationResult<SessionProgressCapture> Capture(Ticket ticket, NumericBudget budget, long? excludingInterval)
        {
            var binding = ticket.Binding;
            var diagnostic = binding.Check();
            if (diagnostic != null)
            {
                return FeatureValidationResult<SessionProgressCapture>.Failure(diagnostic);
            }

            lock (_gate)
            {
                if (ticket.Kind != OperationKind.Save || EligibleLane(ticket.Operation) == null)
                {
                    return FeatureValidationResult<SessionProgressCapture>.Failure(Stale());
                }

                if (ticket.SealedCapture != null)
                {
                    return FeatureValidationResult<SessionProgressCapture>.Success(ticket.SealedCapture);
                }
            }

            var result = binding.Session.CaptureProgress(binding.Owner, binding.Source, budget, excludingInterval);
            lock (_gate)
            {
                if (EligibleLane(ticket.Operation) == null)
                {
                    return FeatureValidationResult<SessionProgressCapture>.Failure(Stale());
                }

                ticket.SealedCapture = result.Value;
                return result;
            }
        }

        // These checks can run on an IO worker. They inspect only coordinator values.
        public bool IsActiveTicket(StorageOperation operation)
        {
            lock (_gate) { return EligibleLane(operation) != null; }
        }

        public bool IsActiveWriteTicket(StorageOperation operation)
        {
            lock (_gate)
            {
                var lane = EligibleLane(operation);
                return lane != null && lane.Active.Kind != OperationKind.Read && !lane.Active.RestoreReadOnly;
            }
        }

        public ProgressSaveWritePreparation.WriteContext GetWriteContext(StorageOperation operation)
        {
            lock (_gate)
            {
                var lane = EligibleLane(operation);
                if (lane == null || lane.Active.Kind == OperationKind.Read || lane.Active.RestoreReadOnly)
                {
                    return null;
                }

                var binding = lane.Active.Binding;
                return new ProgressSaveWritePreparation.WriteContext(binding, binding.Owner, binding.Source, lane.ServiceAvailable, lane.Evidence);
            }
        }

        // Cancellation revokes eligibility. The lane stays occupied until the IO owner acknowledges completion.
        public bool Cancel(Ticket ticket)
        {
            lock (_gate)
            {
                var lane = ActiveLane(ticket.Operation);
                if (lane == null || lane.Cancelled)
                {
                    return false;
                }

                lane.Cancelled = true;
                if (ticket.OfflineFileConfirmed) { Complete(ticket, EvidenceState.UnresolvedEvidence); }
                return true;
            }
        }

        internal bool RetainOfflineFileConfirmation(Ticket ticket)
        {
            lock (_gate)
            {
                if (ticket.Kind != OperationKind.OfflineWrite || ActiveLane(ticket.Operation) == null) { return false; }
                ticket.OfflineFileConfirmed = true;
                return EligibleLane(ticket.Operation) != null;
            }
        }

        internal Result BeginOfflineReconciliation(Binding binding, Ticket original)
        {
            var diagnostic = binding.Check();
            if (diagnostic != null) { return Deferred(diagnostic); }
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                diagnostic = CheckConditions(lane, OperationKind.Read);
                if (diagnostic != null) { return Deferred(diagnostic); }
                if (!ReferenceEquals(lane.OfflineEvidenceTicket, original))
                {
                    return Deferred(new FeatureDiagnostic("StoragePublicationTicketMismatch", Field));
                }
                return lane.Active == null ? Start(lane, OperationKind.Read, Array.Empty<Intent>())
                    : Deferred(new FeatureDiagnostic("StorageAdmissionBusy", Field));
            }
        }

        internal FeatureDiagnostic ResolveOfflineReconciliation(Ticket reader, Ticket original, ProgressSaveRecovery.Result basis,
            bool published, bool matchesLive, string expectedPrevious, Func<bool> releasePublication, out bool awaitingAdoption, out bool requiresRestore)
        {
            awaitingAdoption = false;
            requiresRestore = false;
            var diagnostic = reader.Binding.Check();
            if (diagnostic != null) { return diagnostic; }
            lock (_gate)
            {
                var lane = EligibleLane(reader.Operation);
                if (lane == null || !ReferenceEquals(lane.OfflineEvidenceTicket, original) || !releasePublication())
                {
                    return new FeatureDiagnostic("StoragePublicationTicketMismatch", Field);
                }

                lane.OfflineEvidenceTicket = null;
                original.OfflinePublicationHousekeeping = false;
                bool sameBinding = ReferenceEquals(reader.Binding, original.Binding);
                bool alreadyAdopted = original.OfflineAdopted && sameBinding && lane.LastConfirmedVersion == basis.ReadVersion;
                awaitingAdoption = published && !original.OfflineAdopted && matchesLive && sameBinding
                    && lane.LastConfirmedVersion == expectedPrevious;
                requiresRestore = published && !awaitingAdoption && !alreadyAdopted;
                lane.OfflineRestoreBasis = requiresRestore ? basis : null;
                lane.Evidence = lane.OfflineRestoreBasis == null ? EvidenceState.Clear : EvidenceState.UnresolvedEvidence;
                original.OfflineFileConfirmed = awaitingAdoption;
                if (awaitingAdoption)
                {
                    lane.Active = original;
                }
                return null;
            }
        }

        internal ProgressSaveRecovery.Result GetOfflineRestoreBasis(Ticket ticket)
        {
            lock (_gate)
            {
                var lane = EligibleLane(ticket.Operation);
                return lane == null || !ticket.RestoreReadOnly ? null : lane.OfflineRestoreBasis;
            }
        }

        internal bool DeferOfflineFileAdoption(Ticket ticket)
        {
            lock (_gate)
            {
                return ticket.OfflineFileConfirmed && Complete(ticket, EvidenceState.UnresolvedEvidence);
            }
        }

        internal FeatureDiagnostic CommitOfflineAdoption(Ticket ticket, ProgressSaveRecovery.Result basis,
            OfflineSettlementWriteCandidate settlement, OfflineHistoryWriteCandidate history, NumericBudget budget)
        {
            lock (_gate)
            {
                var lane = EligibleLane(ticket.Operation);
                string predecessor = settlement == null ? history.ExpectedCurrentVersion : settlement.ExpectedCurrentVersion;
                if (lane == null || !ticket.OfflineFileConfirmed || lane.LastConfirmedVersion != predecessor)
                {
                    return Stale();
                }

                var diagnostic = ticket.Binding.Session.CommitOfflineAdoption(ticket.Binding, basis, settlement, history, budget, out var capture);
                if (diagnostic == null)
                {
                    ticket.OfflineFileConfirmed = false;
                    ticket.OfflineAdopted = true;
                    lane.LastConfirmedCapture = capture ?? lane.LastConfirmedCapture;
                    lane.LastConfirmedVersion = basis.ReadVersion;
                }
                return diagnostic;
            }
        }

        public bool CancelPending(Binding binding, Intent intent)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                if (lane == null || !lane.Pending.Remove(intent))
                {
                    return false;
                }

                intent.Resolution = PendingResolution.Canceled;
                return true;
            }
        }

        public bool Complete(Ticket ticket, EvidenceState evidence = EvidenceState.Clear) => Complete(ticket, evidence, null);

        internal bool Complete(Ticket ticket, EvidenceState evidence, FeatureDiagnostic action, bool writeConfirmed = false)
        {
            lock (_gate)
            {
                var lane = ActiveLane(ticket.Operation);
                if (lane == null)
                {
                    return false;
                }

                lane.Completed = !lane.Cancelled && ReferenceEquals(lane.Binding, ticket.Binding) ? ticket : null;
                lane.Active = null;
                lane.RetiredSave = null;
                lane.Cancelled = false;
                if (writeConfirmed && ReferenceEquals(lane.Binding, ticket.Binding))
                {
                    lane.NewGameApproved = false;
                }

                if (ticket.Kind == OperationKind.OfflineWrite && evidence != EvidenceState.Clear
                    && (evidence == EvidenceState.PublicationOutcomeUnknown || ticket.OfflineFileConfirmed || ticket.OfflinePublicationHousekeeping))
                {
                    lane.OfflineEvidenceTicket = ticket;
                    lane.Evidence = evidence;
                }
                else if (lane.OfflineEvidenceTicket == null && evidence != EvidenceState.Clear)
                {
                    lane.Evidence = evidence;
                }

                if (action != null)
                {
                    lane.ActionHold = ticket;
                    lane.ActionDiagnostic = action;
                }

                if (lane.Binding == null && lane.Evidence == EvidenceState.Clear && lane.ActionHold == null)
                {
                    _lanes.Remove(ticket.Binding.Owner.LogicalPath);
                }

                return true;
            }
        }

        public Ticket GetSaveActionHold(Binding binding)
        {
            if (binding.Check() != null)
            {
                return null;
            }

            lock (_gate)
            {
                var lane = CurrentLane(binding);
                return lane == null ? null : lane.ActionHold;
            }
        }

        internal bool ClearSaveActionHold(Binding binding, Ticket ticket)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                if (lane == null || lane.Active != null || lane.Evidence != EvidenceState.Clear
                    || ticket == null || !ReferenceEquals(lane.ActionHold, ticket))
                {
                    return false;
                }

                lane.ActionHold = null;
                lane.ActionDiagnostic = null;
                return true;
            }
        }

        public bool TryAdoptCompletion(Ticket ticket) => TryAdoptCompletion(ticket, null, null);

        internal bool TryAdoptCompletion(Ticket ticket, SessionProgressCapture confirmedCapture, string confirmedVersion)
        {
            if (ticket.Binding.Check() != null)
            {
                return false;
            }

            lock (_gate)
            {
                var lane = CurrentLane(ticket.Binding);
                if (lane == null || !ReferenceEquals(lane.Completed, ticket))
                {
                    return false;
                }

                lane.Completed = null;
                if (confirmedCapture != null)
                {
                    lane.LastConfirmedCapture = confirmedCapture;
                    lane.LastConfirmedVersion = confirmedVersion;
                }

                return true;
            }
        }

        internal bool TryStartSaveWorkflow(Ticket ticket)
        {
            lock (_gate)
            {
                if (ticket.Kind != OperationKind.Save || ticket.SaveWorkflowStarted || EligibleLane(ticket.Operation) == null)
                {
                    return false;
                }

                ticket.SaveWorkflowStarted = true;
                return true;
            }
        }

        internal bool TryMarkSaveSealed(Ticket ticket)
        {
            lock (_gate)
            {
                if (EligibleLane(ticket.Operation) == null || !ticket.SaveWorkflowStarted)
                {
                    return false;
                }

                ticket.SaveWorkflowSealed = true;
                return true;
            }
        }

        internal SessionProgressCapture LastConfirmedCapture(Binding binding)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                return lane == null ? null : lane.LastConfirmedCapture;
            }
        }

        internal bool MatchesConfirmedVersion(Binding binding, string version)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                return lane != null && version != null && lane.LastConfirmedVersion == version;
            }
        }

        internal bool AllowsRecoverySuccessor(Binding binding, string predecessor, string successor)
        {
            lock (_gate)
            {
                var lane = CurrentLane(binding);
                return lane != null && (lane.LastConfirmedVersion == null || lane.LastConfirmedVersion == predecessor
                    || lane.LastConfirmedVersion == successor);
            }
        }

        internal bool IsInitialCreationApproved(Ticket ticket)
        {
            lock (_gate)
            {
                var lane = EligibleLane(ticket.Operation);
                return lane != null && lane.NewGameApproved && ReferenceEquals(lane.Active, ticket);
            }
        }

        internal FeatureDiagnostic CommitRestore(Ticket ticket, GameSession.PreparedRestore prepared, ProgressSaveRecovery.Result basis,
            out Intent initialSave)
        {
            initialSave = null;
            lock (_gate)
            {
                var lane = EligibleLane(ticket.Operation);
                if (lane == null || !ReferenceEquals(lane.Active, ticket) || !ticket.RestoreReadOnly)
                {
                    return new FeatureDiagnostic("StaleRestoreTarget", "restore");
                }

                bool newGame = basis.Status == Decision.NoData;
                var pinned = lane.OfflineRestoreBasis;
                if (pinned != null && (basis.Status != Decision.ReadReady || basis.ReadVersion != pinned.ReadVersion))
                {
                    return new FeatureDiagnostic("StoragePublicationEvidenceMismatch", "restore");
                }
                if (newGame && lane.NewGameApproved)
                {
                    return new FeatureDiagnostic("StorageNewGameAlreadyStarted", "restore");
                }

                var intent = newGame ? new Intent(ticket.Binding, "NewGameInitialSave", automatic: false, lifecycle: false) : null;
                string currentVersion = basis.Status == Decision.ReadReady ? basis.ReadVersion : null;
                var diagnostic = ticket.Binding.Session.CommitRestore(ticket, prepared, currentVersion != null, out var baseline);
                if (diagnostic == null)
                {
                    lane.LastConfirmedCapture = baseline;
                    lane.LastConfirmedVersion = currentVersion;
                    lane.NewGameApproved = newGame;
                    if (pinned != null)
                    {
                        lane.OfflineRestoreBasis = null;
                        lane.Evidence = EvidenceState.Clear;
                    }
                    if (intent != null)
                    {
                        lane.Pending.Add(intent);
                        initialSave = intent;
                    }
                }

                return diagnostic;
            }
        }

        private static Result Start(Lane lane, OperationKind kind, IReadOnlyList<Intent> intents, Intent intent = null, bool restoreReadOnly = false)
        {
            lane.Completed = null;
            lane.Active = new Ticket(lane.Binding, kind, intents) { RestoreReadOnly = restoreReadOnly };
            return new Result(AdmissionStatus.Started, intent, lane.Active);
        }

        private void Retire(Binding binding, List<Intent> removed, bool keepLane = false)
        {
            var key = binding.Owner.LogicalPath;
            var lane = _lanes[key];
            foreach (var intent in lane.Pending)
            {
                intent.Resolution = PendingResolution.Superseded;
                removed.Add(intent);
            }
            lane.Pending.Clear();
            lane.Binding = null;
            lane.Completed = null;
            lane.LastConfirmedCapture = null;
            lane.LastConfirmedVersion = null;
            lane.NewGameApproved = false;
            if (lane.Active != null && lane.Active.OfflineFileConfirmed)
            {
                lane.OfflineEvidenceTicket = lane.Active;
                lane.Active = null;
                lane.Cancelled = false;
                lane.Evidence = EvidenceState.UnresolvedEvidence;
            }
            _bindings.Remove(binding.Session);
            if (!keepLane && lane.Active == null && lane.Evidence == EvidenceState.Clear && lane.ActionHold == null)
            {
                _lanes.Remove(key);
            }
        }

        private Lane CurrentLane(Binding binding)
        {
            return _lanes.TryGetValue(binding.Owner.LogicalPath, out var lane) && ReferenceEquals(lane.Binding, binding) ? lane : null;
        }

        private Lane ActiveLane(StorageOperation operation)
        {
            return operation != null && _lanes.TryGetValue(operation.Owner.LogicalPath, out var lane)
                && lane.Active != null && ReferenceEquals(lane.Active.Operation, operation) ? lane : null;
        }

        private Lane EligibleLane(StorageOperation operation)
        {
            var lane = ActiveLane(operation);
            return lane != null && !lane.Cancelled && (ReferenceEquals(lane.Binding, lane.Active.Binding) || ReferenceEquals(lane.RetiredSave, lane.Active))
                && CheckConditions(lane, lane.Active.Kind, lane.Active.RestoreReadOnly, lane.Active.Binding) == null ? lane : null;
        }

        private static void SetConditions(Lane lane, bool serviceAvailable, EvidenceState evidence)
        {
            if (lane.OfflineEvidenceTicket != null) { evidence = lane.Evidence; }
            else if (lane.OfflineRestoreBasis != null) { evidence = EvidenceState.UnresolvedEvidence; }
            if (lane.ServiceAvailable != serviceAvailable || lane.Evidence != evidence)
            {
                lane.Cancelled = lane.Active != null;
                lane.Completed = null;
            }

            lane.ServiceAvailable = serviceAvailable;
            lane.Evidence = evidence;
        }

        private static FeatureDiagnostic CheckConditions(Lane lane, OperationKind kind, bool restoreReadOnly = false, Binding activeBinding = null)
        {
            if (lane == null)
            {
                return Stale();
            }

            var binding = activeBinding ?? lane.Binding;
            var diagnostic = ProgressSaveCompatibility.CheckLocalSave(binding.Source, lane.ServiceAvailable);
            if (diagnostic != null || kind == OperationKind.Read || (restoreReadOnly && lane.OfflineRestoreBasis != null))
            {
                return diagnostic;
            }

            return lane.Evidence == EvidenceState.Clear ? lane.ActionDiagnostic : new FeatureDiagnostic(
                lane.Evidence == EvidenceState.PublicationOutcomeUnknown ? "OutcomeUnknown" : "StorageRecoveryEvidenceHeld", Field);
        }

        private static FeatureDiagnostic Stale() => new FeatureDiagnostic("StorageAdmissionStale", Field);
        private static Result Deferred(FeatureDiagnostic diagnostic) => new Result(AdmissionStatus.Deferred, diagnostic: diagnostic);
    }
}
