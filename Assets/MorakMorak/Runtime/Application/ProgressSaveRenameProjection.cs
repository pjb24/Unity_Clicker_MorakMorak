using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    internal sealed class ProgressSaveRenameProjection
    {
        private const string PayloadPath = "#/payload";
        private const string LedgerPath = PayloadPath + "/ledger";
        private readonly IReadOnlyDictionary<string, string> _map;
        private readonly string _sourceDefinitionIdentity;
        private readonly ProgressSaveProvenance _provenance;
        private readonly int _contentRevision;
        private readonly ProgressSaveValidationWork _work;

        internal ProgressSaveRenameProjection(IReadOnlyDictionary<string, string> map, string sourceDefinitionIdentity, ProgressSaveProvenance provenance,
            int contentRevision, ProgressSaveValidationWork work)
        {
            _map = map;
            _sourceDefinitionIdentity = sourceDefinitionIdentity;
            _provenance = provenance;
            _contentRevision = contentRevision;
            _work = work;
        }

        internal string Id(string id)
        {
            return _map.TryGetValue(id, out string mapped) ? mapped : id;
        }

        internal ProgressSaveEnvelope Project(ProgressSaveEnvelope envelope)
        {
            _work.Visit("#", 8);
            var old = envelope.Header;
            var header = ProgressSaveEnvelopeHeader.Read(new Dictionary<string, object>
            {
                ["gameId"] = old.Owner.GameId,
                ["slotId"] = old.Owner.SlotId,
                ["contentRevision"] = _contentRevision,
                ["saveSchema"] = old.SaveSchema,
                ["numericSchema"] = old.NumericSchema,
                ["timeSchema"] = old.TimeSchema,
                ["payload"] = new Dictionary<string, object>()
            }, old.Owner);
            if (!header.IsValid)
            {
                throw new PolicyException(header.Error.Code);
            }

            var payload = envelope.Payload;
            return new ProgressSaveEnvelope(header.Value, new ProgressSavePayload(_provenance, State(payload.State), Facts(payload.Facts),
                Time(payload.Time), payload.Observation, payload.Lifecycle, payload.Capture, Ledger(payload.Ledger)));
        }

        internal ProgressSaveEnvelope ProjectVerifiedHistory(ProgressSaveEnvelope witness, ProgressSaveEnvelope candidate)
        {
            var payload = candidate.Payload;
            return new ProgressSaveEnvelope(candidate.Header, new ProgressSavePayload(_provenance, payload.State, payload.Facts,
                payload.Time, payload.Observation, payload.Lifecycle, payload.Capture, Ledger(witness.Payload.Ledger)));
        }

        private ProgressSaveState State(ProgressSaveState state)
        {
            _work.Visit(PayloadPath + "/state", 5);
            var rows = state.Automations.Select(row =>
            {
                _work.Visit(PayloadPath + "/state/automations", 6);
                var groups = row.Groups.Select(group =>
                {
                    _work.Visit(PayloadPath + "/state/automations/groups", 10);
                    return new ProductionGroup(Id(group.AutomationId), Id(group.ResourceId), _provenance.DefinitionIdentity,
                        group.Quantity, group.Period, group.Production, group.Progress);
                });
                return new AutomationState(Id(row.ContentId), row.Owned, row.PurchaseIndex, groups);
            });
            return new ProgressSaveState(Id(state.ResourceId), state.Balance, rows);
        }

        private ProgressSaveFacts Facts(ProgressSaveFacts facts)
        {
            _work.Visit(PayloadPath + "/facts", 9);
            var rows = facts.Automations.Select(row =>
            {
                _work.Visit(PayloadPath + "/facts/automations", 7);
                return new AutomationFacts(Id(row.ContentId), row.Purchases, row.Spent, row.Produced, row.CompletedUnitCycles);
            });
            return new ProgressSaveFacts(Id(facts.ResourceId), facts.TapCount, facts.TapAcquired, facts.ProductionAcquired,
                facts.TotalAcquired, facts.PurchaseSpent, rows);
        }

        private ProgressSaveTime Time(ProgressSaveTime time)
        {
            const string path = PayloadPath + "/time/pending";
            _work.Visit(PayloadPath + "/time", 6);
            var pending = time.Pending.Select(segment =>
            {
                _work.Visit(path, 9 + segment.ProductionIds.Count * 2);
                return new ProgressSaveTime.PendingSegment(segment.Receipt, segment.Route, segment.Duration,
                    segment.ProductionIds.Select(Id), new ProgressSaveTime.PendingContext(_provenance.DefinitionIdentity, segment.Context.Revision),
                    segment.OfflineSpan);
            });
            return new ProgressSaveTime(time.ActivePlay, time.Simulation, time.LastCompletedReceipt, time.HeadConsumed, pending);
        }

        private ProgressSaveLedger Ledger(ProgressSaveLedger ledger)
        {
            _work.Visit(LedgerPath, 14 + ledger.PriorGenerations.Count);
            var checkpoint = ledger.Checkpoint;
            var projected = new ProgressSaveLedger.HistoryCheckpoint(checkpoint.RetiredThroughIntervalOrdinal, checkpoint.ConsumedOfflineSeconds,
                Deltas(checkpoint.AutomationTotals, LedgerPath + "/checkpoint/automationTotals"), checkpoint.GenerationAnchor);
            var intervals = ledger.Intervals.Select(interval =>
            {
                _work.Visit(LedgerPath + "/intervals", 10);
                var source = interval.PolicySource;
                if (source != null && source.DefinitionIdentity == _sourceDefinitionIdentity)
                {
                    _work.Visit(LedgerPath + "/intervals/policySource", 5);
                    source = new ProgressSaveLedger.PolicySource(_provenance.DefinitionIdentity, source.SupportIdentity,
                        source.OfflinePolicySchema, source.OfflinePolicyVersion);
                }

                return new ProgressSaveLedger.Interval(interval.Ordinal, interval.Start, interval.End, interval.Diagnostic, interval.RawDuration,
                    source, interval.Spans.Select(Disposition), interval.Consumed);
            });
            var receipts = ledger.Receipts.Select(receipt =>
            {
                _work.Visit(LedgerPath + "/receipts", 5);
                return new ProgressSaveLedger.SettlementReceipt(receipt.Span, receipt.GenerationId, receipt.GameplayRevision,
                    Deltas(receipt.AutomationDeltas, LedgerPath + "/receipts/automationDeltas"));
            });
            return new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId,
                ledger.NextIntervalOrdinal, projected, ledger.PriorGenerations, intervals, receipts);
        }

        private ProgressSaveLedger.DispositionSpan Disposition(ProgressSaveLedger.DispositionSpan span)
        {
            _work.Visit(LedgerPath + "/intervals/spans", 6 + span.ProductionIds.Count * 2);
            return new ProgressSaveLedger.DispositionSpan(span.RawFrom, span.RawTo, span.Disposition, span.Reason, span.ProductionIds.Select(Id));
        }

        private IEnumerable<ProgressSaveLedger.ProductionDelta> Deltas(IEnumerable<ProgressSaveLedger.ProductionDelta> deltas, string path)
        {
            foreach (var row in deltas)
            {
                _work.Visit(path, 5);
                yield return new ProgressSaveLedger.ProductionDelta(Id(row.ContentId), row.CompletedUnitCycles, row.Produced);
            }
        }
    }
}
