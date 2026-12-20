using System;
using System.Collections.Generic;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Contracts.ProgressSaveLedger;
using static MorakMorak.Core.GameplayModelRules;
using static MorakMorak.Core.ProgressSaveLedgerValidator;

namespace MorakMorak.Core
{
    public sealed class OfflineHistoryCompaction
    {
        private const string Field = "#/payload/ledger";

        private OfflineHistoryCompaction(ProgressSaveEnvelope envelope, VerifiedProgressRestore proof)
        {
            Envelope = envelope;
            OriginalProof = proof;
        }

        public ProgressSaveEnvelope Envelope { get; }
        internal VerifiedProgressRestore OriginalProof { get; }

        public static FeatureValidationResult<OfflineHistoryCompaction> Prepare(ProgressSaveEnvelope original, VerifiedProgressRestore proof,
            Guid generationId, IReadOnlyCollection<long> protectedIntervals, IReadOnlyCollection<string> protectedGenerations,
            ProgressSaveValidationWork work)
        {
            return Result(() =>
            {
                Require(original != null && proof != null && proof.IsFor(original), "InconsistentSaveHistory", Field);
                Require(work != null && protectedIntervals != null && protectedGenerations != null, "InvalidShape", Field);
                var payload = original.Payload;
                var ledger = payload.Ledger;
                var checkpoint = ledger.Checkpoint;
                var numbers = new NumericPolicy(work, Field);
                string generation = generationId.ToString("N");
                Require(ledger.GenerationSequence < long.MaxValue, "SaveHistoryBudgetExceeded", Field + "/generationSequence");
                Require(generationId != Guid.Empty && generation != ledger.GenerationId
                    && !ledger.PriorGenerations.Any(link => link.GenerationId == generation)
                    && (checkpoint.GenerationAnchor == null || checkpoint.GenerationAnchor.GenerationId != generation),
                    "SaveGenerationIdCollision", Field + "/generationId");

                work.Visit(Field, 1 + protectedIntervals.Count);
                var pinnedIntervals = new HashSet<long>(protectedIntervals);
                foreach (var row in payload.Time.Pending)
                {
                    work.Visit(Field, 2);
                    if (row.OfflineSpan != null) { pinnedIntervals.Add(row.OfflineSpan.IntervalOrdinal); }
                }
                if (ledger.Intervals.Count != 0)
                {
                    var latest = ledger.Intervals[ledger.Intervals.Count - 1];
                    if (latest.End != null && (latest.End.GenerationId == ledger.GenerationId
                        && latest.End.ObservationRevision == payload.Observation.Revision
                        || latest.End.UtcTicks.HasValue && payload.Observation.UtcTicks.HasValue && latest.End.UtcTicks.Value >= payload.Observation.UtcTicks.Value))
                    {
                        pinnedIntervals.Add(latest.Ordinal);
                    }
                }
                int retiredCount = RetirablePrefix(ledger, pinnedIntervals, numbers, work);
                var intervals = ledger.Intervals.Skip(retiredCount).ToArray();
                long retired = retiredCount == 0 ? checkpoint.RetiredThroughIntervalOrdinal : ledger.Intervals[retiredCount - 1].Ordinal;
                var receipts = new List<SettlementReceipt>();
                var totals = new SortedDictionary<string, ProductionTotal>(StringComparer.Ordinal);
                foreach (var row in checkpoint.AutomationTotals) { AddTotal(totals, row, numbers, work); }
                var consumed = checkpoint.ConsumedOfflineSeconds;
                foreach (var receipt in ledger.Receipts)
                {
                    work.Visit(Field, 3);
                    if (receipt.Span.IntervalOrdinal > retired)
                    {
                        receipts.Add(receipt);
                        continue;
                    }
                    consumed = numbers.Add(consumed, numbers.Subtract(receipt.Span.To, receipt.Span.From));
                    foreach (var delta in receipt.AutomationDeltas) { AddTotal(totals, delta, numbers, work); }
                }

                work.Visit(Field, 1 + protectedGenerations.Count);
                var pinnedGenerations = new HashSet<string>(protectedGenerations, StringComparer.Ordinal) { ledger.GenerationId };
                foreach (var interval in intervals)
                {
                    work.Visit(Field, 3);
                    pinnedGenerations.Add(interval.Start.GenerationId);
                    if (interval.End != null) { pinnedGenerations.Add(interval.End.GenerationId); }
                }
                foreach (var receipt in receipts)
                {
                    work.Visit(Field, 2);
                    pinnedGenerations.Add(receipt.GenerationId);
                }
                var anchor = checkpoint.GenerationAnchor;
                int trimmed = 0;
                if (anchor == null || !pinnedGenerations.Contains(anchor.GenerationId))
                {
                    while (trimmed < ledger.PriorGenerations.Count && !pinnedGenerations.Contains(ledger.PriorGenerations[trimmed].GenerationId))
                    {
                        work.Visit(Field, 2);
                        anchor = ledger.PriorGenerations[trimmed++];
                    }
                }
                Require(intervals.Length < MaximumDetailedIntervals, "SaveHistoryBudgetExceeded", Field + "/intervals");
                Require(receipts.Count < MaximumDetailedReceipts, "SaveHistoryBudgetExceeded", Field + "/receipts");
                Require(ledger.PriorGenerations.Count - trimmed < MaximumPriorGenerations, "SaveHistoryBudgetExceeded", Field + "/priorGenerations");
                Require(retiredCount > 0 || trimmed > 0, "OfflineHistoryCompactionNotNeeded", Field);

                var links = ledger.PriorGenerations.Skip(trimmed).Append(new GenerationLink(ledger.GenerationId,
                    ledger.GenerationSequence, ledger.ParentGenerationId));
                var summary = new HistoryCheckpoint(retired, consumed,
                    totals.Select(row => new ProductionDelta(row.Key, numbers.RequireCount(row.Value.Cycles), row.Value.Amount)), anchor);
                var compacted = new ProgressSaveLedger(ledger.LineageId, generation, ledger.GenerationSequence + 1, ledger.GenerationId,
                    ledger.NextIntervalOrdinal, summary, links, intervals, receipts);
                var successor = new ProgressSavePayload(payload.Provenance, payload.State, payload.Facts, payload.Time,
                    payload.Observation, payload.Lifecycle, payload.Capture, compacted);
                return new OfflineHistoryCompaction(new ProgressSaveEnvelope(original.Header, successor), proof);
            });
        }

        private static int RetirablePrefix(ProgressSaveLedger ledger, HashSet<long> pinned, NumericPolicy numbers, ProgressSaveValidationWork work)
        {
            long ordinal = ledger.Checkpoint.RetiredThroughIntervalOrdinal;
            int count = 0;
            foreach (var interval in ledger.Intervals)
            {
                work.Visit(Field, 7);
                if (interval.Ordinal - 1 != ordinal || interval.End == null || interval.RawDuration == null || pinned.Contains(interval.Ordinal))
                {
                    break;
                }
                var approved = ExactValue.Zero;
                bool held = false;
                foreach (var span in interval.Spans)
                {
                    work.Visit(Field, 3);
                    if (span.Disposition == DispositionKind.Held) { held = true; break; }
                    if (span.Disposition == DispositionKind.Approved)
                    {
                        approved = numbers.Add(approved, numbers.Subtract(span.RawTo, span.RawFrom));
                    }
                }
                if (held || !approved.Equals(interval.Consumed)) { break; }
                ordinal = interval.Ordinal;
                count++;
            }
            return count;
        }

        private static void AddTotal(IDictionary<string, ProductionTotal> totals, ProductionDelta delta,
            NumericPolicy numbers, ProgressSaveValidationWork work)
        {
            work.Visit(Field, 5);
            var added = new ProductionTotal(CountValue(delta.CompletedUnitCycles, numbers), delta.Produced);
            totals[delta.ContentId] = totals.TryGetValue(delta.ContentId, out var existing) ? existing.Add(added, numbers) : added;
        }
    }
}
