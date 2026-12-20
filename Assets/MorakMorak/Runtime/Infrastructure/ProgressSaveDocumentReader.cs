using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Contracts;
using static MorakMorak.Infrastructure.PolicyProfileJson;

namespace MorakMorak.Infrastructure
{
    public sealed class ProgressSaveDocumentReader
    {
        private const string BudgetCode = "SaveInputBudgetExceeded";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly SavePolicyDocumentLimits Limits = SavePolicyDocumentLimits.Progress;
        private static readonly StrictJson.CollectionLimits Collections = new StrictJson.CollectionLimits(
            Limits.MaxValueNodes, Limits.MaxMembersPerObject, Limits.MaxItemsPerArray,
            Limits.MaxPropertyNameUtf16Units, Limits.MaxStringUtf16Units);
        private static readonly string[] PayloadFields = { "provenance", "state", "facts", "time", "observation", "lifecycle", "capture", "ledger" };
        private readonly ProgressSaveGameplayReader _gameplay = new ProgressSaveGameplayReader();
        private readonly ProgressSaveTimeReader _time = new ProgressSaveTimeReader();
        private readonly ProgressSaveLedgerReader _ledger = new ProgressSaveLedgerReader();

        public FeatureValidationResult<ParsedDocument> Read(byte[] bytes, ProgressSaveKey expectedOwner, ProgressSaveKey sourceKey)
        {
            return Read(bytes, expectedOwner, sourceKey, null);
        }

        private FeatureValidationResult<ParsedDocument> Read(byte[] bytes, ProgressSaveKey expectedOwner, ProgressSaveKey sourceKey,
            ProgressSaveValidationWork work)
        {
            if (expectedOwner == null)
            {
                throw new ArgumentNullException(nameof(expectedOwner));
            }

            if (sourceKey == null)
            {
                throw new ArgumentNullException(nameof(sourceKey));
            }

            FeatureDiagnostic mismatch = sourceKey.CheckOwner(expectedOwner);
            if (mismatch != null)
            {
                return FeatureValidationResult<ParsedDocument>.Failure(mismatch);
            }

            if (bytes == null)
            {
                return Failure("MissingSaveBytes", "bytes");
            }

            if (bytes.Length > Limits.MaxUtf8Bytes)
            {
                return Failure(BudgetCode, "bytes", "maxUtf8Bytes");
            }

            int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            string text;
            try
            {
                text = Utf8.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                return Failure("InvalidEncoding", "bytes");
            }

            var parsed = StrictJson.Parse(text, Limits.MaxDecodedUtf16Units, Limits.MaxContainerDepth, BudgetCode, "#",
                containersOnly: true, collectionLimits: Collections, preserveNegativeZero: true, saveWork: work);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<ParsedDocument>.Failure(parsed.Error);
            }

            var header = ProgressSaveEnvelopeHeader.Read(parsed.Value, expectedOwner);
            if (!header.IsValid)
            {
                return FeatureValidationResult<ParsedDocument>.Failure(header.Error);
            }

            // StrictJson supplies both objects. The header admits only an object payload after checking ownership and versions.
            var envelope = (Dictionary<string, object>)parsed.Value;
            var payload = (Dictionary<string, object>)envelope["payload"];
            return FeatureValidationResult<ParsedDocument>.Success(new ParsedDocument(header.Value, payload));
        }

        // A structurally readable envelope still requires compatibility and full candidate validation before use.
        public FeatureValidationResult<ProgressSaveEnvelope> ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner, ProgressSaveKey sourceKey,
            ProgressSaveValidationWork work = null)
        {
            work = work ?? new ProgressSaveValidationWork();
            var admitted = Read(bytes, expectedOwner, sourceKey, work);
            if (!admitted.IsValid)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(admitted.Error);
            }

            try
            {
                var payload = ReadPayload(admitted.Value.Payload, new ProgressSaveReadWork(work));
                if (!payload.IsValid)
                {
                    return FeatureValidationResult<ProgressSaveEnvelope>.Failure(payload.Error);
                }

                return FeatureValidationResult<ProgressSaveEnvelope>.Success(new ProgressSaveEnvelope(admitted.Value.Header, payload.Value));
            }
            catch (ProgressSaveValidationWork.LimitExceeded error)
            {
                return FeatureValidationResult<ProgressSaveEnvelope>.Failure(error.Diagnostic);
            }
        }

        private FeatureValidationResult<ProgressSavePayload> ReadPayload(Dictionary<string, object> fields, ProgressSaveReadWork work)
        {
            const string path = "#/payload";
            if (!fields.ContainsKey("provenance"))
            {
                return PolicyProfileJson.Failure<ProgressSavePayload>("CompatibilityReviewRequired", path + "/provenance");
            }

            try
            {
                Fields(fields, path, PayloadFields);
            }
            catch (InvalidField error)
            {
                return PolicyProfileJson.Failure<ProgressSavePayload>(error.Code, error.Field);
            }

            var provenance = ProgressSaveProvenance.Read(fields["provenance"]);
            if (!provenance.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(provenance.Error);
            }

            var state = _gameplay.ReadState(fields["state"], work);
            if (!state.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(state.Error);
            }

            var facts = _gameplay.ReadFacts(fields["facts"], work);
            if (!facts.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(facts.Error);
            }

            var time = _time.ReadTime(fields["time"], work);
            if (!time.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(time.Error);
            }

            var observation = _time.ReadObservation(fields["observation"]);
            if (!observation.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(observation.Error);
            }

            var lifecycle = _time.ReadLifecycle(fields["lifecycle"], work);
            if (!lifecycle.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(lifecycle.Error);
            }

            var capture = _time.ReadCapture(fields["capture"]);
            if (!capture.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(capture.Error);
            }

            var ledger = _ledger.Read(fields["ledger"], work);
            if (!ledger.IsValid)
            {
                return FeatureValidationResult<ProgressSavePayload>.Failure(ledger.Error);
            }

            return FeatureValidationResult<ProgressSavePayload>.Success(new ProgressSavePayload(provenance.Value, state.Value, facts.Value,
                time.Value, observation.Value, lifecycle.Value, capture.Value, ledger.Value));
        }

        private static FeatureValidationResult<ParsedDocument> Failure(string code, string field, string details = null)
        {
            return FeatureValidationResult<ParsedDocument>.Failure(new FeatureDiagnostic(code, field, details: details));
        }

        public sealed class ParsedDocument
        {
            internal ParsedDocument(ProgressSaveEnvelopeHeader header, Dictionary<string, object> payload)
            {
                Header = header;
                Payload = payload;
            }

            public ProgressSaveEnvelopeHeader Header { get; }
            internal Dictionary<string, object> Payload { get; }
        }
    }
}
