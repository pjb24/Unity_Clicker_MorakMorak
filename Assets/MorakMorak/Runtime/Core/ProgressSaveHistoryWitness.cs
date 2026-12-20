using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using static MorakMorak.Core.GameplayModelRules;
using static MorakMorak.Core.ProgressSaveRestoreValidator;

namespace MorakMorak.Core
{
    internal sealed class ProgressSaveHistoryWitness
    {
        private const string Path = "#/payload/ledger";
        private readonly ProgressSaveValidationWork _work;

        private ProgressSaveHistoryWitness(ProgressSaveValidationWork work)
        {
            _work = work;
        }

        internal static void Check(ProgressSaveEnvelope candidate, ProgressSaveEnvelope verifiedHistory, ProgressSaveValidationWork work)
        {
            var ledger = candidate.Payload.Ledger;
            work.Visit(Path, 7);
            if (verifiedHistory == null && ledger.GenerationSequence == 1 && ledger.Checkpoint.GenerationAnchor == null
                && ledger.Checkpoint.RetiredThroughIntervalOrdinal == 0 && ledger.NextIntervalOrdinal == 1
                && ledger.Intervals.Count == 0 && ledger.Receipts.Count == 0)
            {
                return; // Genesis with no history assertions to confirm.
            }

            Require(verifiedHistory != null && !ReferenceEquals(candidate, verifiedHistory), "CompatibilityReviewRequired", Path);
            Require(candidate.Header.Owner.CheckOwner(verifiedHistory.Header.Owner) == null
                && candidate.Header.ContentRevision == verifiedHistory.Header.ContentRevision
                && candidate.Payload.Provenance.DefinitionIdentity == verifiedHistory.Payload.Provenance.DefinitionIdentity,
                "CompatibilityReviewRequired", Path);
            new ProgressSaveHistoryWitness(work).Compare(ledger, verifiedHistory.Payload.Ledger);
        }

        internal static void CheckNormalWrite(ProgressSaveEnvelope candidate, ProgressSaveEnvelope verifiedPredecessor,
            ProgressSaveValidationWork work)
        {
            if (verifiedPredecessor == null)
            {
                Check(candidate, null, work);
                return;
            }

            var ledger = candidate.Payload.Ledger;
            var predecessor = verifiedPredecessor.Payload.Ledger;
            CheckSuccessor(candidate, verifiedPredecessor, work);

            // A normal write extends the chain. Settlement and checkpoint compaction require their own evidence.
            var expected = new ProgressSaveLedger(predecessor.LineageId, ledger.GenerationId, ledger.GenerationSequence, predecessor.GenerationId,
                predecessor.NextIntervalOrdinal, predecessor.Checkpoint, SuccessorLinks(predecessor), predecessor.Intervals, predecessor.Receipts);
            new ProgressSaveHistoryWitness(work).Compare(ledger, expected);
        }

        internal static void CheckSettlementWrite(ProgressSaveEnvelope candidate, ProgressSaveEnvelope verifiedPredecessor,
            ProgressSaveEnvelope projected, ProgressSaveValidationWork work)
        {
            Require(verifiedPredecessor != null && projected != null, InconsistentHistory, Path);
            CheckSuccessor(candidate, verifiedPredecessor, work);
            CheckSuccessor(projected, verifiedPredecessor, work);
            var previous = verifiedPredecessor.Payload.Ledger;
            var plan = projected.Payload.Ledger;
            Require(previous.Receipts.Count < ProgressSaveLedger.MaximumDetailedReceipts, "SaveHistoryBudgetExceeded", Path + "/receipts");
            Require(plan.Receipts.Count == previous.Receipts.Count + 1, InconsistentHistory, Path + "/receipts");
            var added = plan.Receipts[previous.Receipts.Count];
            Require(added != null && added.Span != null && added.GenerationId == plan.GenerationId
                && added.GameplayRevision == projected.Payload.Capture.GameplayRevision
                && added.GameplayRevision == candidate.Payload.Capture.GameplayRevision, InconsistentHistory, Path + "/receipts");

            var witness = new ProgressSaveHistoryWitness(work);
            witness.CheckIntervalChanges(previous.Intervals, plan.Intervals, added.Span, plan.GenerationId);
            var receipts = new List<ProgressSaveLedger.SettlementReceipt>(previous.Receipts) { added };
            var expected = new ProgressSaveLedger(previous.LineageId, plan.GenerationId, plan.GenerationSequence, previous.GenerationId,
                previous.NextIntervalOrdinal, previous.Checkpoint, SuccessorLinks(previous), plan.Intervals, receipts);
            witness.Compare(candidate.Payload.Ledger, expected);
        }

        internal static void CheckCompactedWrite(ProgressSaveEnvelope candidate, OfflineHistoryCompaction projection,
            ProgressSaveValidationWork work)
        {
            var expected = projection.Envelope;
            Require(candidate.Header.Owner.CheckOwner(expected.Header.Owner) == null, InconsistentHistory, Path);
            new ProgressSaveHistoryWitness(work).Compare(candidate.Payload.Ledger, expected.Payload.Ledger);
        }

        private static void CheckSuccessor(ProgressSaveEnvelope candidate, ProgressSaveEnvelope verifiedPredecessor, ProgressSaveValidationWork work)
        {
            var ledger = candidate.Payload.Ledger;
            var predecessor = verifiedPredecessor.Payload.Ledger;
            work.Visit(Path, 7);
            Require(candidate.Header.Owner.CheckOwner(verifiedPredecessor.Header.Owner) == null
                && ledger.LineageId == predecessor.LineageId && ledger.ParentGenerationId == predecessor.GenerationId
                && ledger.GenerationSequence - 1 == predecessor.GenerationSequence, InconsistentHistory, Path + "/generationId");
            Require(predecessor.PriorGenerations.Count < ProgressSaveLedger.MaximumPriorGenerations,
                "SaveHistoryBudgetExceeded", Path + "/priorGenerations");
        }

        private static IReadOnlyList<ProgressSaveLedger.GenerationLink> SuccessorLinks(ProgressSaveLedger predecessor) =>
            new List<ProgressSaveLedger.GenerationLink>(predecessor.PriorGenerations)
            {
                new ProgressSaveLedger.GenerationLink(predecessor.GenerationId, predecessor.GenerationSequence, predecessor.ParentGenerationId)
            };

        private void CheckIntervalChanges(IReadOnlyList<ProgressSaveLedger.Interval> before, IReadOnlyList<ProgressSaveLedger.Interval> after,
            ProgressSaveTime.OfflineSpan span, string generation)
        {
            const string path = Path + "/intervals";
            Match(before.Count == after.Count, path);
            bool found = false;
            for (int index = 0; index < before.Count; index++)
            {
                var old = before[index];
                var row = after[index];
                string field = Item(path, index);
                _work.Visit(field, 8);
                Match(row != null && row.Ordinal == old.Ordinal, field);
                if (old.Ordinal == span.IntervalOrdinal)
                {
                    Match(old.Consumed.Equals(span.From) && row.Consumed.Equals(span.To) && row.End != null, field + "/consumed");
                    found = true;
                }
                else
                {
                    Match(row.Consumed.Equals(old.Consumed), field + "/consumed");
                }
                MatchBoundary(row.Start, old.Start, field + "/start");
                MatchPolicy(row.PolicySource, old.PolicySource, field + "/policySource");
                if (old.End != null || row.End == null)
                {
                    MatchBoundary(row.End, old.End, field + "/end");
                    Match(Equals(row.RawDuration, old.RawDuration) && row.Diagnostic == old.Diagnostic, field + "/rawDuration");
                    MatchRows(row.Spans, old.Spans, field + "/spans", MatchDisposition);
                }
                else
                {
                    Match(row.End.GenerationId == generation, field + "/end/generationId");
                }
            }
            Match(found, path);
        }

        private void Compare(ProgressSaveLedger ledger, ProgressSaveLedger witness)
        {
            _work.Visit(Path, 12);
            Require(ledger.LineageId == witness.LineageId && ledger.GenerationId == witness.GenerationId
                && ledger.GenerationSequence == witness.GenerationSequence && ledger.ParentGenerationId == witness.ParentGenerationId,
                "CompatibilityReviewRequired", Path + "/generationId");
            Match(ledger.NextIntervalOrdinal == witness.NextIntervalOrdinal, Path + "/nextIntervalOrdinal");
            var checkpoint = ledger.Checkpoint;
            var expected = witness.Checkpoint;
            const string checkpointPath = Path + "/checkpoint";
            _work.Visit(checkpointPath, 6);
            Match(expected != null && checkpoint.RetiredThroughIntervalOrdinal == expected.RetiredThroughIntervalOrdinal
                && checkpoint.ConsumedOfflineSeconds.Equals(expected.ConsumedOfflineSeconds), checkpointPath);
            MatchLink(checkpoint.GenerationAnchor, expected.GenerationAnchor, checkpointPath + "/generationAnchor");
            MatchKeyed(checkpoint.AutomationTotals, expected.AutomationTotals, checkpointPath + "/automationTotals", DeltaId, MatchDelta);
            MatchRows(ledger.PriorGenerations, witness.PriorGenerations, Path + "/priorGenerations", MatchLink);
            MatchRows(ledger.Intervals, witness.Intervals, Path + "/intervals", MatchInterval);
            MatchRows(ledger.Receipts, witness.Receipts, Path + "/receipts", MatchReceipt);
        }

        private void MatchInterval(ProgressSaveLedger.Interval row, ProgressSaveLedger.Interval expected, string path)
        {
            _work.Visit(path, 11);
            Match(expected != null && row.Ordinal == expected.Ordinal && row.Diagnostic == expected.Diagnostic
                && Equals(row.RawDuration, expected.RawDuration) && row.Consumed.Equals(expected.Consumed), path);
            MatchBoundary(row.Start, expected.Start, path + "/start");
            MatchBoundary(row.End, expected.End, path + "/end");
            MatchPolicy(row.PolicySource, expected.PolicySource, path + "/policySource");
            MatchRows(row.Spans, expected.Spans, path + "/spans", MatchDisposition);
        }

        private void MatchPolicy(ProgressSaveLedger.PolicySource source, ProgressSaveLedger.PolicySource other, string path)
        {
            _work.Visit(path, 6);
            Match(source == null ? other == null : other != null && source.DefinitionIdentity == other.DefinitionIdentity
                && source.SupportIdentity == other.SupportIdentity && source.OfflinePolicySchema == other.OfflinePolicySchema
                && source.OfflinePolicyVersion == other.OfflinePolicyVersion, path);
        }

        private void MatchBoundary(ProgressSaveLedger.Boundary row, ProgressSaveLedger.Boundary expected, string path)
        {
            _work.Visit(path, 10);
            Match(row == null ? expected == null : expected != null && row.BoundaryId == expected.BoundaryId
                && row.GenerationId == expected.GenerationId && row.ObservationRevision == expected.ObservationRevision
                && row.Role == expected.Role && row.UtcStatus == expected.UtcStatus && row.UtcTicks == expected.UtcTicks
                && row.Diagnostic == expected.Diagnostic && row.Paused == expected.Paused, path);
        }

        private void MatchDisposition(ProgressSaveLedger.DispositionSpan row, ProgressSaveLedger.DispositionSpan expected, string path)
        {
            _work.Visit(path, 7);
            Match(expected != null && row.RawFrom.Equals(expected.RawFrom) && row.RawTo.Equals(expected.RawTo)
                && row.Disposition == expected.Disposition && row.Reason == expected.Reason, path);
            MatchKeyed(row.ProductionIds, expected.ProductionIds, path + "/productionIds", id => id, (id, other, field) => Match(id == other, field));
        }

        private void MatchLink(ProgressSaveLedger.GenerationLink row, ProgressSaveLedger.GenerationLink expected, string path)
        {
            _work.Visit(path, 5);
            Match(row == null ? expected == null : expected != null && row.GenerationId == expected.GenerationId
                && row.Sequence == expected.Sequence && row.ParentGenerationId == expected.ParentGenerationId, path);
        }

        private void MatchReceipt(ProgressSaveLedger.SettlementReceipt row, ProgressSaveLedger.SettlementReceipt expected, string path)
        {
            _work.Visit(path, 9);
            Match(expected != null && expected.Span != null && row.GenerationId == expected.GenerationId
                && row.GameplayRevision == expected.GameplayRevision && row.Span.IntervalOrdinal == expected.Span.IntervalOrdinal
                && row.Span.From.Equals(expected.Span.From) && row.Span.To.Equals(expected.Span.To), path);
            MatchKeyed(row.AutomationDeltas, expected.AutomationDeltas, path + "/automationDeltas", DeltaId, MatchDelta);
        }

        private void MatchDelta(ProgressSaveLedger.ProductionDelta row, ProgressSaveLedger.ProductionDelta expected, string path)
        {
            _work.Visit(path, 5);
            Match(expected != null && row.ContentId == expected.ContentId && row.CompletedUnitCycles == expected.CompletedUnitCycles
                && row.Produced.Equals(expected.Produced), path);
        }

        private void MatchRows<T>(IReadOnlyList<T> rows, IReadOnlyList<T> expected, string path, Action<T, T, string> match)
        {
            _work.Visit(path, 2);
            Match(rows.Count == expected.Count, path);
            for (int index = 0; index < rows.Count; index++)
            {
                string field = Item(path, index);
                _work.Visit(field, 2);
                match(rows[index], expected[index], field);
            }
        }

        private void MatchKeyed<T>(IReadOnlyList<T> rows, IReadOnlyList<T> expected, string path, Func<T, string> keyOf, Action<T, T, string> match)
        {
            _work.Visit(path, 2);
            Match(rows.Count == expected.Count, path);
            var byId = new Dictionary<string, T>(StringComparer.Ordinal);
            foreach (T value in expected)
            {
                _work.Visit(path, 3);
                string key = keyOf(value);
                Match(key != null && !byId.ContainsKey(key), path);
                byId.Add(key, value);
            }

            for (int index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                string field = Item(path, index);
                _work.Visit(field, 3);
                Match(byId.TryGetValue(keyOf(row), out var counterpart), field);
                match(row, counterpart, field);
            }
        }

        private static string DeltaId(ProgressSaveLedger.ProductionDelta delta)
        {
            return delta == null ? null : delta.ContentId;
        }

        private static void Match(bool condition, string path)
        {
            Require(condition, InconsistentHistory, path);
        }
    }
}
