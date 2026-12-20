using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Application.ProgressSaveRecovery;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        internal sealed class PreparedRestore
        {
            internal PreparedRestore(SessionSnapshot root, MonotonicClockSample anchor, bool paused, SessionAbsence absence, OfflineQueue queue)
            {
                Root = root;
                Anchor = anchor;
                Paused = paused;
                Absence = absence;
                Queue = queue;
                InputToken = new SessionInputToken(root.Gameplay.State.Stamp.Owner, 0);
            }

            internal SessionSnapshot Root { get; }
            internal SessionInputToken InputToken { get; }
            internal MonotonicClockSample Anchor { get; }
            internal bool Paused { get; }
            internal SessionAbsence Absence { get; }
            internal OfflineQueue Queue { get; }
        }

        internal FeatureValidationResult<PreparedRestore> PrepareRestore(ProgressSaveAdmission.Ticket ticket,
            Result basis, ProgressSaveObservation entryUtc, NumericBudget budget)
        {
            const string field = "restore";
            var candidate = basis.Candidate;
            var diagnostic = CheckRestoreBoundary(ticket) ?? candidate.Header.Owner.CheckOwner(ticket.Binding.Owner);
            if (diagnostic != null) { return Failure<PreparedRestore>(diagnostic); }

            var target = _restoreHolder;
            var applied = target.Root.Applied;
            var definition = target.Root.Definition;
            var payload = candidate.Payload;
            if (_configuration.Lifetime != ConfigurationLifetime.Running
                || definition.DefinitionIdentity != payload.Provenance.DefinitionIdentity)
            {
                return Failure<PreparedRestore>(Diagnostic("StaleRestoreTarget", field));
            }

            var verified = basis.File.VerifiedRestore;
            if (verified == null)
            {
                return Failure<PreparedRestore>(Diagnostic("InconsistentSaveHistory", "#/payload/ledger"));
            }

            var restored = verified.Bind(candidate, applied.Availability.Stamp, definition.DefinitionIdentity);
            if (!restored.IsValid) { return Failure<PreparedRestore>(restored.Error); }

            var stamp = restored.Value.Time.Stamp;
            var state = new GameStateSnapshot(stamp, payload.State.ResourceId, payload.State.Balance, payload.State.Automations);
            var game = _states.Validate(state, restored.Value.Facts, budget);
            if (!game.IsValid) { return Failure<PreparedRestore>(game.Error); }

            var time = restored.Value.Time;
            var checkedTime = _time.Validate(time, budget);
            if (!checkedTime.IsValid) { return Failure<PreparedRestore>(checkedTime.Error); }

            var root = new SessionSnapshot(applied, definition, game.Value, time);
            var absence = PrepareRestartAbsence(basis, entryUtc, budget);
            OfflineQueue queue;
            try { queue = OfflineQueue.FromRestore(basis, time, absence, HasOfflineFeatureBlock(applied), budget); }
            catch (PolicyException error) { return Failure<PreparedRestore>(Diagnostic(error.Code, "offline.queue")); }
            return PrepareExecution(root, target.Paused, absence, queue);
        }

        internal FeatureValidationResult<PreparedRestore> PrepareNewGame(ProgressSaveAdmission.Ticket ticket, NumericBudget budget)
        {
            var diagnostic = CheckRestoreBoundary(ticket);
            if (diagnostic != null) { return Failure<PreparedRestore>(diagnostic); }
            if (_configuration.Lifetime != ConfigurationLifetime.Running)
            {
                return Failure<PreparedRestore>(Diagnostic("StaleRestoreTarget", "restore"));
            }

            var target = _restoreHolder;
            var applied = target.Root.Applied;
            var definition = target.Root.Definition;
            var stamp = new GameplayStamp(new GameplayStamp.Scope(), applied.Availability.Stamp, definition.DefinitionIdentity, 0);
            var initial = _states.CreateInitial(stamp, budget);
            if (!initial.IsValid) { return Failure<PreparedRestore>(initial.Error); }

            var root = new SessionSnapshot(applied, definition, initial.Value, CreateInitialTime(stamp));
            return PrepareExecution(root, target.Paused);
        }

        private FeatureValidationResult<PreparedRestore> PrepareExecution(SessionSnapshot root, bool paused, SessionAbsence absence = null, OfflineQueue queue = null)
        {
            var anchor = ReadMonotonicAnchor();
            return anchor.IsValid ? FeatureValidationResult<PreparedRestore>.Success(new PreparedRestore(root, anchor.Value, paused, absence, queue))
                : Failure<PreparedRestore>(anchor.Error);
        }

        // Called under the admission gate. Updating the holder and its matching baseline
        // involves no user code. The caller notifies after releasing the lease and admission.
        internal FeatureDiagnostic CommitRestore(ProgressSaveAdmission.Ticket ticket, PreparedRestore prepared,
            bool confirmCurrent, out SessionProgressCapture confirmed)
        {
            confirmed = null;
            var diagnostic = CheckRestoreBoundary(ticket);
            if (diagnostic != null) { return diagnostic; }

            var pending = prepared.Absence == null ? null : RetainAbsence(System.Array.Empty<SessionAbsence>(), prepared.Absence, out _);
            var next = new Holder(prepared.Root, prepared.Root.Time, prepared.Anchor, 0, paused: prepared.Paused,
                absence: prepared.Absence, pendingAbsences: pending, queue: prepared.Queue);
            var foregroundEpoch = new object();
            if (confirmCurrent)
            {
                confirmed = CreateProgressCapture(ticket.Binding.Owner, ticket.Binding.Source, next);
            }

            _busy = true;
            _holder = next;
            SaveForegroundEpoch = foregroundEpoch;
            return null;
        }

        internal IReadOnlyList<FeatureDiagnostic> NotifyRestore(PreparedRestore prepared)
        {
            try
            {
                var request = new Request(new NumericBudget(), prepared.Root.Gameplay.State.Stamp.Revision);
                NotifyInputCancellation(request);
                NotifyPublished(prepared.Root, request);
                return request.Notifications.AsReadOnly();
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
