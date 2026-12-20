using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveDocumentWriterTests
    {
        private const string First = "00000000000000000000000000000001";
        private const string Second = "00000000000000000000000000000002";
        private const string Third = "00000000000000000000000000000003";
        private const string LedgerPath = "#/payload/ledger";
        private const string BudgetCode = "SaveInputBudgetExceeded";
        private const int MaximumBytes = 33554432;
        private const int MaximumStringUnits = 1048576;

        [Test]
        public void Encode_FullFixture_ProducesBomlessStableBytesAndPreservesExactFields()
        {
            var fixture = Fixture();
            var writer = new ProgressSaveDocumentWriter();
            var encoded = writer.Encode(fixture);
            Assert.That(encoded.IsValid, Is.True);
            Assert.That(encoded.Value[0], Is.EqualTo((byte)'{'));

            var decoded = Decode(encoded.Value);
            Assert.That(decoded.Header.Owner.LogicalPath, Is.EqualTo(fixture.Header.Owner.LogicalPath));
            Assert.That(decoded.Payload.Provenance.PolicySourceKey, Is.EqualTo(" fixture:full-progress "));
            Assert.That(decoded.Payload.State.Automations[0].Groups[0].Production, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(decoded.Payload.Facts.TapCount, Is.EqualTo(BigInteger.Zero));
            Assert.That(decoded.Payload.Time.Pending[0].Duration, Is.EqualTo(ExactValue.Create(2, 1)));
            Assert.That(decoded.Payload.Observation.UtcTicks, Is.EqualTo(0));
            Assert.That(decoded.Payload.Lifecycle.WallStartUtcTicks, Is.Null);
            Assert.That(decoded.Payload.Capture.ObservationRevision, Is.Zero);
            Assert.That(decoded.Payload.Ledger.ParentGenerationId, Is.Null);
            CollectionAssert.AreEqual(encoded.Value, writer.Encode(decoded).Value);
        }

        [Test]
        public void Encode_DetachedProgress_SortsIdCollectionsWithoutChangingQueueOrOriginalLists()
        {
            var fixture = Fixture();
            var original = fixture.Payload;
            var state = new ProgressSaveState(original.State.ResourceId, original.State.Balance,
                new[] { new AutomationState("automation-0002", BigInteger.Zero, BigInteger.Zero, Array.Empty<ProductionGroup>()), original.State.Automations[0] });
            var facts = new ProgressSaveFacts(original.Facts.ResourceId, BigInteger.Pow(10, 4096) - 1, original.Facts.TapAcquired,
                original.Facts.ProductionAcquired, original.Facts.TotalAcquired, original.Facts.PurchaseSpent,
                new[] { new AutomationFacts("automation-0002", BigInteger.Zero, ExactValue.Zero, ExactValue.Zero, BigInteger.Zero), original.Facts.Automations[0] });
            var context = new ProgressSaveTime.PendingContext(original.Provenance.DefinitionIdentity, 0);
            var time = new ProgressSaveTime(ExactValue.Zero, ExactValue.One, 4, ExactValue.Create(1, 7), new[]
            {
                new ProgressSaveTime.PendingSegment(5, ProgressSaveTime.PendingRoute.Running, ExactValue.One,
                    new[] { "automation-0002", "automation-0001" }, context, null),
                new ProgressSaveTime.PendingSegment(6, ProgressSaveTime.PendingRoute.OfflineAccepted, ExactValue.Create(2, 3),
                    new[] { "automation-0001" }, context, new ProgressSaveTime.OfflineSpan(2, ExactValue.Create(1, 3), ExactValue.One))
            });
            var ledger = RichLedger(original.Provenance.DefinitionIdentity);
            var envelope = new ProgressSaveEnvelope(fixture.Header, new ProgressSavePayload(original.Provenance, state, facts, time,
                original.Observation, original.Lifecycle, original.Capture, ledger));
            byte[] bytes = Encode(envelope);
            var decoded = Decode(bytes).Payload;

            Assert.That(decoded.State.Automations.Select(row => row.ContentId), Is.EqualTo(new[] { "automation-0001", "automation-0002" }));
            Assert.That(decoded.Facts.Automations.Select(row => row.ContentId), Is.EqualTo(new[] { "automation-0001", "automation-0002" }));
            Assert.That(decoded.Facts.TapCount, Is.EqualTo(facts.TapCount));
            Assert.That(decoded.Time.Pending.Select(row => row.Receipt), Is.EqualTo(new long[] { 5, 6 }));
            Assert.That(decoded.Time.Pending[0].ProductionIds, Is.EqualTo(new[] { "automation-0001", "automation-0002" }));
            Assert.That(time.Pending[0].ProductionIds[0], Is.EqualTo("automation-0002"));
            Assert.That(decoded.Time.HeadConsumed, Is.EqualTo(ExactValue.Create(1, 7)));
            Assert.That(decoded.Time.Pending[1].OfflineSpan.IntervalOrdinal, Is.EqualTo(2));
            Assert.That(decoded.Ledger.Checkpoint.GenerationAnchor.GenerationId, Is.EqualTo(First));
            Assert.That(decoded.Ledger.Intervals[0].PolicySource.SupportIdentity, Is.EqualTo("\"지원\"\\\n\U0001F600"));
            Assert.That(decoded.Ledger.Intervals[0].Spans[0].ProductionIds[0], Is.EqualTo("automation-0001"));
            Assert.That(decoded.Ledger.Receipts[0].AutomationDeltas[0].ContentId, Is.EqualTo("automation-0001"));
            Assert.That(decoded.Ledger.Receipts[0].AutomationDeltas[0].Produced, Is.EqualTo(ExactValue.Create(2, 3)));
            CollectionAssert.AreEqual(bytes, Encode(Decode(bytes)));
        }

        [Test]
        public void Encode_NullableAndOptionalFields_PreservesRequiredNullAndOmitsAbsentKey()
        {
            string text = FixtureText().Replace(",\n      \"policySourceKey\": \" fixture:full-progress \"", "");
            var envelope = Decode(Encoding.UTF8.GetBytes(text));
            Assert.That(envelope.Payload.Provenance.PolicySourceKey, Is.Null);

            string written = Encoding.UTF8.GetString(Encode(envelope));
            StringAssert.DoesNotContain("\"policySourceKey\"", written);
            StringAssert.Contains("\"wallStartUtcTicks\":null", written);
            StringAssert.Contains("\"parentGenerationId\":null", written);
            StringAssert.Contains("\"offlineSpan\":null", written);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        public void Encode_Utf8ByteLimit_CountsActualMultibyteOutput(int delta)
        {
            const int fullFields = 10;
            var fixture = Fixture();
            byte[] baseline = Encode(WithLedger(fixture, BudgetLedger(fixture, fullFields, "x", "x")));
            int lastBytes = MaximumBytes + delta - baseline.Length - fullFields * (3 * MaximumStringUnits - 1) + 1;
            string full = new string('\u0800', MaximumStringUnits);
            string last = new string('\u0800', lastBytes / 3) + new string('x', lastBytes % 3);
            Assert.That(last.Length, Is.InRange(1, MaximumStringUnits));

            var result = new ProgressSaveDocumentWriter().Encode(WithLedger(fixture, BudgetLedger(fixture, fullFields, full, last)));
            if (delta <= 0)
            {
                Assert.That(result.IsValid, Is.True);
                Assert.That(result.Value.Length, Is.EqualTo(MaximumBytes + delta));
            }
            else
            {
                AssertFailure(result, BudgetCode, "maxUtf8Bytes");
            }
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        public void Encode_StringUnitsLimit_CountsDecodedUnitsBeforeEscaping(int delta)
        {
            var fixture = Fixture();
            string supportId = new string('x', MaximumStringUnits + delta - 2) + "\n\"";
            var result = new ProgressSaveDocumentWriter().Encode(WithLedger(fixture, BudgetLedger(fixture, 0, "x", supportId)));
            if (delta <= 0)
            {
                Assert.That(result.IsValid, Is.True);
                Assert.That(Decode(result.Value).Payload.Ledger.Intervals[0].PolicySource.SupportIdentity, Is.EqualTo(supportId));
            }
            else
            {
                AssertFailure(result, BudgetCode, "maxStringUtf16Units");
            }
        }

        [Test]
        public void Encode_IllFormedUtf16_FailsWithoutReplacementOrPartialBytes()
        {
            var fixture = Fixture();
            var result = new ProgressSaveDocumentWriter().Encode(WithLedger(fixture, BudgetLedger(fixture, 0, "x", "\uD800")));
            AssertFailure(result, "InvalidEncoding");
            Assert.That(result.Error.Field, Is.EqualTo(LedgerPath + "/intervals/0/policySource/supportIdentity"));
        }

        [Test]
        public void Encode_InvalidRequiredValue_ReaderRejectionReturnsNoBytes()
        {
            var fixture = Fixture();
            var original = fixture.Payload;
            var invalid = new ProgressSaveState(original.State.ResourceId, null, original.State.Automations);
            var envelope = new ProgressSaveEnvelope(fixture.Header, new ProgressSavePayload(original.Provenance, invalid, original.Facts,
                original.Time, original.Observation, original.Lifecycle, original.Capture, original.Ledger));
            var result = new ProgressSaveDocumentWriter().Encode(envelope);

            AssertFailure(result, "InvalidShape");
            Assert.That(result.Error.Field, Is.EqualTo("#/payload/state/balance"));
        }

        [Test]
        public void Encode_DescendingIntervals_RejectsInsteadOfResequencingHistory()
        {
            var fixture = Fixture();
            var ledger = BudgetLedger(fixture, 1, "x", "x");
            var reversed = new ProgressSaveLedger(ledger.LineageId, ledger.GenerationId, ledger.GenerationSequence, ledger.ParentGenerationId,
                ledger.NextIntervalOrdinal, ledger.Checkpoint, ledger.PriorGenerations, ledger.Intervals.Reverse(), ledger.Receipts);
            var result = new ProgressSaveDocumentWriter().Encode(WithLedger(fixture, reversed));
            AssertFailure(result, "OutOfOrder");
            Assert.That(result.Error.Field, Is.EqualTo(LedgerPath + "/intervals/1"));
        }

        private static ProgressSaveLedger RichLedger(string definition)
        {
            var anchor = new ProgressSaveLedger.GenerationLink(First, 1, null);
            var prior = new ProgressSaveLedger.GenerationLink(Second, 2, First);
            var deltas = new[]
            {
                new ProgressSaveLedger.ProductionDelta("automation-0002", BigInteger.Zero, ExactValue.Zero),
                new ProgressSaveLedger.ProductionDelta("automation-0001", BigInteger.One, ExactValue.Create(2, 3))
            };
            var checkpoint = new ProgressSaveLedger.HistoryCheckpoint(1, ExactValue.One, deltas, anchor);
            var source = new ProgressSaveLedger.PolicySource(definition, "\"지원\"\\\n\U0001F600", 1, Convert.ToBase64String(new byte[32]));
            var start = new ProgressSaveLedger.Boundary(Id(8), Second, 0, ProgressSaveLedger.BoundaryRole.Suspend,
                ProgressSaveObservation.Measurement.Measured, 0, null, false);
            var end = new ProgressSaveLedger.Boundary(Id(9), Third, 1, ProgressSaveLedger.BoundaryRole.Resume,
                ProgressSaveObservation.Measurement.Measured, 10000000, null, false);
            var span = new ProgressSaveLedger.DispositionSpan(ExactValue.Zero, ExactValue.One, ProgressSaveLedger.DispositionKind.Approved,
                null, new[] { "automation-0002", "automation-0001" });
            var interval = new ProgressSaveLedger.Interval(2, start, end, null, ExactValue.One, source, new[] { span }, ExactValue.Create(1, 3));
            var receipt = new ProgressSaveLedger.SettlementReceipt(new ProgressSaveTime.OfflineSpan(2, ExactValue.Zero, ExactValue.Create(1, 3)),
                Third, 1, deltas);
            return new ProgressSaveLedger(Id(7), Third, 3, Second, 3, checkpoint, new[] { prior }, new[] { interval }, new[] { receipt });
        }

        private static ProgressSaveLedger BudgetLedger(ProgressSaveEnvelope fixture, int fullFields, string full, string last)
        {
            var original = fixture.Payload.Ledger;
            var intervals = new List<ProgressSaveLedger.Interval>();
            for (int index = 0; index <= fullFields; index++)
            {
                var start = new ProgressSaveLedger.Boundary(Id(index + 10), original.GenerationId, 0, ProgressSaveLedger.BoundaryRole.Suspend,
                    ProgressSaveObservation.Measurement.Measured, 0, null, false);
                var source = new ProgressSaveLedger.PolicySource(fixture.Payload.Provenance.DefinitionIdentity, index == fullFields ? last : full,
                    1, Convert.ToBase64String(new byte[32]));
                intervals.Add(new ProgressSaveLedger.Interval(index + 1L, start, null, null, null, source,
                    Array.Empty<ProgressSaveLedger.DispositionSpan>(), ExactValue.Zero));
            }

            return new ProgressSaveLedger(original.LineageId, original.GenerationId, original.GenerationSequence, original.ParentGenerationId,
                intervals.Count + 1L, original.Checkpoint, original.PriorGenerations, intervals, original.Receipts);
        }

        private static string Id(int value)
        {
            return value.ToString("x32", CultureInfo.InvariantCulture);
        }

        private static ProgressSaveEnvelope WithLedger(ProgressSaveEnvelope fixture, ProgressSaveLedger ledger)
        {
            var original = fixture.Payload;
            return new ProgressSaveEnvelope(fixture.Header, new ProgressSavePayload(original.Provenance, original.State, original.Facts,
                original.Time, original.Observation, original.Lifecycle, original.Capture, ledger));
        }

        private static ProgressSaveEnvelope Fixture()
        {
            return Decode(Encoding.UTF8.GetBytes(FixtureText()));
        }

        private static string FixtureText()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            return File.ReadAllText(Path.Combine(project, "Tools", "Validation", "Fixtures", "FullProgressSaveV1.json"), new UTF8Encoding(false, true))
                .Replace("\r\n", "\n");
        }

        private static ProgressSaveEnvelope Decode(byte[] bytes)
        {
            ProgressSaveKey owner = ProgressSaveKey.Create("game-0003", "slot-0001").Value;
            var result = new ProgressSaveDocumentReader().ReadEnvelope(bytes, owner, owner);
            Assert.That(result.IsValid, Is.True, result.Error == null ? null : result.Error.Code + " " + result.Error.Field);
            return result.Value;
        }

        private static byte[] Encode(ProgressSaveEnvelope envelope)
        {
            var result = new ProgressSaveDocumentWriter().Encode(envelope);
            Assert.That(result.IsValid, Is.True, result.Error == null ? null : result.Error.Code + " " + result.Error.Field);
            return result.Value;
        }

        private static void AssertFailure(FeatureValidationResult<byte[]> result, string code, string limit = null)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            if (limit != null)
            {
                Assert.That(result.Error.Details, Is.EqualTo(limit));
            }
        }
    }
}
