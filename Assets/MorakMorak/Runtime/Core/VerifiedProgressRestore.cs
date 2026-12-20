using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class VerifiedProgressRestore
    {
        private readonly ProgressSaveEnvelope _candidate;
        private readonly ExactValue _consumed;
        private readonly IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> _production;

        internal VerifiedProgressRestore(ProgressSaveEnvelope candidate, ExactValue consumed,
            IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> production)
        {
            _candidate = candidate;
            _consumed = consumed;
            _production = production;
        }

        internal bool IsFor(ProgressSaveEnvelope envelope) => ReferenceEquals(_candidate, envelope);

        internal bool MatchesTotals(ExactValue consumed, IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> production)
        {
            if (!_consumed.Equals(consumed) || _production.Count != production.Count) { return false; }
            foreach (var row in production)
            {
                if (!_production.TryGetValue(row.Key, out var old) || !old.Cycles.Equals(row.Value.Cycles)
                    || !old.Amount.Equals(row.Value.Amount)) { return false; }
            }
            return true;
        }

        internal ExactValue CheckSettlementHistory(ProgressSaveEnvelope original, FactSnapshot facts)
        {
            const string field = "#/payload/ledger";
            GameplayModelRules.Require(ReferenceEquals(original, _candidate)
                && facts.Stamp.DefinitionIdentity == original.Payload.Provenance.DefinitionIdentity,
                "InconsistentSaveHistory", field);
            var restored = facts.RestoreEvidence as BoundProgress;
            GameplayModelRules.Require(restored == null ? _consumed.Equals(ExactValue.Zero) && _production.Count == 0
                : restored.MatchesHistory(original.Payload.Ledger.LineageId, _consumed, _production),
                "InconsistentSaveHistory", field);
            return _consumed;
        }

        public FeatureValidationResult<BoundProgress> Bind(ProgressSaveEnvelope candidate, FeatureEvaluationStamp evaluation, string definitionIdentity)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(ReferenceEquals(candidate, _candidate) && evaluation != null
                    && evaluation.Configuration.GameId == candidate.Header.Owner.GameId
                    && definitionIdentity == candidate.Payload.Provenance.DefinitionIdentity,
                    "InconsistentSaveCapture", "#/payload/capture");
                var stamp = new GameplayStamp(new GameplayStamp.Scope(), evaluation, definitionIdentity, candidate.Payload.Capture.GameplayRevision);
                return new BoundProgress(candidate.Payload, stamp, _consumed, _production);
            });
        }

        public FeatureValidationResult<BoundProgress> BindSettlement(ProgressSaveEnvelope candidate, GameplayStamp predecessor)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(ReferenceEquals(candidate, _candidate) && predecessor != null
                    && predecessor.Evaluation.Configuration.GameId == candidate.Header.Owner.GameId
                    && predecessor.DefinitionIdentity == candidate.Payload.Provenance.DefinitionIdentity
                    && predecessor.Revision < long.MaxValue && predecessor.Revision + 1 == candidate.Payload.Capture.GameplayRevision,
                    "InconsistentSaveCapture", "#/payload/capture");
                return new BoundProgress(candidate.Payload, GameplayTransitionRules.Next(predecessor), _consumed, _production);
            });
        }

        public sealed class BoundProgress : IRestoredProgressEvidence
        {
            private readonly GameplayStamp _stamp;
            private readonly string _lineage;
            private readonly IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> _production;
            private readonly List<GameplayTimeSegment> _offline = new List<GameplayTimeSegment>();

            internal BoundProgress(ProgressSavePayload payload, GameplayStamp stamp, ExactValue consumed,
                IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> production)
            {
                _stamp = stamp;
                _lineage = payload.Ledger.LineageId;
                _production = production;
                ConsumedOfflineTime = consumed;
                var saved = payload.Time;
                var pending = new List<GameplayTimeSegment>(saved.Pending.Count);
                foreach (var row in saved.Pending)
                {
                    var context = new GameplayStamp(stamp.Owner, stamp.Evaluation, row.Context.DefinitionIdentity, row.Context.Revision);
                    var segment = new GameplayTimeSegment(context, row.Receipt, ToLiveRoute(row.Route), row.Duration, row.ProductionIds, row.OfflineSpan);
                    pending.Add(segment);
                    if (segment.Route == GameplayTimeRoute.OfflineAccepted)
                    {
                        _offline.Add(segment);
                    }
                }

                Time = new SessionTimeState(stamp, saved.ActivePlay, saved.Simulation, saved.LastCompletedReceipt, saved.HeadConsumed, pending, this);
                var facts = payload.Facts;
                Facts = new FactSnapshot(stamp, facts.ResourceId, facts.TapCount, facts.TapAcquired, facts.ProductionAcquired,
                    facts.TotalAcquired, facts.PurchaseSpent, facts.Automations, this);
            }

            public ExactValue ConsumedOfflineTime { get; }
            public SessionTimeState Time { get; }
            public FactSnapshot Facts { get; }

            internal bool Matches(GameplayStamp stamp) => _stamp.SameExecution(stamp) && stamp.Revision >= _stamp.Revision;
            internal int OfflineCount => _offline.Count;

            internal bool MatchesOffline(int index, GameplayTimeSegment segment, ExactValue consumed)
            {
                // Foreground transitions can remove a running prefix, but cannot move an approved cursor.
                return index < _offline.Count && ReferenceEquals(_offline[index], segment)
                    && consumed.Equals(ReferenceEquals(Time.Pending[0], segment) ? Time.HeadConsumed : ExactValue.Zero);
            }

            internal bool TryGetProduction(string id, out ProgressSaveLedgerValidator.ProductionTotal production) =>
                _production.TryGetValue(id, out production);

            internal bool MatchesHistory(string lineage, ExactValue consumed,
                IReadOnlyDictionary<string, ProgressSaveLedgerValidator.ProductionTotal> production)
            {
                if (lineage != _lineage || !ConsumedOfflineTime.Equals(consumed) || _production.Count != production.Count) { return false; }
                foreach (var item in production)
                {
                    if (!_production.TryGetValue(item.Key, out var existing) || !existing.Cycles.Equals(item.Value.Cycles)
                        || !existing.Amount.Equals(item.Value.Amount))
                    {
                        return false;
                    }
                }
                return true;
            }

            private static GameplayTimeRoute ToLiveRoute(ProgressSaveTime.PendingRoute route)
            {
                switch (route)
                {
                    case ProgressSaveTime.PendingRoute.Running: return GameplayTimeRoute.Running;
                    case ProgressSaveTime.PendingRoute.GameplayPause: return GameplayTimeRoute.GameplayPause;
                    case ProgressSaveTime.PendingRoute.Suspended: return GameplayTimeRoute.Suspended;
                    case ProgressSaveTime.PendingRoute.OfflineAccepted: return GameplayTimeRoute.OfflineAccepted;
                    default: throw new System.ArgumentOutOfRangeException(nameof(route));
                }
            }
        }
    }
}
