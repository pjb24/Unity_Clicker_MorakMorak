using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;
using static MorakMorak.Infrastructure.ProgressSaveScalars;

namespace MorakMorak.Infrastructure
{
    // Structural and local checks only. A candidate must still reconcile history, receipts and pending time against its source.
    public sealed class ProgressSaveLedgerReader
    {
        private const string HistoryConflict = "InconsistentSaveHistory";
        private const string InvalidAllocation = "InvalidOfflineAllocation";
        private const string HistoryCapacity = "SaveHistoryBudgetExceeded";
        private static readonly string[] LedgerFields =
        {
            "lineageId", "generationId", "generationSequence", "parentGenerationId", "nextIntervalOrdinal", "checkpoint", "priorGenerations", "intervals", "receipts"
        };
        private static readonly string[] HistoryCheckpointFields = { "retiredThroughIntervalOrdinal", "consumedOfflineSeconds", "automationTotals", "generationAnchor" };
        private static readonly string[] GenerationLinkFields = { "generationId", "sequence", "parentGenerationId" };
        private static readonly string[] IntervalFields = { "ordinal", "start", "end", "diagnostic", "rawDuration", "policySource", "spans", "consumed" };
        private static readonly string[] BoundaryFields = { "boundaryId", "generationId", "observationRevision", "role", "utcStatus", "utcTicks", "diagnostic", "paused" };
        private static readonly string[] PolicySourceFields = { "definitionIdentity", "supportIdentity", "offlinePolicySchema", "offlinePolicyVersion" };
        private static readonly string[] DispositionSpanFields = { "rawFrom", "rawTo", "disposition", "reason", "productionIds" };
        private static readonly string[] SettlementReceiptFields = { "span", "generationId", "gameplayRevision", "automationDeltas" };
        private static readonly string[] ProductionDeltaFields = { "contentId", "completedUnitCycles", "produced" };

        public FeatureValidationResult<ProgressSaveLedger> Read(object value)
        {
            return Read(value, new ProgressSaveReadWork());
        }

        internal FeatureValidationResult<ProgressSaveLedger> Read(object value, ProgressSaveReadWork work)
        {
            const string path = "#/payload/ledger";
            try
            {
                var fields = Object(value, path);
                Fields(fields, path, LedgerFields);
                string lineage = ReadOpaqueId(fields["lineageId"], path + "/lineageId");
                string generation = ReadOpaqueId(fields["generationId"], path + "/generationId");
                long sequence = ReadSequence(fields["generationSequence"], path + "/generationSequence", positive: true);
                string parent = ReadParent(fields["parentGenerationId"], path + "/parentGenerationId", sequence);
                long next = ReadSequence(fields["nextIntervalOrdinal"], path + "/nextIntervalOrdinal", positive: true);
                var checkpoint = ReadCheckpoint(fields["checkpoint"], path + "/checkpoint", work);
                var generations = ReadArray(fields["priorGenerations"], path + "/priorGenerations", ProgressSaveLedger.MaximumPriorGenerations,
                    HistoryCapacity, ReadGeneration);
                var intervals = ReadArray(fields["intervals"], path + "/intervals", ProgressSaveLedger.MaximumDetailedIntervals,
                    HistoryCapacity, (item, at) => ReadInterval(item, at, work));
                var receipts = ReadArray(fields["receipts"], path + "/receipts", ProgressSaveLedger.MaximumDetailedReceipts,
                    HistoryCapacity, (item, at) => ReadReceipt(item, at, work));
                CheckUnique(generations, link => link.GenerationId, path + "/priorGenerations", "generationId", HistoryConflict);
                CheckUnique(intervals, interval => interval.Ordinal, path + "/intervals", "ordinal", HistoryConflict);

                return FeatureValidationResult<ProgressSaveLedger>.Success(new ProgressSaveLedger(lineage, generation, sequence, parent,
                    next, checkpoint, generations, intervals, receipts));
            }
            catch (InvalidField error)
            {
                return Failure<ProgressSaveLedger>(error.Code, error.Field);
            }
        }

        private static ProgressSaveLedger.HistoryCheckpoint ReadCheckpoint(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, HistoryCheckpointFields);
            long retired = ReadSequence(fields["retiredThroughIntervalOrdinal"], path + "/retiredThroughIntervalOrdinal");
            ExactValue consumed = ReadRatio(fields["consumedOfflineSeconds"], path + "/consumedOfflineSeconds", work);
            var totals = ReadDeltas(fields["automationTotals"], path + "/automationTotals", work);
            object anchorValue = fields["generationAnchor"];
            var anchor = anchorValue == null ? null : ReadGeneration(anchorValue, path + "/generationAnchor");
            return new ProgressSaveLedger.HistoryCheckpoint(retired, consumed, totals, anchor);
        }

        private static ProgressSaveLedger.GenerationLink ReadGeneration(object value, string path)
        {
            var fields = Object(value, path);
            Fields(fields, path, GenerationLinkFields);
            string id = ReadOpaqueId(fields["generationId"], path + "/generationId");
            long sequence = ReadSequence(fields["sequence"], path + "/sequence", positive: true);
            string parent = ReadParent(fields["parentGenerationId"], path + "/parentGenerationId", sequence);
            return new ProgressSaveLedger.GenerationLink(id, sequence, parent);
        }

        private static ProgressSaveLedger.Interval ReadInterval(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, IntervalFields);
            long ordinal = ReadSequence(fields["ordinal"], path + "/ordinal", positive: true);
            var start = ReadBoundary(fields["start"], path + "/start");
            object endValue = fields["end"];
            var end = endValue == null ? null : ReadBoundary(endValue, path + "/end");
            string diagnostic = ReadOptionalDiagnostic(fields["diagnostic"], path + "/diagnostic");
            object durationValue = fields["rawDuration"];
            ExactValue rawDuration = durationValue == null ? null : ReadRatio(durationValue, path + "/rawDuration", work);
            object sourceValue = fields["policySource"];
            var source = sourceValue == null ? null : ReadPolicySource(sourceValue, path + "/policySource");
            var spans = ReadArray(fields["spans"], path + "/spans", SavePolicyDocumentLimits.Progress.MaxItemsPerArray,
                "SaveInputBudgetExceeded", (item, at) => ReadDisposition(item, at, source != null, work));
            ExactValue consumed = ReadRatio(fields["consumed"], path + "/consumed", work);
            bool measured = start.UtcTicks.HasValue && end != null && end.UtcTicks.HasValue;
            if (measured != (rawDuration != null) || (!measured && spans.Count != 0))
            {
                throw new InvalidField(InvalidAllocation, path + "/rawDuration");
            }

            return new ProgressSaveLedger.Interval(ordinal, start, end, diagnostic, rawDuration, source, spans, consumed);
        }

        private static ProgressSaveLedger.Boundary ReadBoundary(object value, string path)
        {
            var fields = Object(value, path);
            Fields(fields, path, BoundaryFields);
            string id = ReadOpaqueId(fields["boundaryId"], path + "/boundaryId");
            string generation = ReadOpaqueId(fields["generationId"], path + "/generationId");
            long revision = ReadSequence(fields["observationRevision"], path + "/observationRevision");
            var role = ReadBoundaryRole(fields["role"], path + "/role");
            var status = ReadMeasurement(fields["utcStatus"], path + "/utcStatus");
            long? ticks = ReadUtc(fields["utcTicks"], path + "/utcTicks");
            string diagnostic = ReadOptionalDiagnostic(fields["diagnostic"], path + "/diagnostic");
            CheckUtcPair(status, ticks, diagnostic, path);
            bool paused = ReadFlag(fields["paused"], path + "/paused");
            return new ProgressSaveLedger.Boundary(id, generation, revision, role, status, ticks, diagnostic, paused);
        }

        private static ProgressSaveLedger.PolicySource ReadPolicySource(object value, string path)
        {
            var fields = Object(value, path);
            Fields(fields, path, PolicySourceFields);
            string definition = ReadDefinitionIdentity(fields["definitionIdentity"], path + "/definitionIdentity");
            string support = Text(fields["supportIdentity"], path + "/supportIdentity");
            int schema = ReadSchemaVersion(fields["offlinePolicySchema"], path + "/offlinePolicySchema");
            string version = ReadSourceVersion(fields["offlinePolicyVersion"], path + "/offlinePolicyVersion");
            return new ProgressSaveLedger.PolicySource(definition, support, schema, version);
        }

        private static ProgressSaveLedger.DispositionSpan ReadDisposition(object value, string path, bool hasSource, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, DispositionSpanFields);
            ExactValue from = ReadRatio(fields["rawFrom"], path + "/rawFrom", work);
            ExactValue to = ReadRatio(fields["rawTo"], path + "/rawTo", work, positive: true);
            if (Compare(from, to, path, work) >= 0)
            {
                throw new InvalidField(InvalidAllocation, path);
            }

            var disposition = ReadDispositionKind(fields["disposition"], path + "/disposition");
            string reason = ReadOptionalDiagnostic(fields["reason"], path + "/reason");
            var targets = ReadProductionIds(fields["productionIds"], path + "/productionIds");
            bool approved = disposition == ProgressSaveLedger.DispositionKind.Approved;
            if (approved ? !hasSource || reason != null : reason == null || targets.Count != 0)
            {
                throw new InvalidField(InvalidAllocation, path);
            }

            return new ProgressSaveLedger.DispositionSpan(from, to, disposition, reason, targets);
        }

        private static ProgressSaveLedger.SettlementReceipt ReadReceipt(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, SettlementReceiptFields);
            var span = ReadOfflineSpan(fields["span"], path + "/span", work);
            if (Compare(span.From, span.To, path + "/span", work) >= 0)
            {
                throw new InvalidField(InvalidAllocation, path + "/span");
            }

            string generation = ReadOpaqueId(fields["generationId"], path + "/generationId");
            long revision = ReadSequence(fields["gameplayRevision"], path + "/gameplayRevision");
            var deltas = ReadDeltas(fields["automationDeltas"], path + "/automationDeltas", work);
            return new ProgressSaveLedger.SettlementReceipt(span, generation, revision, deltas);
        }

        private static List<ProgressSaveLedger.ProductionDelta> ReadDeltas(object value, string path, ProgressSaveReadWork work)
        {
            var deltas = ReadArray(value, path, PrototypePolicyLimits.MaximumAutomations, "InvalidShape", (item, at) => ReadDelta(item, at, work));
            CheckUnique(deltas, delta => delta.ContentId, path, "contentId", "DuplicateGameplayContent");
            return deltas;
        }

        private static ProgressSaveLedger.ProductionDelta ReadDelta(object value, string path, ProgressSaveReadWork work)
        {
            var fields = Object(value, path);
            Fields(fields, path, ProductionDeltaFields);
            string id = ReadId(fields["contentId"], "automation", path + "/contentId");
            string cyclesPath = path + "/completedUnitCycles";
            work.Take(cyclesPath).Consume();
            var cycles = ReadCount(fields["completedUnitCycles"], cyclesPath);
            ExactValue produced = ReadRatio(fields["produced"], path + "/produced", work);
            return new ProgressSaveLedger.ProductionDelta(id, cycles, produced);
        }

        private static List<T> ReadArray<T>(object value, string path, int maximum, string limitCode, Func<object, string, T> read)
        {
            object[] items = ArrayValue(value, path);
            if (items.Length > maximum)
            {
                throw new InvalidField(limitCode, path);
            }

            var values = new List<T>(items.Length);
            for (int index = 0; index < items.Length; index++)
            {
                values.Add(read(items[index], Item(path, index)));
            }

            return values;
        }

        private static void CheckUnique<T, TKey>(List<T> values, Func<T, TKey> key, string path, string field, string errorCode)
        {
            var keys = new HashSet<TKey>();
            for (int index = 0; index < values.Count; index++)
            {
                if (!keys.Add(key(values[index])))
                {
                    throw new InvalidField(errorCode, Item(path, index) + "/" + field);
                }
            }
        }

        private static string ReadParent(object value, string path, long sequence)
        {
            if ((sequence == 1) != (value == null))
            {
                throw new InvalidField(HistoryConflict, path);
            }

            return value == null ? null : ReadOpaqueId(value, path);
        }

        private static string ReadOpaqueId(object value, string path)
        {
            if (!(value is string id) || id.Length != 32 || id == "00000000000000000000000000000000" || !Regex.IsMatch(id, @"\A[0-9a-f]{32}\z"))
            {
                throw new InvalidField("InvalidShape", path);
            }

            return id;
        }

        private static int ReadSchemaVersion(object value, string path)
        {
            long version = value is int integer ? integer : value is long wide ? wide : 0;
            if (version < 1 || version > int.MaxValue)
            {
                throw new InvalidField("InvalidVersion", path);
            }

            return (int)version;
        }

        private static string ReadSourceVersion(object value, string path)
        {
            string text = value as string;
            if (text != null && text.Length == 44)
            {
                try
                {
                    byte[] bytes = Convert.FromBase64String(text);
                    if (bytes.Length == 32 && string.Equals(Convert.ToBase64String(bytes), text, StringComparison.Ordinal))
                    {
                        return text;
                    }
                }
                catch (FormatException)
                {
                    throw new InvalidField("InvalidShape", path);
                }
            }

            throw new InvalidField("InvalidShape", path);
        }

        private static ProgressSaveLedger.BoundaryRole ReadBoundaryRole(object value, string path)
        {
            switch (value as string)
            {
                case "Observation": return ProgressSaveLedger.BoundaryRole.Observation;
                case "Suspend": return ProgressSaveLedger.BoundaryRole.Suspend;
                case "Resume": return ProgressSaveLedger.BoundaryRole.Resume;
                case "Restart": return ProgressSaveLedger.BoundaryRole.Restart;
                default: throw new InvalidField("InvalidShape", path);
            }
        }

        private static ProgressSaveLedger.DispositionKind ReadDispositionKind(object value, string path)
        {
            switch (value as string)
            {
                case "Approved": return ProgressSaveLedger.DispositionKind.Approved;
                case "Excluded": return ProgressSaveLedger.DispositionKind.Excluded;
                case "Held": return ProgressSaveLedger.DispositionKind.Held;
                default: throw new InvalidField("InvalidShape", path);
            }
        }
    }
}
