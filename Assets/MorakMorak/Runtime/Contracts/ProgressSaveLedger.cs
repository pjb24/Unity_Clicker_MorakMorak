using System.Collections.Generic;
using System.Numerics;

namespace MorakMorak.Contracts
{
    // Detached records preserve the evidence needed to verify ancestry and consumption before applying a save.
    public sealed class ProgressSaveLedger
    {
        public const int MaximumPriorGenerations = 256;
        public const int MaximumDetailedIntervals = 256;
        public const int MaximumDetailedReceipts = 1024;

        public ProgressSaveLedger(string lineageId, string generationId, long generationSequence, string parentGenerationId,
            long nextIntervalOrdinal, HistoryCheckpoint checkpoint, IEnumerable<GenerationLink> priorGenerations,
            IEnumerable<Interval> intervals, IEnumerable<SettlementReceipt> receipts)
        {
            LineageId = lineageId;
            GenerationId = generationId;
            GenerationSequence = generationSequence;
            ParentGenerationId = parentGenerationId;
            NextIntervalOrdinal = nextIntervalOrdinal;
            Checkpoint = checkpoint;
            PriorGenerations = GameplayStateLimits.Copy(priorGenerations, MaximumPriorGenerations);
            Intervals = GameplayStateLimits.Copy(intervals, MaximumDetailedIntervals);
            Receipts = GameplayStateLimits.Copy(receipts, MaximumDetailedReceipts);
        }

        public string LineageId { get; }
        public string GenerationId { get; }
        public long GenerationSequence { get; }
        public string ParentGenerationId { get; }
        public long NextIntervalOrdinal { get; }
        public HistoryCheckpoint Checkpoint { get; }
        public IReadOnlyList<GenerationLink> PriorGenerations { get; }
        public IReadOnlyList<Interval> Intervals { get; }
        public IReadOnlyList<SettlementReceipt> Receipts { get; }

        public sealed class HistoryCheckpoint
        {
            public HistoryCheckpoint(long retiredThroughIntervalOrdinal, ExactValue consumedOfflineSeconds,
                IEnumerable<ProductionDelta> automationTotals, GenerationLink generationAnchor)
            {
                RetiredThroughIntervalOrdinal = retiredThroughIntervalOrdinal;
                ConsumedOfflineSeconds = consumedOfflineSeconds;
                AutomationTotals = GameplayStateLimits.Copy(automationTotals, PrototypePolicyLimits.MaximumAutomations);
                GenerationAnchor = generationAnchor;
            }

            public long RetiredThroughIntervalOrdinal { get; }
            public ExactValue ConsumedOfflineSeconds { get; }
            public IReadOnlyList<ProductionDelta> AutomationTotals { get; }
            public GenerationLink GenerationAnchor { get; }
        }

        public sealed class GenerationLink
        {
            public GenerationLink(string generationId, long sequence, string parentGenerationId)
            {
                GenerationId = generationId;
                Sequence = sequence;
                ParentGenerationId = parentGenerationId;
            }

            public string GenerationId { get; }
            public long Sequence { get; }
            public string ParentGenerationId { get; }
        }

        public sealed class Interval
        {
            public Interval(long ordinal, Boundary start, Boundary end, string diagnostic, ExactValue rawDuration,
                PolicySource policySource, IEnumerable<DispositionSpan> spans, ExactValue consumed)
            {
                Ordinal = ordinal;
                Start = start;
                End = end;
                Diagnostic = diagnostic;
                RawDuration = rawDuration;
                PolicySource = policySource;
                Spans = GameplayStateLimits.Copy(spans, SavePolicyDocumentLimits.Progress.MaxItemsPerArray);
                Consumed = consumed;
            }

            public long Ordinal { get; }
            public Boundary Start { get; }
            public Boundary End { get; }
            public string Diagnostic { get; }
            public ExactValue RawDuration { get; }
            public PolicySource PolicySource { get; }
            public IReadOnlyList<DispositionSpan> Spans { get; }
            public ExactValue Consumed { get; }
        }

        public enum BoundaryRole
        {
            Observation,
            Suspend,
            Resume,
            Restart
        }

        public sealed class Boundary
        {
            public Boundary(string boundaryId, string generationId, long observationRevision, BoundaryRole role,
                ProgressSaveObservation.Measurement utcStatus, long? utcTicks, string diagnostic, bool paused)
            {
                BoundaryId = boundaryId;
                GenerationId = generationId;
                ObservationRevision = observationRevision;
                Role = role;
                UtcStatus = utcStatus;
                UtcTicks = utcTicks;
                Diagnostic = diagnostic;
                Paused = paused;
            }

            public string BoundaryId { get; }
            public string GenerationId { get; }
            public long ObservationRevision { get; }
            public BoundaryRole Role { get; }
            public ProgressSaveObservation.Measurement UtcStatus { get; }
            public long? UtcTicks { get; }
            public string Diagnostic { get; }
            public bool Paused { get; }
        }

        public sealed class PolicySource
        {
            public PolicySource(string definitionIdentity, string supportIdentity, int offlinePolicySchema, string offlinePolicyVersion)
            {
                DefinitionIdentity = definitionIdentity;
                SupportIdentity = supportIdentity;
                OfflinePolicySchema = offlinePolicySchema;
                OfflinePolicyVersion = offlinePolicyVersion;
            }

            public string DefinitionIdentity { get; }
            public string SupportIdentity { get; }
            public int OfflinePolicySchema { get; }
            public string OfflinePolicyVersion { get; }
        }

        public enum DispositionKind
        {
            Approved,
            Excluded,
            Held
        }

        public sealed class DispositionSpan
        {
            public DispositionSpan(ExactValue rawFrom, ExactValue rawTo, DispositionKind disposition, string reason,
                IEnumerable<string> productionIds)
            {
                RawFrom = rawFrom;
                RawTo = rawTo;
                Disposition = disposition;
                Reason = reason;
                ProductionIds = GameplayStateLimits.Copy(productionIds, PrototypePolicyLimits.MaximumAutomations);
            }

            public ExactValue RawFrom { get; }
            public ExactValue RawTo { get; }
            public DispositionKind Disposition { get; }
            public string Reason { get; }
            public IReadOnlyList<string> ProductionIds { get; }
        }

        public sealed class SettlementReceipt
        {
            public SettlementReceipt(ProgressSaveTime.OfflineSpan span, string generationId, long gameplayRevision,
                IEnumerable<ProductionDelta> automationDeltas)
            {
                Span = span;
                GenerationId = generationId;
                GameplayRevision = gameplayRevision;
                AutomationDeltas = GameplayStateLimits.Copy(automationDeltas, PrototypePolicyLimits.MaximumAutomations);
            }

            public ProgressSaveTime.OfflineSpan Span { get; }
            public string GenerationId { get; }
            public long GameplayRevision { get; }
            public IReadOnlyList<ProductionDelta> AutomationDeltas { get; }
        }

        public sealed class ProductionDelta
        {
            public ProductionDelta(string contentId, BigInteger completedUnitCycles, ExactValue produced)
            {
                ContentId = contentId;
                CompletedUnitCycles = completedUnitCycles;
                Produced = produced;
            }

            public string ContentId { get; }
            public BigInteger CompletedUnitCycles { get; }
            public ExactValue Produced { get; }
        }
    }
}
