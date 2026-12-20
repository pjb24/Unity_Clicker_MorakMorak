using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed partial class GameSession
    {
        internal bool MatchesOfflineHead(OfflineHeadSlice head) => ReferenceEquals(_holder, head.QueueVersion);

        internal FeatureValidationResult<ProgressSaveEnvelope> CreateOfflineSettlementEnvelope(ProgressSaveAdmission.Binding binding,
            OfflineSettlementQueueCandidate queue)
        {
            var settlement = queue.Settlement;
            var head = settlement.Head;
            if (!MatchesOfflineHead(head))
            {
                return Failure<ProgressSaveEnvelope>(Diagnostic("StaleOfflineSettlement", "offline.settlement"));
            }

            var previous = queue.Boundary.Basis.File.Original.Payload.Ledger;
            if (previous.Receipts.Count == ProgressSaveLedger.MaximumDetailedReceipts)
            {
                return Failure<ProgressSaveEnvelope>(Diagnostic("SaveHistoryBudgetExceeded", "#/payload/ledger/receipts"));
            }
            var projection = settlement.Projection;
            if (projection.Production.Timers.Count != 0)
            {
                return Failure<ProgressSaveEnvelope>(Diagnostic("UnsupportedOfflineEffect", "#/payload/effects"));
            }

            var successor = queue.Boundary.Successor;
            var receipt = new ProgressSaveLedger.SettlementReceipt(head.Span, successor.GenerationId, projection.GameplayRevision, projection.Deltas);
            var ledger = new ProgressSaveLedger(previous.LineageId, successor.GenerationId, successor.Sequence, successor.ParentGenerationId,
                queue.Boundary.NextIntervalOrdinal, previous.Checkpoint, queue.Boundary.PriorGenerations, queue.Intervals, previous.Receipts.Append(receipt));
            var holder = _holder;
            var capture = new ProgressSaveCapture(projection.GameplayRevision, holder.ObservationRevision);
            var payload = new ProgressSavePayload(binding.Source.Provenance, projection.State, projection.Facts, queue.Time,
                holder.SaveObservation, CreateSaveLifecycle(holder), capture, ledger);
            return FeatureValidationResult<ProgressSaveEnvelope>.Success(new ProgressSaveEnvelope(
                ProgressSaveEnvelopeHeader.ForWrite(binding.Owner, binding.Source.Definition.Configuration.Revision.ContentRevision), payload));
        }

        internal FeatureValidationResult<OfflineSettlementCandidate> CalculateOfflineSettlement(ProgressSaveAdmission.Binding binding,
            OfflineHeadSlice head, NumericBudget budget)
        {
            const string field = "offline.settlement";
            if (!MatchesOfflineHead(head))
            {
                return Failure<OfflineSettlementCandidate>(Diagnostic("StaleOfflineSettlement", field));
            }

            var source = _holder;
            var range = head.Range;
            var file = range.Allocation.Evidence.History.File;
            var calculated = new OfflineSettlementModel(_states).Calculate(head.Gameplay, head.Time, range.RawRange.ProductionIds,
                head.Duration, range.Allocation.Policy.Policy.Rate, file.Original, file.VerifiedRestore, effects: null, budget: budget);
            if (!calculated.IsValid) { return Failure<OfflineSettlementCandidate>(calculated.Error); }

            try
            {
                var before = head.Time;
                var completed = before.LastCompletedReceipt;
                var offset = before.HeadConsumed;
                var pending = before.Pending.AsEnumerable();
                IReadOnlyList<OfflineQueueRange> staged = source.Queue.Staged;
                bool completesHead = head.Span.To.Equals(head.HeadEnd);
                if (head.Receipt.HasValue)
                {
                    if (completesHead)
                    {
                        completed = head.Receipt.Value;
                        offset = ExactValue.Zero;
                        pending = pending.Skip(1);
                    }
                    else
                    {
                        offset = new NumericPolicy(budget).Add(offset, head.Duration);
                    }
                }
                else
                {
                    var remaining = new List<OfflineQueueRange>(staged);
                    if (completesHead)
                    {
                        remaining.RemoveAt(0);
                    }
                    else
                    {
                        remaining[0] = new OfflineQueueRange(range.Allocation, range.RawRange,
                            range.ApprovedSpan.From, range.ApprovedSpan.To, head.Span.To);
                    }
                    staged = remaining.AsReadOnly();
                }
                var projectedTime = new ProgressSaveTime(before.ActivePlay, calculated.Value.Production.Simulation,
                    completed, offset, pending.Select(ToSaveSegment));
                return FeatureValidationResult<OfflineSettlementCandidate>.Success(new OfflineSettlementCandidate(binding, head,
                    calculated.Value, projectedTime, source.Queue.Fence, staged));
            }
            catch (PolicyException error)
            {
                return Failure<OfflineSettlementCandidate>(Diagnostic(error.Code, field));
            }
        }
    }
}
