using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;
using static MorakMorak.Core.GameplayModelRules;
using static MorakMorak.Core.ProgressSaveRestoreValidator;

namespace MorakMorak.Core
{
    internal sealed class ProgressSaveLedgerValidator
    {
        private const string LedgerPath = "#/payload/ledger";
        private const string CheckpointPath = LedgerPath + "/checkpoint";
        private const string ReceiptPath = LedgerPath + "/receipts";
        private const string IntervalPath = LedgerPath + "/intervals";
        private const string ChainPath = LedgerPath + "/priorGenerations";
        private readonly ProgressSavePayload _payload;
        private readonly ProgressSaveLedger _ledger;
        private readonly PrototypePolicySnapshot _original;
        private readonly ProgressSaveValidationWork _work;
        private readonly NumericPolicy _numbers;
        private readonly Dictionary<string, long> _generations = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<long, IntervalCursor> _intervals = new Dictionary<long, IntervalCursor>();
        private readonly List<IntervalCursor> _orderedIntervals = new List<IntervalCursor>();
        private readonly Dictionary<string, ProductionTotal> _offline = new Dictionary<string, ProductionTotal>(StringComparer.Ordinal);

        internal ProgressSaveLedgerValidator(ProgressSavePayload payload, PrototypePolicySnapshot original, ProgressSaveValidationWork work)
        {
            _payload = payload;
            _ledger = _payload.Ledger;
            _original = original;
            _work = work;
            _numbers = new NumericPolicy(work, LedgerPath);
        }

        internal ExactValue Validate()
        {
            BuildChain();
            var checkpoint = _ledger.Checkpoint;
            _work.Visit(CheckpointPath, 10);
            Require(checkpoint.RetiredThroughIntervalOrdinal >= 0 && IsNonnegative(checkpoint.ConsumedOfflineSeconds)
                && _ledger.NextIntervalOrdinal > checkpoint.RetiredThroughIntervalOrdinal, InconsistentHistory, CheckpointPath);
            Require((checkpoint.RetiredThroughIntervalOrdinal != 0 || checkpoint.ConsumedOfflineSeconds.Numerator.IsZero)
                && (!checkpoint.ConsumedOfflineSeconds.Numerator.IsZero || checkpoint.AutomationTotals.Count == 0),
                InconsistentHistory, CheckpointPath);
            AddProduction(checkpoint.AutomationTotals, null, CheckpointPath + "/automationTotals");
            BuildIntervals(_ledger.Intervals, checkBoundaries: true);
            ExactValue consumedTime = _numbers.Add(checkpoint.ConsumedOfflineSeconds, CheckReceipts());
            CheckQueue(_payload.Time);
            CheckCoverage(checkReceipts: true);
            CheckProduction();
            var timeNumbers = new NumericPolicy(_work, TimePath + "/simulation");
            _work.Visit(TimePath + "/simulation", 4);
            Require(timeNumbers.Compare(_payload.Time.Simulation, timeNumbers.Add(_payload.Time.ActivePlay, consumedTime)) == 0,
                "InconsistentGameTime", TimePath + "/simulation");
            return consumedTime;
        }

        internal IReadOnlyDictionary<string, ProductionTotal> OfflineProduction => _offline;

        // The projected cursor will receive its new receipt when the successor is assembled.
        internal void ValidateQueueProjection(IReadOnlyList<ProgressSaveLedger.Interval> intervals, ProgressSaveTime time)
        {
            BuildIntervals(intervals, checkBoundaries: false);
            CheckQueue(time);
            CheckCoverage(checkReceipts: false);
        }

        private void BuildChain()
        {
            _work.Visit(LedgerPath, 8);
            Require(IsOpaqueId(_ledger.LineageId), InconsistentHistory, LedgerPath + "/lineageId");
            Require(_ledger.Checkpoint != null, InconsistentHistory, CheckpointPath);
            var previous = _ledger.Checkpoint.GenerationAnchor;
            if (previous != null)
            {
                Require(_ledger.PriorGenerations.Count > 0, InconsistentHistory, ChainPath);
                AddGeneration(previous, null, true, CheckpointPath + "/generationAnchor");
            }

            for (int index = 0; index < _ledger.PriorGenerations.Count; index++)
            {
                var link = _ledger.PriorGenerations[index];
                AddGeneration(link, previous, false, Item(ChainPath, index));
                previous = link;
            }

            AddGeneration(new ProgressSaveLedger.GenerationLink(_ledger.GenerationId, _ledger.GenerationSequence, _ledger.ParentGenerationId),
                previous, false, LedgerPath + "/generationId");
        }

        private void AddGeneration(ProgressSaveLedger.GenerationLink link, ProgressSaveLedger.GenerationLink previous, bool anchor, string path)
        {
            _work.Visit(path, 9);
            Require(link != null && IsOpaqueId(link.GenerationId) && link.Sequence > 0
                && (link.Sequence == 1 ? link.ParentGenerationId == null : IsOpaqueId(link.ParentGenerationId))
                && link.GenerationId != link.ParentGenerationId && !_generations.ContainsKey(link.GenerationId), InconsistentHistory, path);
            Require(previous == null ? anchor || link.Sequence == 1
                : link.Sequence - 1 == previous.Sequence && link.ParentGenerationId == previous.GenerationId, InconsistentHistory, path);
            _generations.Add(link.GenerationId, link.Sequence);
        }

        private void BuildIntervals(IReadOnlyList<ProgressSaveLedger.Interval> intervals, bool checkBoundaries)
        {
            long previous = _ledger.Checkpoint.RetiredThroughIntervalOrdinal;
            var boundaries = new HashSet<string>(StringComparer.Ordinal);
            bool held = false;
            for (int index = 0; index < intervals.Count; index++)
            {
                string path = Item(IntervalPath, index);
                var interval = intervals[index];
                _work.Visit(path, 12);
                Require(interval != null && interval.Ordinal > previous && interval.Ordinal < _ledger.NextIntervalOrdinal,
                    InconsistentHistory, path + "/ordinal");
                if (checkBoundaries)
                {
                    CheckBoundary(interval.Start, path + "/start");
                    Require(boundaries.Add(interval.Start.BoundaryId), InconsistentHistory, path + "/start/boundaryId");
                    CheckIntervalEnd(interval, path);
                    if (interval.End != null)
                    {
                        Require(boundaries.Add(interval.End.BoundaryId), InconsistentHistory, path + "/end/boundaryId");
                    }
                }
                else
                {
                    Require(interval.Start != null, InconsistentHistory, path + "/start");
                }
                var cursor = new IntervalCursor(interval, path);
                BuildApprovedRanges(cursor, held);
                held = held || cursor.Held;
                _intervals.Add(interval.Ordinal, cursor);
                _orderedIntervals.Add(cursor);
                previous = interval.Ordinal;
            }
        }

        private void CheckBoundary(ProgressSaveLedger.Boundary boundary, string path)
        {
            _work.Visit(path, 12);
            Require(boundary != null && IsOpaqueId(boundary.BoundaryId), InconsistentHistory, path + "/boundaryId");
            Require(boundary.GenerationId != null && _generations.ContainsKey(boundary.GenerationId) && !IsAnchor(boundary.GenerationId),
                InconsistentHistory, path + "/generationId");
            Require(boundary.ObservationRevision >= 0 && (boundary.GenerationId != _ledger.GenerationId ||
                boundary.ObservationRevision <= _payload.Capture.ObservationRevision), InconsistentHistory, path + "/observationRevision");
            Require(boundary.Role >= ProgressSaveLedger.BoundaryRole.Observation && boundary.Role <= ProgressSaveLedger.BoundaryRole.Restart,
                InconsistentHistory, path + "/role");
            CheckUtc(boundary.UtcStatus, boundary.UtcTicks, boundary.Diagnostic, path);
        }

        private void CheckIntervalEnd(ProgressSaveLedger.Interval interval, string path)
        {
            var start = interval.Start;
            var end = interval.End;
            if (end != null)
            {
                CheckBoundary(end, path + "/end");
                _work.Visit(path + "/end", 4);
                var startGeneration = _generations[start.GenerationId];
                var endGeneration = _generations[end.GenerationId];
                Require(start.BoundaryId != end.BoundaryId && endGeneration >= startGeneration
                    && (end.ObservationRevision >= start.ObservationRevision
                        || (end.Role == ProgressSaveLedger.BoundaryRole.Restart && endGeneration > startGeneration)),
                    InconsistentHistory, path + "/end");
            }
            else if (start.Role == ProgressSaveLedger.BoundaryRole.Suspend && start.GenerationId == _ledger.GenerationId)
            {
                _work.Visit(path + "/start", 2);
                Require(_payload.Lifecycle.Suspended && _payload.Lifecycle.WallStartUtcTicks == start.UtcTicks,
                    "InconsistentSaveCapture", "#/payload/lifecycle/wallStartUtcTicks");
            }

            if (end != null && start.UtcTicks.HasValue && end.UtcTicks.HasValue)
            {
                _work.TakeNumericBatch(path + "/rawDuration").Consume();
                var gap = new TimePolicy(_numbers).UtcGap(start.UtcTicks.Value, end.UtcTicks.Value);
                Require(interval.RawDuration != null && _numbers.Compare(interval.RawDuration, gap.Duration) == 0,
                    InvalidAllocation, path + "/rawDuration");
                Require((gap.Diagnostic == "ClockRollback") == (interval.Diagnostic == "ClockRollback"),
                    InvalidAllocation, path + "/diagnostic");
            }
            else
            {
                Require(interval.RawDuration == null && interval.Spans.Count == 0, InvalidAllocation, path + "/rawDuration");
            }
        }

        private void BuildApprovedRanges(IntervalCursor cursor, bool earlierHeld)
        {
            var interval = cursor.Interval;
            var rawCursor = ExactValue.Zero;
            cursor.Held = interval.RawDuration == null;
            for (int index = 0; index < interval.Spans.Count; index++)
            {
                var span = interval.Spans[index];
                string path = Item(cursor.Path + "/spans", index);
                _work.Visit(path, 10);
                Require(span != null && IsNonnegative(span.RawFrom) && IsNonnegative(span.RawTo)
                    && _numbers.Compare(span.RawFrom, rawCursor) == 0 && _numbers.Compare(span.RawTo, span.RawFrom) > 0,
                    InvalidAllocation, path);
                rawCursor = span.RawTo;
                if (span.Disposition == ProgressSaveLedger.DispositionKind.Approved)
                {
                    Require(!earlierHeld && !cursor.Held && !interval.Start.Paused && span.Reason == null, InvalidAllocation, path);
                    CheckApprovalSource(interval.PolicySource, cursor.Path + "/policySource");
                    var targets = CheckTargets(span.ProductionIds, _original, _work, path + "/productionIds");
                    var end = _numbers.Add(cursor.Approved, _numbers.Subtract(span.RawTo, span.RawFrom));
                    cursor.ApprovedRanges.Add(new ApprovedRange(cursor.Approved, end, targets));
                    cursor.Approved = end;
                }
                else
                {
                    Require((span.Disposition == ProgressSaveLedger.DispositionKind.Excluded || span.Disposition == ProgressSaveLedger.DispositionKind.Held)
                        && !string.IsNullOrWhiteSpace(span.Reason) && span.ProductionIds.Count == 0, InvalidAllocation, path);
                    cursor.Held = cursor.Held || span.Disposition == ProgressSaveLedger.DispositionKind.Held;
                }
            }

            Require(_numbers.Compare(rawCursor, interval.RawDuration ?? ExactValue.Zero) == 0, InvalidAllocation, cursor.Path + "/spans");
            Require(IsNonnegative(interval.Consumed) && _numbers.Compare(interval.Consumed, cursor.Approved) <= 0,
                InvalidAllocation, cursor.Path + "/consumed");
            cursor.QueueCursor = interval.Consumed;
        }

        private void CheckApprovalSource(ProgressSaveLedger.PolicySource source, string path)
        {
            _work.Visit(path, 8);
            Require(source != null && source.DefinitionIdentity == _payload.Provenance.DefinitionIdentity
                && source.SupportIdentity == _payload.Provenance.SupportIdentity, "CompatibilityReviewRequired", path);
            Require(source.OfflinePolicySchema == 1, "UnsupportedOfflinePolicySchema", path + "/offlinePolicySchema");
            Require(IsHashVersion(source.OfflinePolicyVersion), "InvalidSaveProvenance", path + "/offlinePolicyVersion");
        }

        private ExactValue CheckReceipts()
        {
            var consumed = ExactValue.Zero;
            long lastOrdinal = 0;
            long lastGeneration = 0;
            long lastRevision = 0;
            for (int index = 0; index < _ledger.Receipts.Count; index++)
            {
                string path = Item(ReceiptPath, index);
                var receipt = _ledger.Receipts[index];
                _work.Visit(path, 12);
                Require(receipt != null, "InvalidShape", path);
                var span = receipt.Span;
                CheckSpan(span, _numbers, _work, path + "/span");
                var interval = LookupInterval(span.IntervalOrdinal, path + "/span", InconsistentHistory);
                Require(receipt.GenerationId != null && _generations.ContainsKey(receipt.GenerationId) && !IsAnchor(receipt.GenerationId)
                    && interval.Interval.End != null, InconsistentHistory, path + "/generationId");
                long generation = _generations[receipt.GenerationId];
                Require(generation >= _generations[interval.Interval.End.GenerationId] && generation >= lastGeneration,
                    InconsistentHistory, path + "/generationId");
                Require(receipt.GameplayRevision >= lastRevision && receipt.GameplayRevision <= _payload.Capture.GameplayRevision,
                    InconsistentHistory, path + "/gameplayRevision");
                Require(span.IntervalOrdinal >= lastOrdinal && _numbers.Compare(span.From, interval.ReceiptCursor) == 0,
                    InvalidAllocation, path + "/span/from");
                var range = FindRange(interval, span, ref interval.ReceiptRangeIndex, path + "/span", InvalidAllocation);
                AddProduction(receipt.AutomationDeltas, range.Targets, path + "/automationDeltas");
                consumed = _numbers.Add(consumed, _numbers.Subtract(span.To, span.From));
                interval.ReceiptCursor = span.To;
                lastOrdinal = span.IntervalOrdinal;
                lastGeneration = generation;
                lastRevision = receipt.GameplayRevision;
            }

            return consumed;
        }

        private void CheckQueue(ProgressSaveTime time)
        {
            long lastOrdinal = 0;
            for (int index = 0; index < time.Pending.Count; index++)
            {
                var row = time.Pending[index];
                var span = row.OfflineSpan;
                string path = Item(PendingPath, index);
                _work.Visit(path, 2);
                if (span == null)
                {
                    continue;
                }

                var interval = LookupInterval(span.IntervalOrdinal, path + "/offlineSpan", "OutOfOrder");
                Require(span.IntervalOrdinal >= lastOrdinal, "OutOfOrder", path + "/offlineSpan/intervalOrdinal");
                var range = FindRange(interval, span, ref interval.QueueRangeIndex, path + "/offlineSpan", "OutOfOrder");
                var from = index == 0 ? _numbers.Add(span.From, time.HeadConsumed) : span.From;
                Require(_numbers.Compare(from, interval.QueueCursor) == 0, "OutOfOrder", path + "/offlineSpan/from");
                _work.Visit(path + "/productionIds", 1 + row.ProductionIds.Count);
                Require(range.Targets.SetEquals(row.ProductionIds), "OutOfOrder", path + "/productionIds");
                interval.QueueCursor = span.To;
                interval.HasQueue = true;
                lastOrdinal = span.IntervalOrdinal;
            }
        }

        private void CheckCoverage(bool checkReceipts)
        {
            bool unpaidPrefix = false;
            bool unqueuedPrefix = false;
            foreach (var interval in _orderedIntervals)
            {
                _work.Visit(interval.Path, 7);
                var row = interval.Interval;
                Require((!checkReceipts || _numbers.Compare(row.Consumed, interval.ReceiptCursor) == 0)
                    && (!unpaidPrefix || row.Consumed.Numerator.IsZero),
                    InvalidAllocation, interval.Path + "/consumed");
                Require(!interval.HasQueue || (!unqueuedPrefix && _numbers.Compare(interval.QueueCursor, interval.Approved) == 0),
                    "OutOfOrder", PendingPath);
                bool unpaid = _numbers.Compare(row.Consumed, interval.Approved) < 0;
                unpaidPrefix = unpaidPrefix || unpaid;
                unqueuedPrefix = unqueuedPrefix || (unpaid && !interval.HasQueue);
            }
        }

        private IntervalCursor LookupInterval(long ordinal, string path, string missingCode)
        {
            _work.Visit(path, 2);
            Require(ordinal > _ledger.Checkpoint.RetiredThroughIntervalOrdinal, InconsistentHistory, path + "/intervalOrdinal");
            Require(_intervals.TryGetValue(ordinal, out var interval), missingCode, path + "/intervalOrdinal");
            return interval;
        }

        private ApprovedRange FindRange(IntervalCursor interval, ProgressSaveTime.OfflineSpan span, ref int cursor, string path, string code)
        {
            for (; cursor < interval.ApprovedRanges.Count; cursor++)
            {
                var range = interval.ApprovedRanges[cursor];
                _work.Visit(path, 4);
                if (_numbers.Compare(span.From, range.To) >= 0)
                {
                    continue;
                }

                Require(_numbers.Compare(span.From, range.From) >= 0 && _numbers.Compare(span.To, range.To) <= 0, code, path);
                return range;
            }

            FeatureInputReader.Fail(code, path);
            return default;
        }

        private void AddProduction(IReadOnlyList<ProgressSaveLedger.ProductionDelta> values, HashSet<string> targets, string path)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < values.Count; index++)
            {
                var delta = values[index];
                string field = Item(path, index);
                _work.Visit(field, 9);
                Require(delta != null && delta.ContentId != null && _original.Automations.ContainsKey(delta.ContentId),
                    "UnknownContentReference", field + "/contentId");
                Require(seen.Add(delta.ContentId), "DuplicateGameplayContent", field + "/contentId");
                Require(targets == null || targets.Contains(delta.ContentId), InvalidAllocation, field + "/contentId");
                Require(delta.CompletedUnitCycles.Sign >= 0, "InvalidCount", field + "/completedUnitCycles");
                Require(IsNonnegative(delta.Produced) && (!delta.CompletedUnitCycles.IsZero || delta.Produced.Numerator.IsZero),
                    InvalidAllocation, field + "/produced");
                var cycles = CountValue(delta.CompletedUnitCycles, _numbers);
                if (_offline.TryGetValue(delta.ContentId, out var previous))
                {
                    _offline[delta.ContentId] = previous.Add(new ProductionTotal(cycles, delta.Produced), _numbers);
                }
                else
                {
                    _offline.Add(delta.ContentId, new ProductionTotal(cycles, delta.Produced));
                }
            }
        }

        private void CheckProduction()
        {
            const string path = "#/payload/facts/automations";
            var numbers = new NumericPolicy(_work, path);
            for (int index = 0; index < _payload.Facts.Automations.Count; index++)
            {
                var fact = _payload.Facts.Automations[index];
                _work.Visit(path, 7);
                if (!_offline.TryGetValue(fact.ContentId, out var offline))
                {
                    continue; // The gameplay pass already checked running-only production.
                }

                string field = Item(path, index);
                var expected = offline.ExpectedPayout(fact.CompletedUnitCycles, _original.Automations[fact.ContentId].Production,
                    numbers, field + "/completedUnitCycles");
                Require(numbers.Compare(fact.Produced, expected) == 0, "InconsistentGameState", field + "/produced");
            }
        }

        private bool IsAnchor(string id)
        {
            var anchor = _ledger.Checkpoint.GenerationAnchor;
            return anchor != null && anchor.GenerationId == id;
        }

        private static bool IsOpaqueId(string id)
        {
            return id != null && id.Length == 32 && id != "00000000000000000000000000000000" && Regex.IsMatch(id, @"\A[0-9a-f]{32}\z");
        }

        private static bool IsHashVersion(string version)
        {
            if (version == null || version.Length != 44)
            {
                return false;
            }

            var hash = new byte[32];
            return Convert.TryFromBase64String(version, hash, out int length) && length == hash.Length
                && Convert.ToBase64String(hash) == version;
        }

        private sealed class IntervalCursor
        {
            internal IntervalCursor(ProgressSaveLedger.Interval interval, string path)
            {
                Interval = interval;
                Path = path;
            }

            internal readonly ProgressSaveLedger.Interval Interval;
            internal readonly string Path;
            internal readonly List<ApprovedRange> ApprovedRanges = new List<ApprovedRange>();
            internal ExactValue Approved = ExactValue.Zero;
            internal ExactValue ReceiptCursor = ExactValue.Zero;
            internal ExactValue QueueCursor;
            internal bool Held;
            internal bool HasQueue;
            internal int ReceiptRangeIndex;
            internal int QueueRangeIndex;
        }

        private readonly struct ApprovedRange
        {
            internal ApprovedRange(ExactValue from, ExactValue to, HashSet<string> targets)
            {
                From = from;
                To = to;
                Targets = targets;
            }

            internal ExactValue From { get; }
            internal ExactValue To { get; }
            internal HashSet<string> Targets { get; }
        }

        internal readonly struct ProductionTotal
        {
            internal ProductionTotal(ExactValue cycles, ExactValue amount)
            {
                Cycles = cycles;
                Amount = amount;
            }

            internal ExactValue Cycles { get; }
            internal ExactValue Amount { get; }

            internal ProductionTotal Add(ProductionTotal added, NumericPolicy numbers) =>
                new ProductionTotal(numbers.Add(Cycles, added.Cycles), numbers.Add(Amount, added.Amount));

            internal ExactValue ExpectedPayout(System.Numerics.BigInteger completed, ExactValue basePayout,
                NumericPolicy numbers, string field, string automationId = null)
            {
                var totalCycles = CountValue(completed, numbers);
                Require(numbers.Compare(totalCycles, Cycles) >= 0, "InconsistentGameState", field, automationId);
                var running = numbers.Subtract(totalCycles, Cycles);
                return numbers.Add(numbers.Multiply(running, basePayout), Amount);
            }
        }
    }
}
