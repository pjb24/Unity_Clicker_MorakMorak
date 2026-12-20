using System.Linq;
using System.Threading;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        public FeatureValidationResult<SessionProgressCapture> CaptureProgress(ProgressSaveKey owner, ProgressSaveSource source, NumericBudget budget = null) =>
            CaptureProgress(owner, source, budget, null);

        internal FeatureValidationResult<SessionProgressCapture> CaptureProgress(ProgressSaveKey owner, ProgressSaveSource source,
            NumericBudget budget, long? excludingInterval)
        {
            const string field = "#/payload/capture";
            var contextError = CheckProgressContext(owner, source);
            if (contextError != null)
            {
                return Failure<SessionProgressCapture>(contextError);
            }

            var holder = _holder;
            if (holder.Queue != null && holder.Queue.HasBarrier && !holder.Queue.CanCloseWithoutAward(excludingInterval))
            {
                return Failure<SessionProgressCapture>(Diagnostic("OfflineSettlementRequired", "time.pending"));
            }
            var root = holder.Root;
            var pending = holder.Pending;
            var state = root.Gameplay.State;
            var facts = root.Gameplay.Facts;
            var stamp = state.Stamp;
            if (!stamp.Matches(facts.Stamp) || !stamp.Matches(pending.Stamp) || !stamp.Matches(root.Time.Stamp)
                || !ReferenceEquals(stamp.Evaluation, root.Applied.Availability.Stamp) || stamp.DefinitionIdentity != root.Definition.DefinitionIdentity
                || holder.SaveObservation.Revision != holder.ObservationRevision)
            {
                return Failure<SessionProgressCapture>(Diagnostic("InconsistentSaveCapture", field));
            }

            if (!pending.ActivePlay.Equals(root.Time.ActivePlay) || !pending.Simulation.Equals(root.Time.Simulation)
                || pending.LastCompletedReceipt != root.Time.LastCompletedReceipt || !pending.HeadConsumed.Equals(root.Time.HeadConsumed)
                || !ReferenceEquals(pending.RestoreEvidence, root.Time.RestoreEvidence) || !ReferenceEquals(pending.RestoreEvidence, facts.RestoreEvidence))
            {
                return Failure<SessionProgressCapture>(Diagnostic("InconsistentSaveCapture", "#/payload/time"));
            }

            budget = budget ?? new NumericBudget();
            var gameplay = _states.Validate(state, facts, budget);
            if (!gameplay.IsValid)
            {
                return Failure<SessionProgressCapture>(gameplay.Error);
            }

            var time = _time.Validate(pending, budget);
            if (!time.IsValid)
            {
                return Failure<SessionProgressCapture>(time.Error);
            }

            var capture = CreateProgressCapture(owner, source, holder);
            return ReferenceEquals(holder, _holder) && ReferenceEquals(root.Applied, _configuration.Applied)
                ? FeatureValidationResult<SessionProgressCapture>.Success(capture)
                : Failure<SessionProgressCapture>(Diagnostic("StaleSaveCapture", field));
        }

        private static SessionProgressCapture CreateProgressCapture(ProgressSaveKey owner, ProgressSaveSource source, Holder holder)
        {
            var state = holder.Root.Gameplay.State;
            var facts = holder.Root.Gameplay.Facts;
            var pending = holder.Pending;
            var stamp = state.Stamp;
            return new SessionProgressCapture(owner, holder.Root.Definition.Configuration.Revision.ContentRevision, source.Provenance,
                new ProgressSaveState(state.ResourceId, state.Balance, state.Automations),
                new ProgressSaveFacts(facts.ResourceId, facts.TapCount, facts.TapAcquired, facts.ProductionAcquired,
                    facts.TotalAcquired, facts.PurchaseSpent, facts.Automations),
                new ProgressSaveTime(pending.ActivePlay, pending.Simulation, pending.LastCompletedReceipt, pending.HeadConsumed,
                    pending.Pending.Select(ToSaveSegment)),
                holder.SaveObservation, CreateSaveLifecycle(holder),
                new ProgressSaveCapture(stamp.Revision, holder.ObservationRevision), stamp.Owner);
        }

        private static ProgressSaveLifecycle CreateSaveLifecycle(Holder holder) =>
            new ProgressSaveLifecycle(holder.Paused, holder.Suspended, holder.Closed, holder.Faulted,
                holder.WallStart == null ? (long?)null : holder.WallStart.Ticks, holder.BoundaryDiagnostic, holder.ExcludedWallDuration);

        internal bool MatchesProgressCapture(ProgressSaveKey owner, ProgressSaveSource source, SessionProgressCapture capture)
        {
            if (capture == null || CheckProgressContext(owner, source) != null || owner.CheckOwner(capture.Owner) != null
                || !ReferenceEquals(source.Provenance, capture.Provenance))
            {
                return false;
            }

            var holder = _holder;
            if (holder.Queue != null && holder.Queue.HasBarrier)
            {
                return false;
            }
            var stamp = holder.Root.Gameplay.State.Stamp;
            var lifecycle = capture.Lifecycle;
            return ReferenceEquals(stamp.Owner, capture.SessionScope) && stamp.Revision == capture.Capture.GameplayRevision
                && holder.ObservationRevision == capture.Capture.ObservationRevision
                && lifecycle.Paused == holder.Paused && lifecycle.Suspended == holder.Suspended && lifecycle.Closed == holder.Closed
                && lifecycle.TimeFaulted == holder.Faulted && lifecycle.WallStartUtcTicks == (holder.WallStart == null ? (long?)null : holder.WallStart.Ticks)
                && lifecycle.BoundaryDiagnostic == holder.BoundaryDiagnostic && Equals(lifecycle.ExcludedWallDuration, holder.ExcludedWallDuration);
        }

        internal FeatureDiagnostic CheckProgressContext(ProgressSaveKey owner, ProgressSaveSource source)
        {
            const string field = "#/payload/capture";
            if (Thread.CurrentThread.ManagedThreadId != _thread)
            {
                return Diagnostic("SessionThreadMismatch", field);
            }

            if (_busy)
            {
                return Diagnostic("SessionRequestInProgress", field);
            }

            var holder = _holder;
            var root = holder.Root;
            if (holder.Closed)
            {
                return Diagnostic("SessionClosed", field);
            }

            if (owner == null || owner.GameId != root.Definition.Configuration.Revision.GameId
                || owner.GameId != root.Applied.Candidate.Configuration.Revision.GameId)
            {
                return Diagnostic("SaveOwnerMismatch", "#/gameId");
            }

            return MatchesCaptureSource(root, source) && ReferenceEquals(root.Applied, _configuration.Applied)
                ? null : Diagnostic("InconsistentSaveProvenance", "#/payload/provenance");
        }

        private static bool MatchesCaptureSource(SessionSnapshot root, ProgressSaveSource source)
        {
            if (source == null || !ReferenceEquals(root.Definition, source.Definition))
            {
                return false;
            }

            var applied = root.Applied.Candidate.Identity;
            var revision = root.Applied.Candidate.Configuration.Revision;
            var provenance = source.Provenance;
            return applied.Definition == provenance.ConfigurationIdentity && applied.Graph == provenance.GraphIdentity
                && applied.Support == provenance.SupportIdentity && applied.Policy == provenance.FeaturePolicyIdentity
                && revision.ContentRevision == source.Definition.Configuration.Revision.ContentRevision
                && revision.DefinitionSchema == provenance.DefinitionSchema && revision.GraphRevision == provenance.GraphRevision
                && revision.SupportRevision == provenance.SupportRevision && revision.PolicyRevision == provenance.IdentifierPolicyRevision;
        }

        private static ProgressSaveTime.PendingSegment ToSaveSegment(GameplayTimeSegment segment)
        {
            ProgressSaveTime.PendingRoute route;
            switch (segment.Route)
            {
                case GameplayTimeRoute.Running: route = ProgressSaveTime.PendingRoute.Running; break;
                case GameplayTimeRoute.GameplayPause: route = ProgressSaveTime.PendingRoute.GameplayPause; break;
                case GameplayTimeRoute.Suspended: route = ProgressSaveTime.PendingRoute.Suspended; break;
                case GameplayTimeRoute.OfflineAccepted: route = ProgressSaveTime.PendingRoute.OfflineAccepted; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(segment));
            }
            return new ProgressSaveTime.PendingSegment(segment.Receipt, route, segment.Duration, segment.ProductionIds,
                new ProgressSaveTime.PendingContext(segment.Context.DefinitionIdentity, segment.Context.Revision), segment.OfflineSpan);
        }

        private FeatureValidationResult<SessionClockObservation> ReadClockObservation()
        {
            if (_clock is IObservationClockSource paired)
            {
                return paired.ReadObservation();
            }

            var read = _clock.ReadMonotonic();
            if (read == null)
            {
                return Failure<SessionClockObservation>(Diagnostic("TimeSourceUnavailable", "time.source"));
            }

            return read.IsValid ? FeatureValidationResult<SessionClockObservation>.Success(new SessionClockObservation(read.Value))
                : Failure<SessionClockObservation>(read.Error);
        }

        private static ProgressSaveObservation ToSaveObservation(long revision, FeatureValidationResult<UtcBoundarySample> utc)
        {
            if (utc == null)
            {
                return UnmeasuredObservation(revision, "UnpairedObservationUtc");
            }

            if (!utc.IsValid)
            {
                return UnmeasuredObservation(revision, utc.Error.Code);
            }

            long ticks = utc.Value.Ticks;
            return ticks < 0 || ticks > System.DateTime.MaxValue.Ticks ? UnmeasuredObservation(revision, "TimestampOutOfRange")
                : new ProgressSaveObservation(revision, ProgressSaveObservation.Measurement.Measured, ticks, null);
        }

        private static ProgressSaveObservation UnmeasuredObservation(long revision, string reason) =>
            new ProgressSaveObservation(revision, ProgressSaveObservation.Measurement.Unmeasured, null, reason);
    }
}
