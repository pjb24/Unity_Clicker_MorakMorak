using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSavePayloadReaderTests
    {
        [Test]
        public void ReadEnvelope_RepresentativeSave_DetachesAllEightAreas()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Fixture());
            var result = Read(bytes);
            Assert.That(result.IsValid, Is.True);
            Array.Clear(bytes, 0, bytes.Length);

            Assert.That(result.Value.Header.Owner.LogicalPath, Is.EqualTo("saves/game-0003/slot-0001/progress.json"));
            var payload = result.Value.Payload;
            Assert.That(payload.Provenance.PolicySourceKey, Is.EqualTo(" fixture:full-progress "));
            Assert.That(payload.State.ResourceId, Is.EqualTo("resource-0001"));
            Assert.That(payload.State.Automations[0].Groups[0].Production, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(payload.Facts.Automations[0].CompletedUnitCycles, Is.EqualTo(BigInteger.Zero));
            Assert.That(payload.Time.Pending[0].Receipt, Is.EqualTo(1));
            Assert.That(payload.Time.Pending[0].Duration, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(payload.Time.Pending[0].OfflineSpan, Is.Null);
            Assert.That(payload.Observation.UtcTicks, Is.EqualTo(0));
            Assert.That(payload.Observation.Diagnostic, Is.Null);
            Assert.That(payload.Lifecycle.WallStartUtcTicks, Is.Null);
            Assert.That(payload.Capture.ObservationRevision, Is.Zero);
            Assert.That(payload.Ledger.GenerationSequence, Is.EqualTo(1));
            Assert.That(payload.Ledger.ParentGenerationId, Is.Null);
        }

        [TestCase("provenance", "CompatibilityReviewRequired")]
        [TestCase("state", "MissingField")]
        [TestCase("facts", "MissingField")]
        [TestCase("time", "MissingField")]
        [TestCase("observation", "MissingField")]
        [TestCase("lifecycle", "MissingField")]
        [TestCase("capture", "MissingField")]
        [TestCase("ledger", "MissingField")]
        public void ReadEnvelope_RequiredAreaMissing_ReturnsNoEnvelope(string area, string code)
        {
            string text = Fixture();
            Match region = FindArea(text, area);
            int end = region.Index + region.Length;
            if (text[end] == ',')
            {
                text = text.Remove(region.Index, region.Length + 1);
            }
            else
            {
                Assert.That(text.Substring(region.Index - 2, 2), Is.EqualTo(",\n"));
                text = text.Remove(region.Index - 2, region.Length + 2);
            }

            AssertFailure(Read(text), code, "#/payload/" + area);
        }

        [TestCase("provenance", "null", "InvalidSaveProvenance")]
        [TestCase("state", "[]", "InvalidShape")]
        [TestCase("facts", "false", "InvalidShape")]
        [TestCase("time", "null", "InvalidShape")]
        [TestCase("observation", "1", "InvalidShape")]
        [TestCase("lifecycle", "\"running\"", "InvalidShape")]
        [TestCase("capture", "[]", "InvalidShape")]
        [TestCase("ledger", "null", "InvalidShape")]
        public void ReadEnvelope_RequiredAreaWrongType_RejectsAtTheArea(string area, string value, string code)
        {
            string text = Fixture();
            AssertFailure(Read(ReplaceArea(text, area, value)), code, "#/payload/" + area);
        }

        [TestCase("\"payload\": {", "\"payload\": {\"future\":{},", "#/payload/future")]
        [TestCase("\"purchaseIndex\": \"0\"", "\"purchaseIndex\": \"0\",\"future\":[]", "#/payload/state/automations/0/future")]
        [TestCase("\"offlineSpan\": null", "\"offlineSpan\": null,\"future\":0", "#/payload/time/pending/0/future")]
        [TestCase("\"generationAnchor\": null", "\"generationAnchor\": null,\"future\":null", "#/payload/ledger/checkpoint/future")]
        public void ReadEnvelope_UnregisteredField_PreservesSourceBytesAndReturnsNoPartialEnvelope(string from, string to, string field)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(ReplaceOnce(Fixture(), from, to));
            var before = (byte[])bytes.Clone();
            AssertFailure(Read(bytes), "UnknownField", field);
            CollectionAssert.AreEqual(before, bytes);
        }

        [Test]
        public void ReadEnvelope_NullableFields_DistinguishesExplicitNullFromMissingField()
        {
            string text = Fixture();
            Assert.That(Read(text).IsValid, Is.True);
            AssertFailure(Read(ReplaceOnce(text, ",\n      \"diagnostic\": null", "")), "MissingField", "#/payload/observation/diagnostic");
            AssertFailure(Read(ReplaceOnce(text, "      \"parentGenerationId\": null,\n", "")), "MissingField", "#/payload/ledger/parentGenerationId");
            AssertFailure(Read(ReplaceOnce(text, "\"policySourceKey\": \" fixture:full-progress \"", "\"policySourceKey\": null")),
                "InvalidSaveProvenance", "#/payload/provenance/policySourceKey");
        }

        [TestCase("\"contentId\": \"automation-0001\"", "\"contentId\": \"resource-0001\"", "InvalidIdentifier", "#/payload/state/automations/0/contentId")]
        [TestCase("\"owned\": \"1\"", "\"owned\": 1", "InvalidCount", "#/payload/state/automations/0/owned")]
        [TestCase("\"denominator\": \"2\"", "\"denominator\": \"0\"", "NonCanonical", "#/payload/state/automations/0/groups/0/production")]
        [TestCase("\"denominator\": \"2\"", "\"denominator\": 2", "NonCanonical", "#/payload/state/automations/0/groups/0/production")]
        [TestCase("\"receipt\": \"1\"", "\"receipt\": \"01\"", "InvalidTimeSequence", "#/payload/time/pending/0/receipt")]
        [TestCase("\"utcTicks\": \"0\"", "\"utcTicks\": null", "InvalidSaveProvenance", "#/payload/observation/utcTicks")]
        public void ReadEnvelope_InvalidNestedValue_PreservesAreaDiagnostic(string from, string to, string code, string field)
        {
            AssertFailure(Read(ReplaceOnce(Fixture(), from, to)), code, field);
        }

        [Test]
        public void ReadEnvelope_HeaderFailure_PrecedesPayloadFieldInterpretation()
        {
            string invalidPayload = ReplaceArea(Fixture(), "provenance", "null");
            AssertFailure(Read(ReplaceOnce(invalidPayload, "\"saveSchema\": 1", "\"saveSchema\": 2")), "UnsupportedSaveSchema", "#/saveSchema");
            AssertFailure(Read(ReplaceOnce(invalidPayload, "\"slotId\": \"slot-0001\"", "\"slotId\": \"slot-0002\"")), "SaveOwnerMismatch", "#/slotId");
        }

        [Test]
        public void ReadEnvelope_ExactOperationsAcrossAreas_SharesTheSaveBudgetWithoutReset()
        {
            string text = Fixture();
            // Each receipt uses three span operations and two numeric operations per automation delta.
            // 500 receipts with 64 deltas consume 65,500 operations before the other areas.
            var deltas = new StringBuilder("[");
            for (int index = 1; index <= 64; index++)
            {
                if (index != 1)
                {
                    deltas.Append(',');
                }

                deltas.Append("{\"contentId\":\"automation-").Append(index.ToString("D4", CultureInfo.InvariantCulture))
                    .Append("\",\"completedUnitCycles\":\"0\",\"produced\":").Append(Ratio("0", "1")).Append('}');
            }

            const string generation = "22222222222222222222222222222222";
            string receipt = "{\"span\":{\"intervalOrdinal\":\"1\",\"from\":" + Ratio("0", "1") + ",\"to\":" + Ratio("1", "1")
                + "},\"generationId\":\"" + generation + "\",\"gameplayRevision\":\"0\",\"automationDeltas\":" + deltas.Append(']') + "}";
            string denseLedger = ReplaceOnce(text, "\"receipts\": []", "\"receipts\": [" + string.Join(",", Enumerable.Repeat(receipt, 500)) + "]");
            Assert.That(Read(denseLedger).IsValid, Is.True);

            string pending = LocatePending(denseLedger);
            string segment = Regex.Match(pending, @"(?ms)^        \{.*?^        \}").Value;
            Assert.That(segment, Is.Not.Empty);
            var segments = new string[64];
            for (int index = 0; index < segments.Length; index++)
            {
                segments[index] = ReplaceOnce(segment, "\"receipt\": \"1\"", "\"receipt\": \"" + (index + 1).ToString(CultureInfo.InvariantCulture) + "\"");
            }

            string overBudget = ReplaceOnce(denseLedger, pending, "      \"pending\": [\n" + string.Join(",\n", segments) + "\n      ]");
            var result = Read(overBudget);
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo("SaveValidationBudgetExceeded"));
            Assert.That(result.Error.Field, Does.StartWith("#/payload/ledger/receipts/"));
        }

        private static string Fixture()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, "Tools", "Validation", "Fixtures", "FullProgressSaveV1.json"), new UTF8Encoding(false, true))
                .Replace("\r\n", "\n");
        }

        private static Match FindArea(string text, string area)
        {
            var match = Regex.Match(text, "(?ms)^    \"" + Regex.Escape(area) + "\": \\{.*?^    \\}");
            Assert.That(match.Success, Is.True, area);
            return match;
        }

        private static string ReplaceArea(string text, string area, string value)
        {
            Match match = FindArea(text, area);
            return text.Remove(match.Index, match.Length).Insert(match.Index, "    \"" + area + "\": " + value);
        }

        private static string LocatePending(string text)
        {
            var match = Regex.Match(text, @"(?ms)^      ""pending"": \[.*?^      \]");
            Assert.That(match.Success, Is.True);
            return match.Value;
        }

        private static string Ratio(string numerator, string denominator)
        {
            return "{\"numericSchema\":1,\"numerator\":\"" + numerator + "\",\"denominator\":\"" + denominator + "\"}";
        }

        private static string ReplaceOnce(string text, string from, string to)
        {
            int start = text.IndexOf(from, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), from);
            return text.Remove(start, from.Length).Insert(start, to);
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> Read(string text)
        {
            return Read(Encoding.UTF8.GetBytes(text));
        }

        private static FeatureValidationResult<ProgressSaveEnvelope> Read(byte[] bytes)
        {
            ProgressSaveKey owner = ProgressSaveKey.Create("game-0003", "slot-0001").Value;
            return new ProgressSaveDocumentReader().ReadEnvelope(bytes, owner, owner);
        }

        private static void AssertFailure(FeatureValidationResult<ProgressSaveEnvelope> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }
    }
}
