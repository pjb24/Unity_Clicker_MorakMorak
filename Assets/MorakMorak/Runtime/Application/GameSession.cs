using System;
using System.Collections.Generic;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Single-threaded requests; only one immutable holder reference owns live values.
    public sealed partial class GameSession : IDisposable, IGameplayQuerySource
    {
        private readonly FeatureConfigurationWorkspace _configuration;
        private readonly IMonotonicClockSource _clock;
        private readonly GameplayStateValidator _states;
        private readonly SessionTimeModel _time;
        private readonly TapResourceTransition _tap;
        private readonly AutomationPurchaseTransition _purchase;
        private readonly AutomaticProductionTransition _production;
        private readonly GameplayQuery _query;
        private readonly string _tapId;
        private readonly string _purchaseId;
        private readonly string _productionId;
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private Holder _holder;
        private bool _busy;
        public SessionReadSnapshot Current { get { return _holder.Root.Read; } }
        public event Action<SessionReadSnapshot> Published;
        // The session retains command ordering across view detach/rebind and failed commands.
        public long? NextCommandSequence { get { return _holder.HasCommand ? _holder.LastCommand == long.MaxValue ? (long?)null : _holder.LastCommand + 1 : 0; } }

        private sealed class Holder
        {
            internal readonly SessionSnapshot Root;
            internal readonly SessionTimeState Pending;
            internal readonly MonotonicClockSample Anchor;
            internal readonly long ObservationRevision;
            internal readonly ProgressSaveObservation SaveObservation;
            internal readonly bool HasCommand;
            internal readonly long LastCommand;
            internal readonly bool Paused;
            internal readonly bool Faulted;
            internal readonly bool Closed;
            internal readonly bool Suspended;
            internal readonly long InputGeneration;
            internal readonly UtcBoundarySample WallStart;
            internal readonly string BoundaryDiagnostic;
            internal readonly ExactValue ExcludedWallDuration;
            internal readonly SessionAbsence Absence;
            internal readonly IReadOnlyList<SessionAbsence> PendingAbsences;
            internal readonly OfflineQueue Queue;

            internal Holder(SessionSnapshot root, SessionTimeState pending, MonotonicClockSample anchor, long observationRevision,
                bool hasCommand = false, long lastCommand = 0, bool paused = false, bool faulted = false, bool closed = false,
                bool suspended = false, long inputGeneration = 0, UtcBoundarySample wallStart = null, string boundaryDiagnostic = null, ExactValue excludedWallDuration = null,
                ProgressSaveObservation saveObservation = null, SessionAbsence absence = null, IReadOnlyList<SessionAbsence> pendingAbsences = null,
                OfflineQueue queue = null)
            {
                Root = root; Pending = pending; Anchor = anchor; ObservationRevision = observationRevision;
                HasCommand = hasCommand; LastCommand = lastCommand; Paused = paused; Faulted = faulted; Closed = closed;
                Suspended = suspended; InputGeneration = inputGeneration; WallStart = wallStart;
                BoundaryDiagnostic = boundaryDiagnostic; ExcludedWallDuration = excludedWallDuration;
                SaveObservation = saveObservation ?? UnmeasuredObservation(observationRevision,
                    anchor == null ? "NoClockObservation" : "UnpairedObservationUtc");
                Absence = absence;
                PendingAbsences = pendingAbsences ?? Array.Empty<SessionAbsence>();
                Queue = queue;
            }

            internal Holder With(SessionSnapshot root = null, SessionTimeState pending = null, MonotonicClockSample anchor = null,
                long? observationRevision = null, bool? hasCommand = null, long? lastCommand = null, bool? paused = null, bool? faulted = null, bool? closed = null,
                bool? suspended = null, long? inputGeneration = null, UtcBoundarySample wallStart = null, bool clearWall = false,
                string boundaryDiagnostic = null, ExactValue excludedWallDuration = null, bool clearExcluded = false,
                ProgressSaveObservation saveObservation = null, SessionAbsence absence = null, IReadOnlyList<SessionAbsence> pendingAbsences = null,
                OfflineQueue queue = null)
            {
                return new Holder(root ?? Root, pending ?? Pending, anchor ?? Anchor, observationRevision ?? ObservationRevision,
                    hasCommand ?? HasCommand, lastCommand ?? LastCommand, paused ?? Paused, faulted ?? Faulted, closed ?? Closed,
                    suspended ?? Suspended, inputGeneration ?? InputGeneration, clearWall ? null : wallStart ?? WallStart,
                    boundaryDiagnostic ?? BoundaryDiagnostic, clearExcluded ? null : excludedWallDuration ?? ExcludedWallDuration,
                    observationRevision.HasValue ? saveObservation : SaveObservation, absence ?? Absence, pendingAbsences ?? PendingAbsences, queue ?? Queue);
            }
        }

        private sealed class Request
        {
            internal readonly List<FeatureDiagnostic> Notifications = new List<FeatureDiagnostic>();
            internal readonly NumericBudget Budget;
            internal long SettlementRevision;
            internal bool InputPublished;
            internal Request(NumericBudget budget, long revision) { Budget = budget; SettlementRevision = revision; }
        }

        private GameSession(FeatureConfigurationWorkspace configuration, IMonotonicClockSource clock, GameplayStateValidator states,
            SessionSnapshot root, string tapId, string purchaseId, string productionId, FeatureCatalog catalog)
        {
            _configuration = configuration; _clock = clock; _states = states;
            _time = new SessionTimeModel(root.Definition.Policy);
            _tap = new TapResourceTransition(states); _purchase = new AutomationPurchaseTransition(states); _production = new AutomaticProductionTransition(states);
            _tapId = tapId; _purchaseId = purchaseId; _productionId = productionId;
            _query = new GameplayQuery(states, catalog);
            _holder = new Holder(root, root.Time, null, 0);
        }

        // The loader/Bootstrap supplies a bound definition. No existing session is reset on failure.
        public static FeatureValidationResult<GameSession> Create(PrototypeGameDefinition definition, FeatureCatalog catalog,
            FeatureDependencyGraph graph, IConfigurationCodec codec, IMonotonicClockSource clock, bool allowTestSupport = false)
        {
            if (catalog == null || graph == null || codec == null || clock == null)
            {
                return Failure<GameSession>(Diagnostic("MissingSessionEnvironment", "session.environment"));
            }
            var bound = PrototypeGameDefinitionValidator.CheckSessionDefinition(definition, allowTestSupport);
            if (!bound.IsValid) { return Failure<GameSession>(bound.Error); }
            if (definition.Configuration.Revision.GraphRevision != graph.Revision)
            {
                return Failure<GameSession>(Diagnostic("StaleGameplayDefinition", "session.graphRevision"));
            }
            var encoded = codec.Encode(definition.Configuration);
            if (!encoded.IsValid) { return Failure<GameSession>(encoded.Error); }
            var workspace = new FeatureConfigurationWorkspace(codec, allowTestSupport);
            var support = new FeatureSupportInput(definition.Configuration.Revision.SupportRevision, definition.Configuration.IsTestSupport, definition.Configuration.Support);
            var prepared = workspace.Open(encoded.Value, definition.Configuration.Items, catalog, graph, support, definition.Configuration.Revision.PolicyRevision);
            if (!prepared.IsValid) { return Failure<GameSession>(prepared.Error); }
            var transition = workspace.Transition(ConfigurationLifetime.Initializing);
            if (!transition.IsValid) { return Failure<GameSession>(transition.Error); }
            var applied = workspace.Apply(prepared.Value, ConfigurationRestoreContext.NewGame());
            if (!applied.IsValid) { return Failure<GameSession>(applied.Error); }
            var stamp = new GameplayStamp(new GameplayStamp.Scope(), applied.Value.Availability.Stamp, definition.DefinitionIdentity, 0);
            var states = new GameplayStateValidator(catalog, definition.Policy, definition.DefinitionIdentity);
            var initial = states.CreateInitial(stamp, new NumericBudget());
            if (!initial.IsValid) { workspace.Transition(ConfigurationLifetime.Closed); return Failure<GameSession>(initial.Error); }
            string tap = Role(catalog, "TapResource"), purchase = Role(catalog, "AutomationPurchase"), production = Role(catalog, "AutomaticProduction");
            if (tap == null || purchase == null || production == null)
            {
                workspace.Transition(ConfigurationLifetime.Closed);
                return Failure<GameSession>(Diagnostic("MissingFeatureRole", "session.roles"));
            }
            var time = CreateInitialTime(stamp);
            var root = new SessionSnapshot(applied.Value, definition, initial.Value, time);
            transition = workspace.Transition(ConfigurationLifetime.Running);
            if (!transition.IsValid) { return Failure<GameSession>(transition.Error); }
            return FeatureValidationResult<GameSession>.Success(new GameSession(workspace, clock, states, root, tap, purchase, production, catalog));
        }

        private static SessionTimeState CreateInitialTime(GameplayStamp stamp) =>
            new SessionTimeState(stamp, ExactValue.Zero, ExactValue.Zero, 0, ExactValue.Zero, Array.Empty<GameplayTimeSegment>());

        public FeatureValidationResult<GameplayQuerySnapshot> ReadGameplay()
        {
            if (_holder.Closed) { return Failure<GameplayQuerySnapshot>(Diagnostic("SessionClosed", "query")); }
            if (Thread.CurrentThread.ManagedThreadId != _thread) { return Failure<GameplayQuerySnapshot>(Diagnostic("SessionThreadMismatch", "query")); }
            SessionSnapshot source = _holder.Root;
            return _query.Read(source.Gameplay, source.Applied.Availability, new NumericBudget());
        }

        public GameSessionResult Tap(GameplayStamp expected, long sequence, NumericBudget budget = null)
        {
            return Input(expected, sequence, null, null, false, budget);
        }

        public GameSessionResult Purchase(GameplayStamp expected, long sequence, string automationId, ExactValue quantity, NumericBudget budget = null)
        {
            return Input(expected, sequence, automationId, quantity, true, budget);
        }

        private GameSessionResult Input(GameplayStamp expected, long sequence, string id, ExactValue quantity, bool purchase, NumericBudget budget,
            SessionInputToken token = null, bool requireToken = false)
        {
            return Run(request =>
            {
                Holder entry = _holder;
                var admission = purchase ? _configuration.CheckItem(entry.Root.Applied, _purchaseId, id, null)
                    : _configuration.CheckFeature(entry.Root.Applied, _tapId);
                if (!admission.IsValid) { return admission.Error; }
                if (entry.Paused) { return Diagnostic("GameplayPaused", "session.lifetime"); }
                FeatureDiagnostic context = CheckExpected(expected);
                if (context != null) { return context; }
                if (requireToken && (token == null || !ReferenceEquals(token.Owner, entry.Root.Gameplay.State.Stamp.Owner) || token.Generation != entry.InputGeneration))
                {
                    return Diagnostic("StaleSessionInput", "command.inputGeneration");
                }
                if (sequence < 0) { return Diagnostic("InvalidGameCommandSequence", "command.sequence"); }
                if (entry.HasCommand && sequence <= entry.LastCommand) { return Diagnostic("DuplicateGameCommand", "command.sequence"); }
                _holder = entry.With(hasCommand: true, lastCommand: sequence);
                FeatureDiagnostic error = ObserveCore(request.Budget);
                if (error != null) { return error; }
                if (_holder.Pending.Pending.Count > TimePolicy.MaximumSegments) { return Diagnostic("PendingTimeNotSettled", "session.pending"); }
                if (_holder.Pending.Pending.Count > 0 || OfflineAtHead(_holder))
                {
                    error = Settle(request, _holder.Pending.Pending.Count, null);
                    if (error != null) { return error; }
                }
                // Only settlements performed by this admitted request may advance its expected revision.
                Holder input = _holder;
                FeatureValidationResult<GameTransitionCandidate> candidate = null;
                var dispatch = purchase ? _configuration.ExecuteItem(input.Root.Applied, _purchaseId, id, null,
                    () => candidate = _purchase.CreateCandidate(input.Root.Gameplay, new PurchaseAutomationCommand(input.Root.Gameplay.State.Stamp, id, quantity), request.Budget))
                    : _configuration.ExecuteFeature(input.Root.Applied, _tapId,
                    () => candidate = _tap.CreateCandidate(input.Root.Gameplay, new TapCommand(input.Root.Gameplay.State.Stamp), request.Budget));
                if (!dispatch.IsValid) { return dispatch.Error; }
                if (!candidate.IsValid) { return candidate.Error; }
                SessionTimeState afterTime = Rebind(input.Pending, candidate.Value.Snapshot.State.Stamp);
                error = Publish(input, candidate.Value, afterTime, request);
                if (error == null) { request.InputPublished = true; }
                return error;
            }, budget, blocksDuringRestore: true);
        }

        public GameSessionResult Observe(NumericBudget budget = null)
        {
            return Run(request => ObserveCore(request.Budget), budget, blocksDuringRestore: true);
        }

        public GameSessionResult Advance(int segmentCount = TimePolicy.MaximumSegments, ExactValue lastDuration = null, NumericBudget budget = null)
        {
            return Run(request =>
            {
                if (_holder.Suspended) { return Diagnostic("SessionSuspended", "session.lifetime"); }
                if (segmentCount <= 0 || segmentCount > TimePolicy.MaximumSegments) { return Diagnostic("TimeBatchLimitExceeded", "command.segmentCount"); }
                if (_holder.Pending.Pending.Count == 0)
                {
                    return OfflineAtHead(_holder) ? Diagnostic("OfflineSettlementRequired", "time.pending") : null;
                }
                return Settle(request, Math.Min(segmentCount, _holder.Pending.Pending.Count), lastDuration);
            }, budget, blocksDuringRestore: true);
        }

        public GameSessionResult SetGameplayPaused(bool paused)
        {
            return Run(request => ChangePause(paused, request), null);
        }

        public GameSessionResult Close()
        {
            return Run(request =>
            {
                var closing = _configuration.Transition(ConfigurationLifetime.Closing);
                if (!closing.IsValid) { return closing.Error; }
                var closed = _configuration.Transition(ConfigurationLifetime.Closed);
                if (!closed.IsValid) { return closed.Error; }
                _holder = _holder.With(closed: true);
                NotifyInputCancellation(request);
                Published = null;
                InputCancelled = null;
                return null;
            }, null);
        }

        private FeatureDiagnostic ObserveCore(NumericBudget budget)
        {
            try { return ObserveValue(budget); }
            catch (PolicyException error) { return Diagnostic(error.Code, "time.sample"); }
        }

        private FeatureDiagnostic ObserveValue(NumericBudget budget)
        {
            Holder source = _holder;
            if (source.Suspended) { return Diagnostic("SessionSuspended", "session.lifetime"); }
            if (source.Faulted) { return Diagnostic("TimeSourceFaulted", "time.observation"); }
            FeatureValidationResult<SessionClockObservation> read;
            try { read = ReadClockObservation(); }
            catch (Exception error) { return Diagnostic("TimeSourceUnavailable", "time.source", error.GetType().Name); }
            if (read == null) { return Diagnostic("TimeSourceUnavailable", "time.source"); }
            if (!read.IsValid) { return read.Error; }
            MonotonicClockSample sample = read.Value.Monotonic;
            if (sample == null || string.IsNullOrWhiteSpace(sample.Epoch)) { return Diagnostic("ClockDomainMismatch", "time.sample"); }
            if (sample.Frequency <= 0) { return Diagnostic("InvalidFrequency", "time.sample"); }
            if (source.ObservationRevision == long.MaxValue) { return Diagnostic("ObservationRevisionExhausted", "time.observation"); }
            SessionTimeState pending = source.Pending;
            if (source.Anchor != null)
            {
                ExactValue elapsed = new TimePolicy(new NumericPolicy(budget)).MonotonicDelta(ToPolicy(source.Anchor), ToPolicy(sample));
                if (!source.Paused && !elapsed.Equals(ExactValue.Zero))
                {
                    var ids = new List<string>();
                    foreach (string id in source.Root.Definition.Policy.Automations.Keys)
                    {
                        var permission = _configuration.CheckItem(source.Root.Applied, _productionId, id, null);
                        if (permission.IsValid) { ids.Add(id); }
                        else if (permission.Error.Code != "FeatureUnavailable" && permission.Error.Code != "FeatureItemUnavailable") { return permission.Error; }
                    }
                    long last = pending.Pending.Count == 0 ? pending.LastCompletedReceipt : pending.Pending[pending.Pending.Count - 1].Receipt;
                    if (last == long.MaxValue) { return Diagnostic("TimeSequenceExhausted", "time.receipt"); }
                    if (source.Queue != null && source.Queue.Staged.Count >= SessionTimeState.MaximumPendingSegments - pending.Pending.Count)
                    {
                        return Diagnostic("PendingTimeCapacityExceeded", "time.pending");
                    }
                    var appended = _time.Append(pending, new GameplayTimeSegment(source.Root.Gameplay.State.Stamp, last + 1,
                        GameplayTimeRoute.Running, elapsed, ids), budget);
                    if (!appended.IsValid) { return appended.Error; }
                    pending = appended.Value;
                }
            }
            if (!ReferenceEquals(source, _holder)) { return Diagnostic("StaleSessionObservation", "time.observation"); }
            long revision = source.ObservationRevision + 1;
            _holder = source.With(pending: pending, anchor: sample, observationRevision: revision,
                saveObservation: ToSaveObservation(revision, read.Value.Utc));
            return null;
        }

        private FeatureDiagnostic Settle(Request request, int count, ExactValue lastDuration)
        {
            Holder source = _holder;
            if (OfflineAtHead(source) || (source.Queue != null && source.Queue.HasBarrier && count > 0
                && source.Pending.Pending[count - 1].Receipt > source.Queue.Fence))
            {
                return Diagnostic("OfflineSettlementRequired", "time.pending");
            }
            var command = new ProductionAdvanceCommand(source.Root.Gameplay.State.Stamp, source.Pending.Pending[0].Receipt, source.Pending.HeadConsumed, count, lastDuration);
            FeatureValidationResult<ProductionTransitionCandidate> candidate = null;
            string permitted = null;
            for (int index = 0; index < count; index++)
            {
                if (source.Pending.Pending[index].Route == GameplayTimeRoute.OfflineAccepted)
                {
                    return Diagnostic("OfflineSettlementRequired", "time.pending");
                }
                foreach (string id in source.Pending.Pending[index].ProductionIds)
                {
                    var permission = _configuration.CheckItem(source.Root.Applied, _productionId, id, null);
                    if (!permission.IsValid) { return permission.Error; }
                    permitted = permitted ?? id;
                }
            }
            if (permitted == null)
            {
                // Time-only settlement of captured excluded consumers grants no production permission.
                candidate = _production.CreateCandidate(source.Root.Gameplay, source.Pending, command, request.Budget);
            }
            else
            {
                var dispatch = _configuration.ExecuteItem(source.Root.Applied, _productionId, permitted, null,
                    () => candidate = _production.CreateCandidate(source.Root.Gameplay, source.Pending, command, request.Budget));
                if (!dispatch.IsValid) { return dispatch.Error; }
            }
            if (!candidate.IsValid) { return candidate.Error; }
            FeatureDiagnostic error = Publish(source, candidate.Value.Gameplay, candidate.Value.Time, request);
            if (error == null) { request.SettlementRevision = _holder.Root.Gameplay.State.Stamp.Revision; }
            return error;
        }

        private FeatureDiagnostic Publish(Holder source, GameTransitionCandidate candidate, SessionTimeState time, Request request)
        {
            var game = _states.Validate(candidate.Snapshot.State, candidate.Snapshot.Facts, request.Budget);
            if (!game.IsValid) { return game.Error; }
            var checkedTime = _time.Validate(time, request.Budget);
            if (!checkedTime.IsValid) { return checkedTime.Error; }
            if (!ReferenceEquals(source, _holder) || !ReferenceEquals(source.Root.Applied, _configuration.Applied)
                || _configuration.Lifetime != ConfigurationLifetime.Running || source.Closed
                || !source.Root.Gameplay.State.Stamp.Matches(candidate.Input) || !candidate.Input.SameExecution(candidate.Snapshot.State.Stamp)
                || candidate.Input.Revision == long.MaxValue || candidate.Snapshot.State.Stamp.Revision != candidate.Input.Revision + 1
                || !candidate.Snapshot.State.Stamp.Matches(time.Stamp))
            {
                return Diagnostic("StaleSessionRevision", "session.publication");
            }
            var root = new SessionSnapshot(source.Root.Applied, source.Root.Definition, game.Value, time);
            _holder = source.With(root: root, pending: time);
            NotifyPublished(root, request);
            return null;
        }

        private void NotifyPublished(SessionSnapshot root, Request request)
        {
            Action<SessionReadSnapshot> observers = Published;
            if (observers != null)
            {
                foreach (Action<SessionReadSnapshot> observer in observers.GetInvocationList())
                {
                    try { observer(root.Read); }
                    catch (Exception error) { request.Notifications.Add(Diagnostic("SessionNotificationFailed", "session.notification", error.GetType().Name)); }
                }
            }
        }

        private GameSessionResult Run(Func<Request, FeatureDiagnostic> action, NumericBudget budget, bool blocksDuringRestore = false)
        {
            long entry = Current.Gameplay.State.Stamp.Revision;
            var request = new Request(budget ?? new NumericBudget(), entry);
            FeatureDiagnostic error = _busy ? Diagnostic("SessionRequestInProgress", "session.request")
                : Thread.CurrentThread.ManagedThreadId != _thread ? Diagnostic("SessionThreadMismatch", "session.request")
                : _holder.Closed ? Diagnostic("SessionClosed", "session.lifetime")
                : blocksDuringRestore && _restoreTicket != null ? Diagnostic("SessionRestoreInProgress", "restore") : null;
            if (error == null)
            {
                _busy = true;
                try { error = action(request); }
                catch (PolicyException numeric) { error = Diagnostic(numeric.Code, "session.numeric"); }
                finally { _busy = false; }
            }
            return new GameSessionResult(error, Current, entry, request.SettlementRevision, request.InputPublished, request.Notifications);
        }

        private FeatureDiagnostic CheckExpected(GameplayStamp expected)
        {
            GameplayStamp actual = _holder.Root.Gameplay.State.Stamp;
            if (expected == null) { return Diagnostic("StaleSessionRevision", "command.expected"); }
            if (!actual.SameExecution(expected)) { return Diagnostic("SessionOwnerMismatch", "command.owner"); }
            return actual.Revision == expected.Revision ? null : Diagnostic("StaleSessionRevision", "command.revision");
        }

        private static SessionTimeState Rebind(SessionTimeState time, GameplayStamp stamp)
        {
            return new SessionTimeState(stamp, time.ActivePlay, time.Simulation, time.LastCompletedReceipt,
                time.HeadConsumed, time.Pending, time.RestoreEvidence);
        }

        private static TimePolicy.ClockSample ToPolicy(MonotonicClockSample sample) { return new TimePolicy.ClockSample(sample.Epoch, sample.Counter, sample.Frequency); }
        private static FeatureDiagnostic Diagnostic(string code, string field, string details = null) { return new FeatureDiagnostic(code, field, details: details); }
        private static FeatureValidationResult<T> Failure<T>(FeatureDiagnostic error) where T : class { return FeatureValidationResult<T>.Failure(error); }
        private static string Role(FeatureCatalog catalog, string name)
        {
            foreach (var row in catalog.Definitions.Values) { if (row.DocumentName == name) { return row.Id; } }
            return null;
        }
    }
}
