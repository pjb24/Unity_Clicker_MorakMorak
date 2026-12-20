using System;
using System.Globalization;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveDocumentReaderTests
    {
        private const string BudgetCode = "SaveInputBudgetExceeded";
        private const int MaximumBytes = 33554432;

        [TestCase(false)]
        [TestCase(true)]
        public void Read_ValidUtf8WithOptionalLeadingBom_AdmitsHeaderAndLeavesPayloadUninterpreted(bool withBom)
        {
            string prefix = withBom ? "\uFEFF" : "";
            byte[] bytes = Encoding.UTF8.GetBytes(prefix + Envelope("{\"state\":\"저장\uD83D\uDE00\",\"future\":null}"));
            var result = Read(bytes);

            Assert.That(result.IsValid, Is.True);
            Array.Clear(bytes, 0, bytes.Length);
            Assert.That(result.Value.Header.Owner.LogicalPath, Is.EqualTo("saves/game-0003/slot-0002/progress.json"));
            Assert.That(result.Value.Header.ContentRevision, Is.EqualTo(7));
        }

        [Test]
        public void Read_InvalidUtf8AfterBom_RejectsInsteadOfReplacingBytes()
        {
            byte[] bytes = Encoding.UTF8.GetBytes("\uFEFF" + Envelope("{\"x\":\"a\"}"));
            bytes[bytes.Length - 4] = 0xC0;
            var original = (byte[])bytes.Clone();

            AssertFailure(Read(bytes), "InvalidEncoding", "bytes");
            CollectionAssert.AreEqual(original, bytes);
        }

        [Test]
        public void Read_Utf16WithBom_RejectsEncoding()
        {
            byte[] bytes = Encoding.Unicode.GetBytes("\uFEFF" + Envelope("{}"));
            AssertFailure(Read(bytes), "InvalidEncoding", "bytes");
        }

        [TestCase("\uFEFF\uFEFF")]
        [TestCase(" \uFEFF")]
        public void Read_Utf8BomOutsideAllowedPosition_RejectsJson(string prefix)
        {
            AssertFailure(Read(prefix + Envelope("{}")), "InvalidJson");
        }

        [TestCase("{\"x\":0,}", "InvalidJson")]
        [TestCase("{/*comment*/\"x\":0}", "InvalidJson")]
        [TestCase("{\"x\":01}", "InvalidJson")]
        [TestCase("{\"x\":\"\\uD800\"}", "InvalidJson")]
        [TestCase("{\"x\":1,\"\\u0078\":2}", "DuplicateJsonKey")]
        public void Read_InvalidPayloadSyntax_RejectsBeforeHeaderAdmission(string payload, string code)
        {
            AssertFailure(Read(Envelope(payload)), code);
        }

        [Test]
        public void Read_InvalidWholeDocument_RejectsTrailingObjectAndDuplicateOwner()
        {
            AssertFailure(Read(Envelope("{}") + "{}"), "InvalidJson");
            AssertFailure(Read("{\"gameId\":\"game-0003\"," + Envelope("{}").Substring(1)), "DuplicateJsonKey");
        }

        [TestCase("[]", "#")]
        [TestCase("null", "#")]
        [TestCase("1", "#")]
        public void Read_NonObjectRoot_ReportsInvalidShape(string text, string field)
        {
            AssertFailure(Read(text), "InvalidShape", field);
        }

        [TestCase("game-0004", "slot-0002", "#/gameId")]
        [TestCase("game-0003", "slot-0001", "#/slotId")]
        public void Read_OtherSourceKey_RejectsBeforeDecoding(string game, string slot, string field)
        {
            var source = ProgressSaveKey.Create(game, slot).Value;
            var result = new ProgressSaveDocumentReader().Read(new byte[] { 0xFF }, Owner(), source);
            AssertFailure(result, "SaveOwnerMismatch", field);
        }

        [TestCase("game-0004", "slot-0002", "#/gameId")]
        [TestCase("game-0003", "slot-0001", "#/slotId")]
        public void Read_OtherEnvelopeOwner_RejectsBeforeUnsupportedVersionAndPayloadShape(string game, string slot, string field)
        {
            AssertFailure(Read(Envelope("null", game: game, slot: slot, save: "2")), "SaveOwnerMismatch", field);
        }

        [TestCase("2", "1", "1", "UnsupportedSaveSchema", "#/saveSchema")]
        [TestCase("1", "2", "1", "UnsupportedNumericSchema", "#/numericSchema")]
        [TestCase("1", "1", "2", "UnsupportedTimeSchema", "#/timeSchema")]
        [TestCase("1.0", "1", "1", "InvalidVersion", "#/saveSchema")]
        [TestCase("1", "1e0", "1", "InvalidVersion", "#/numericSchema")]
        [TestCase("1", "1", "\"1\"", "InvalidVersion", "#/timeSchema")]
        [TestCase("1", "1", "2147483648", "InvalidVersion", "#/timeSchema")]
        public void Read_BadVersion_RejectsBeforePayloadShape(string save, string numeric, string time, string code, string field)
        {
            AssertFailure(Read(Envelope("null", save: save, numeric: numeric, time: time)), code, field);
        }

        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("false")]
        public void Read_MatchingHeaderWithNonObjectPayload_Rejects(string payload)
        {
            AssertFailure(Read(Envelope(payload)), "InvalidShape", "#/payload");
        }

        [Test]
        public void Read_NullBytesOrMissingPayload_DistinguishesMissingInputs()
        {
            AssertFailure(Read((byte[])null), "MissingSaveBytes", "bytes");
            AssertFailure(Read(Envelope("{}").Replace(",\"payload\":{}", "")), "MissingField", "#/payload");
        }

        [TestCase(-1, false)]
        [TestCase(0, false)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        public void Read_ByteBudget_IsInclusiveAndCountsTransportBom(int delta, bool withBom)
        {
            var bytes = new byte[MaximumBytes + delta];
            byte[] prefix = Encoding.UTF8.GetBytes((withBom ? "\uFEFF" : "") + Envelope("{}"));
            Buffer.BlockCopy(prefix, 0, bytes, 0, prefix.Length);
            for (int index = prefix.Length; index < bytes.Length; index++)
            {
                bytes[index] = 0x20;
            }

            var result = Read(bytes);
            if (delta <= 0)
            {
                Assert.That(result.IsValid, Is.True);
            }
            else
            {
                AssertBudget(result, "maxUtf8Bytes");
            }
        }

        [TestCase(21, true)]
        [TestCase(22, true)]
        [TestCase(23, false)]
        public void Read_ContainerDepth_CountsEnvelopeAndPayloadAsContainers(int arrays, bool valid)
        {
            string nested = new string('[', arrays) + "0" + new string(']', arrays);
            AssertLimitOutcome(Read(Envelope("{\"x\":" + nested + "}")), valid, "maxContainerDepth");
        }

        [TestCase(63, true)]
        [TestCase(64, true)]
        [TestCase(65, false)]
        public void Read_ObjectMembers_EnforcesLimitPerObject(int count, bool valid)
        {
            var payload = new StringBuilder("{");
            for (int index = 0; index < count; index++)
            {
                if (index != 0)
                {
                    payload.Append(',');
                }

                payload.Append("\"k").Append(index.ToString(CultureInfo.InvariantCulture)).Append("\":0");
            }

            AssertLimitOutcome(Read(Envelope(payload.Append('}').ToString())), valid, "maxMembersPerObject");
        }

        [TestCase(4095, true)]
        [TestCase(4096, true)]
        [TestCase(4097, false)]
        public void Read_ArrayItems_EnforcesLimitPerArray(int count, bool valid)
        {
            var payload = new StringBuilder("{\"x\":");
            AppendArray(payload, count);
            AssertLimitOutcome(Read(Envelope(payload.Append('}').ToString())), valid, "maxItemsPerArray");
        }

        [TestCase(524287, true)]
        [TestCase(524288, true)]
        [TestCase(524289, false)]
        public void Read_ValueNodes_CountsContainersScalarsAndNullButNotKeys(int total, bool valid)
        {
            // Base nodes are the envelope, six header values, the payload, and the outer array.
            int remaining = total - 9;
            var payload = new StringBuilder("{\"x\":[");
            bool first = true;
            while (remaining > 0)
            {
                if (!first)
                {
                    payload.Append(',');
                }

                int count = Math.Min(4096, remaining - 1);
                AppendArray(payload, count);
                remaining -= count + 1;
                first = false;
            }

            AssertLimitOutcome(Read(Envelope(payload.Append("]}").ToString())), valid, "maxValueNodes");
        }

        [TestCase(125, true)]
        [TestCase(126, true)]
        [TestCase(127, false)]
        public void Read_PropertyNameLimit_CountsDecodedUtf16Units(int prefixUnits, bool valid)
        {
            string key = new string('a', prefixUnits) + "\\uD83D\\uDE00";
            AssertLimitOutcome(Read(Envelope("{\"" + key + "\":null}")), valid, "maxPropertyNameUtf16Units");
        }

        [TestCase(1048573, true)]
        [TestCase(1048574, true)]
        [TestCase(1048575, false)]
        public void Read_StringLimit_CountsDecodedUtf16Units(int prefixUnits, bool valid)
        {
            string text = new string('a', prefixUnits) + "\\uD83D\\uDE00";
            AssertLimitOutcome(Read(Envelope("{\"x\":\"" + text + "\"}")), valid, "maxStringUtf16Units");
        }

        private static void AppendArray(StringBuilder output, int count)
        {
            output.Append('[');
            for (int index = 0; index < count; index++)
            {
                if (index != 0)
                {
                    output.Append(',');
                }

                output.Append("null");
            }

            output.Append(']');
        }

        private static string Envelope(string payload, string game = "game-0003", string slot = "slot-0002",
            string save = "1", string numeric = "1", string time = "1")
        {
            return "{\"saveSchema\":" + save + ",\"gameId\":\"" + game + "\",\"slotId\":\"" + slot
                + "\",\"contentRevision\":7,\"numericSchema\":" + numeric + ",\"timeSchema\":" + time + ",\"payload\":" + payload + "}";
        }

        private static ProgressSaveKey Owner()
        {
            return ProgressSaveKey.Create("game-0003", "slot-0002").Value;
        }

        private static FeatureValidationResult<ProgressSaveDocumentReader.ParsedDocument> Read(string text)
        {
            return Read(Encoding.UTF8.GetBytes(text));
        }

        private static FeatureValidationResult<ProgressSaveDocumentReader.ParsedDocument> Read(byte[] bytes)
        {
            return new ProgressSaveDocumentReader().Read(bytes, Owner(), Owner());
        }

        private static void AssertLimitOutcome(FeatureValidationResult<ProgressSaveDocumentReader.ParsedDocument> result, bool valid, string limit)
        {
            if (valid)
            {
                Assert.That(result.IsValid, Is.True);
            }
            else
            {
                AssertBudget(result, limit);
            }
        }

        private static void AssertBudget(FeatureValidationResult<ProgressSaveDocumentReader.ParsedDocument> result, string limit)
        {
            AssertFailure(result, BudgetCode);
            Assert.That(result.Error.Details, Is.EqualTo(limit));
        }

        private static void AssertFailure(FeatureValidationResult<ProgressSaveDocumentReader.ParsedDocument> result, string code, string field = null)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            if (field != null)
            {
                Assert.That(result.Error.Field, Is.EqualTo(field));
            }
        }
    }
}
