using System;
using System.Linq;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    public sealed class ProgressSaveDocumentWriter : IProgressSaveDocumentCodec
    {
        private readonly ProgressSaveDocumentReader _reader = new ProgressSaveDocumentReader();

        public FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope)
        {
            return Encode(envelope, null);
        }

        FeatureValidationResult<ProgressSaveEnvelope> IProgressSaveDocumentCodec.ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner,
            ProgressSaveKey sourceKey, ProgressSaveValidationWork work)
        {
            return _reader.ReadEnvelope(bytes, expectedOwner, sourceKey, work);
        }

        public FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope, ProgressSaveValidationWork work)
        {
            if (envelope == null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            try
            {
                byte[] bytes = new EnvelopeEncoding(work).Write(envelope);
                ProgressSaveKey owner = envelope.Header.Owner;
                var decoded = _reader.ReadEnvelope(bytes, owner, owner, work);
                return decoded.IsValid ? FeatureValidationResult<byte[]>.Success(bytes) : FeatureValidationResult<byte[]>.Failure(decoded.Error);
            }
            catch (InvalidField error)
            {
                return FeatureValidationResult<byte[]>.Failure(new FeatureDiagnostic(error.Code, error.Field, details: error.Details));
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return FeatureValidationResult<byte[]>.Failure(error.Diagnostic);
            }
        }

        private sealed class EnvelopeEncoding
        {
            private readonly ProgressSaveJsonWriter _json;

            internal EnvelopeEncoding(ProgressSaveValidationWork work)
            {
                _json = new ProgressSaveJsonWriter(work);
            }

            internal byte[] Write(ProgressSaveEnvelope envelope)
            {
                ProgressSaveEnvelopeHeader header = envelope.Header;
                _json.Object(() =>
                {
                    _json.Field("saveSchema", header.SaveSchema);
                    _json.Field("gameId", header.Owner.GameId);
                    _json.Field("slotId", header.Owner.SlotId);
                    _json.Field("contentRevision", header.ContentRevision);
                    _json.Field("numericSchema", header.NumericSchema);
                    _json.Field("timeSchema", header.TimeSchema);
                    _json.ObjectField("payload", envelope.Payload, WritePayload);
                });
                return _json.Finish();
            }

            private void WritePayload(ProgressSavePayload value)
            {
                _json.ObjectField("provenance", value.Provenance, WriteProvenance);
                _json.ObjectField("state", value.State, WriteState);
                _json.ObjectField("facts", value.Facts, WriteFacts);
                _json.ObjectField("time", value.Time, WriteTime);
                _json.ObjectField("observation", value.Observation, WriteObservation);
                _json.ObjectField("lifecycle", value.Lifecycle, WriteLifecycle);
                _json.ObjectField("capture", value.Capture, WriteCapture);
                _json.ObjectField("ledger", value.Ledger, WriteLedger);
            }

            private void WriteProvenance(ProgressSaveProvenance value)
            {
                _json.Field("definitionSchema", value.DefinitionSchema);
                _json.Field("graphRevision", value.GraphRevision);
                _json.Field("supportRevision", value.SupportRevision);
                _json.Field("identifierPolicyRevision", value.IdentifierPolicyRevision);
                _json.Field("registryRevision", value.RegistryRevision);
                _json.Field("configurationIdentity", value.ConfigurationIdentity);
                _json.Field("graphIdentity", value.GraphIdentity);
                _json.Field("supportIdentity", value.SupportIdentity);
                _json.Field("featurePolicyIdentity", value.FeaturePolicyIdentity);
                _json.Field("isTestSupport", value.IsTestSupport);
                _json.Field("prototypePolicySchema", value.PrototypePolicySchema);
                _json.Field("prototypePolicyRevision", value.PrototypePolicyRevision);
                _json.Field("policySourceVersion", value.PolicySourceVersion);
                _json.Field("policyIdentity", value.PolicyIdentity);
                _json.Field("definitionIdentity", value.DefinitionIdentity);
                if (value.PolicySourceKey != null)
                {
                    _json.Field("policySourceKey", value.PolicySourceKey);
                }
            }

            private void WriteState(ProgressSaveState value)
            {
                _json.Field("resourceId", value.ResourceId);
                _json.Field("balance", value.Balance);
                _json.ArrayField("automations", value.Automations.OrderBy(row => row == null ? null : row.ContentId, StringComparer.Ordinal),
                    row => _json.ObjectValue(row, WriteAutomationState));
            }

            private void WriteAutomationState(AutomationState value)
            {
                _json.Field("contentId", value.ContentId);
                _json.Field("owned", value.Owned);
                _json.Field("purchaseIndex", value.PurchaseIndex);
                _json.ArrayField("groups", value.Groups, row => _json.ObjectValue(row, WriteGroup));
            }

            private void WriteGroup(ProductionGroup value)
            {
                _json.Field("automationId", value.AutomationId);
                _json.Field("resourceId", value.ResourceId);
                _json.Field("definitionIdentity", value.DefinitionIdentity);
                _json.Field("quantity", value.Quantity);
                _json.Field("period", value.Period);
                _json.Field("production", value.Production);
                _json.Field("progress", value.Progress);
            }

            private void WriteFacts(ProgressSaveFacts value)
            {
                _json.Field("resourceId", value.ResourceId);
                _json.Field("tapCount", value.TapCount);
                _json.Field("tapAcquired", value.TapAcquired);
                _json.Field("productionAcquired", value.ProductionAcquired);
                _json.Field("totalAcquired", value.TotalAcquired);
                _json.Field("purchaseSpent", value.PurchaseSpent);
                _json.ArrayField("automations", value.Automations.OrderBy(row => row == null ? null : row.ContentId, StringComparer.Ordinal),
                    row => _json.ObjectValue(row, WriteAutomationFacts));
            }

            private void WriteAutomationFacts(AutomationFacts value)
            {
                _json.Field("contentId", value.ContentId);
                _json.Field("purchases", value.Purchases);
                _json.Field("spent", value.Spent);
                _json.Field("produced", value.Produced);
                _json.Field("completedUnitCycles", value.CompletedUnitCycles);
            }

            private void WriteTime(ProgressSaveTime value)
            {
                _json.Field("activePlay", value.ActivePlay);
                _json.Field("simulation", value.Simulation);
                _json.Field("lastCompletedReceipt", value.LastCompletedReceipt);
                _json.Field("headConsumed", value.HeadConsumed);
                _json.ArrayField("pending", value.Pending, row => _json.ObjectValue(row, WritePending));
            }

            private void WritePending(ProgressSaveTime.PendingSegment value)
            {
                _json.Field("receipt", value.Receipt);
                _json.Field("route", value.Route.ToString());
                _json.Field("duration", value.Duration);
                _json.ArrayField("productionIds", value.ProductionIds.OrderBy(id => id, StringComparer.Ordinal), _json.StringValue);
                _json.ObjectField("context", value.Context, WritePendingContext);
                _json.ObjectField("offlineSpan", value.OfflineSpan, WriteOfflineSpan);
            }

            private void WritePendingContext(ProgressSaveTime.PendingContext value)
            {
                _json.Field("definitionIdentity", value.DefinitionIdentity);
                _json.Field("revision", value.Revision);
            }

            private void WriteOfflineSpan(ProgressSaveTime.OfflineSpan value)
            {
                _json.Field("intervalOrdinal", value.IntervalOrdinal);
                _json.Field("from", value.From);
                _json.Field("to", value.To);
            }

            private void WriteObservation(ProgressSaveObservation value)
            {
                _json.Field("revision", value.Revision);
                _json.Field("utcStatus", value.UtcStatus.ToString());
                _json.Field("utcTicks", value.UtcTicks);
                _json.Field("diagnostic", value.Diagnostic);
            }

            private void WriteLifecycle(ProgressSaveLifecycle value)
            {
                _json.Field("paused", value.Paused);
                _json.Field("suspended", value.Suspended);
                _json.Field("closed", value.Closed);
                _json.Field("timeFaulted", value.TimeFaulted);
                _json.Field("wallStartUtcTicks", value.WallStartUtcTicks);
                _json.Field("boundaryDiagnostic", value.BoundaryDiagnostic);
                _json.Field("excludedWallDuration", value.ExcludedWallDuration);
            }

            private void WriteCapture(ProgressSaveCapture value)
            {
                _json.Field("gameplayRevision", value.GameplayRevision);
                _json.Field("observationRevision", value.ObservationRevision);
            }

            private void WriteLedger(ProgressSaveLedger value)
            {
                _json.Field("lineageId", value.LineageId);
                _json.Field("generationId", value.GenerationId);
                _json.Field("generationSequence", value.GenerationSequence);
                _json.Field("parentGenerationId", value.ParentGenerationId);
                _json.Field("nextIntervalOrdinal", value.NextIntervalOrdinal);
                _json.ObjectField("checkpoint", value.Checkpoint, WriteCheckpoint);
                _json.ArrayField("priorGenerations", value.PriorGenerations, row => _json.ObjectValue(row, WriteGeneration),
                    (prior, next) => prior.Sequence > next.Sequence);
                _json.ArrayField("intervals", value.Intervals, row => _json.ObjectValue(row, WriteInterval),
                    (prior, next) => prior.Ordinal > next.Ordinal);
                _json.ArrayField("receipts", value.Receipts, row => _json.ObjectValue(row, WriteReceipt), ReceiptDescends);
            }

            private void WriteCheckpoint(ProgressSaveLedger.HistoryCheckpoint value)
            {
                _json.Field("retiredThroughIntervalOrdinal", value.RetiredThroughIntervalOrdinal);
                _json.Field("consumedOfflineSeconds", value.ConsumedOfflineSeconds);
                _json.ArrayField("automationTotals", value.AutomationTotals.OrderBy(row => row == null ? null : row.ContentId, StringComparer.Ordinal),
                    row => _json.ObjectValue(row, WriteProductionDelta));
                _json.ObjectField("generationAnchor", value.GenerationAnchor, WriteGeneration);
            }

            private void WriteGeneration(ProgressSaveLedger.GenerationLink value)
            {
                _json.Field("generationId", value.GenerationId);
                _json.Field("sequence", value.Sequence);
                _json.Field("parentGenerationId", value.ParentGenerationId);
            }

            private void WriteInterval(ProgressSaveLedger.Interval value)
            {
                _json.Field("ordinal", value.Ordinal);
                _json.ObjectField("start", value.Start, WriteBoundary);
                _json.ObjectField("end", value.End, WriteBoundary);
                _json.Field("diagnostic", value.Diagnostic);
                _json.Field("rawDuration", value.RawDuration);
                _json.ObjectField("policySource", value.PolicySource, WritePolicySource);
                _json.ArrayField("spans", value.Spans, row => _json.ObjectValue(row, WriteDisposition),
                    (prior, next) => _json.Descends(prior.RawFrom, next.RawFrom));
                _json.Field("consumed", value.Consumed);
            }

            private void WriteBoundary(ProgressSaveLedger.Boundary value)
            {
                _json.Field("boundaryId", value.BoundaryId);
                _json.Field("generationId", value.GenerationId);
                _json.Field("observationRevision", value.ObservationRevision);
                _json.Field("role", value.Role.ToString());
                _json.Field("utcStatus", value.UtcStatus.ToString());
                _json.Field("utcTicks", value.UtcTicks);
                _json.Field("diagnostic", value.Diagnostic);
                _json.Field("paused", value.Paused);
            }

            private void WritePolicySource(ProgressSaveLedger.PolicySource value)
            {
                _json.Field("definitionIdentity", value.DefinitionIdentity);
                _json.Field("supportIdentity", value.SupportIdentity);
                _json.Field("offlinePolicySchema", value.OfflinePolicySchema);
                _json.Field("offlinePolicyVersion", value.OfflinePolicyVersion);
            }

            private void WriteDisposition(ProgressSaveLedger.DispositionSpan value)
            {
                _json.Field("rawFrom", value.RawFrom);
                _json.Field("rawTo", value.RawTo);
                _json.Field("disposition", value.Disposition.ToString());
                _json.Field("reason", value.Reason);
                _json.ArrayField("productionIds", value.ProductionIds.OrderBy(id => id, StringComparer.Ordinal), _json.StringValue);
            }

            private void WriteReceipt(ProgressSaveLedger.SettlementReceipt value)
            {
                _json.ObjectField("span", value.Span, WriteOfflineSpan);
                _json.Field("generationId", value.GenerationId);
                _json.Field("gameplayRevision", value.GameplayRevision);
                _json.ArrayField("automationDeltas", value.AutomationDeltas.OrderBy(row => row == null ? null : row.ContentId, StringComparer.Ordinal),
                    row => _json.ObjectValue(row, WriteProductionDelta));
            }

            private void WriteProductionDelta(ProgressSaveLedger.ProductionDelta value)
            {
                _json.Field("contentId", value.ContentId);
                _json.Field("completedUnitCycles", value.CompletedUnitCycles);
                _json.Field("produced", value.Produced);
            }

            private bool ReceiptDescends(ProgressSaveLedger.SettlementReceipt prior, ProgressSaveLedger.SettlementReceipt next)
            {
                if (prior.Span == null || next.Span == null)
                {
                    return false;
                }

                int order = prior.Span.IntervalOrdinal.CompareTo(next.Span.IntervalOrdinal);
                return order > 0 || (order == 0 && _json.Descends(prior.Span.From, next.Span.From));
            }
        }
    }
}
