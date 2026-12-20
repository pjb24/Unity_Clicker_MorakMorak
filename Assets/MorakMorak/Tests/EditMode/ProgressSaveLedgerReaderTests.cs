using System;
using System.Collections.Generic;
using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveLedgerReaderTests
    {
        private const string Genesis = "00000000000000000000000000000001";
        private const string Current = "00000000000000000000000000000002";
        private const string Lineage = "00000000000000000000000000000003";
        private const string StartId = "00000000000000000000000000000004";
        private const string EndId = "00000000000000000000000000000005";
        private const string LedgerPath = "#/payload/ledger";

        [Test]
        public void Read_FirstGenerationAndOpenInterval_PreservesRequiredNulls()
        {
            var fields = GenesisLedger();
            fields["intervals"] = new object[] { Interval(open: true) };
            var result = new ProgressSaveLedgerReader().Read(fields);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.LineageId, Is.EqualTo(Lineage));
            Assert.That(result.Value.GenerationSequence, Is.EqualTo(1));
            Assert.That(result.Value.ParentGenerationId, Is.Null);
            Assert.That(result.Value.Checkpoint.GenerationAnchor, Is.Null);
            Assert.That(result.Value.Intervals[0].End, Is.Null);
            Assert.That(result.Value.Intervals[0].RawDuration, Is.Null);
            Assert.That(result.Value.Intervals[0].PolicySource, Is.Null);
            Assert.That(result.Value.Intervals[0].Consumed, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void Read_ClosedIntervalAndReceipt_PreservesOriginalOffsetsAndDetachesCollections()
        {
            var fields = GenesisLedger();
            fields["generationId"] = Current;
            fields["generationSequence"] = "2";
            fields["parentGenerationId"] = Genesis;
            var prior = new object[] { Generation() };
            var interval = Interval(open: false);
            var intervals = new object[] { interval };
            var spans = (object[])interval["spans"];
            var targets = (object[])((Dictionary<string, object>)spans[0])["productionIds"];
            var delta = Delta();
            var deltas = new object[] { delta };
            var receipts = new object[] { Receipt(deltas) };
            var totals = new object[] { Delta() };
            var checkpoint = (Dictionary<string, object>)fields["checkpoint"];
            checkpoint["automationTotals"] = totals;
            fields["priorGenerations"] = prior;
            fields["intervals"] = intervals;
            fields["receipts"] = receipts;

            var result = new ProgressSaveLedgerReader().Read(fields);
            Assert.That(result.IsValid, Is.True);
            prior[0] = null;
            intervals[0] = null;
            spans[0] = null;
            targets[0] = "automation-0002";
            delta["completedUnitCycles"] = "12";
            deltas[0] = null;
            receipts[0] = null;
            totals[0] = null;

            var read = result.Value;
            Assert.That(read.ParentGenerationId, Is.EqualTo(Genesis));
            Assert.That(read.PriorGenerations[0].GenerationId, Is.EqualTo(Genesis));
            Assert.That(read.Intervals[0].Start.UtcTicks, Is.EqualTo(0));
            Assert.That(read.Intervals[0].End.UtcTicks, Is.EqualTo(10000000));
            Assert.That(read.Intervals[0].Spans[0].RawTo, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(read.Intervals[0].Spans[0].ProductionIds[0], Is.EqualTo("automation-0001"));
            Assert.That(read.Intervals[0].Spans[1].Reason, Is.EqualTo("CapExceeded"));
            Assert.That(read.Intervals[0].Consumed, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(read.Receipts[0].Span.To, Is.EqualTo(ExactValue.Create(1, 2)));
            Assert.That(read.Receipts[0].GenerationId, Is.EqualTo(Current));
            Assert.That(read.Receipts[0].AutomationDeltas[0].CompletedUnitCycles, Is.EqualTo(BigInteger.One));
            Assert.That(read.Receipts[0].AutomationDeltas[0].Produced, Is.EqualTo(ExactValue.Create(2, 3)));
            Assert.That(read.Checkpoint.AutomationTotals[0].Produced, Is.EqualTo(ExactValue.Create(2, 3)));
        }

        [TestCase("lineageId")]
        [TestCase("generationId")]
        [TestCase("generationSequence")]
        [TestCase("parentGenerationId")]
        [TestCase("nextIntervalOrdinal")]
        [TestCase("checkpoint")]
        [TestCase("priorGenerations")]
        [TestCase("intervals")]
        [TestCase("receipts")]
        public void Read_MissingLedgerField_RejectsIncludingNullableParent(string name)
        {
            var fields = GenesisLedger();
            fields.Remove(name);
            AssertFailure(fields, "MissingField", LedgerPath + "/" + name);
        }

        [TestCase("1", Current)]
        [TestCase("2", null)]
        public void Read_GenerationParentDoesNotMatchSequence_Rejects(string sequence, string parent)
        {
            var fields = GenesisLedger();
            fields["generationSequence"] = sequence;
            fields["parentGenerationId"] = parent;
            AssertFailure(fields, "InconsistentSaveHistory", LedgerPath + "/parentGenerationId");
        }

        [TestCase("end")]
        [TestCase("diagnostic")]
        [TestCase("rawDuration")]
        [TestCase("policySource")]
        public void Read_OpenIntervalMissingNullableField_Rejects(string name)
        {
            var fields = GenesisLedger();
            var interval = Interval(open: true);
            interval.Remove(name);
            fields["intervals"] = new object[] { interval };
            AssertFailure(fields, "MissingField", LedgerPath + "/intervals/0/" + name);
        }

        [Test]
        public void Read_OpenIntervalWithRawDuration_RejectsWithoutTreatingZeroAsNull()
        {
            var fields = GenesisLedger();
            var interval = Interval(open: true);
            interval["rawDuration"] = Ratio("0", "1");
            fields["intervals"] = new object[] { interval };
            AssertFailure(fields, "InvalidOfflineAllocation", LedgerPath + "/intervals/0/rawDuration");
        }

        [Test]
        public void Read_MeasuredClosedIntervalRequiresDuration_ButRetainsMeasuredZero()
        {
            var fields = GenesisLedger();
            var interval = Interval(open: false);
            interval["spans"] = Array.Empty<object>();
            interval["consumed"] = Ratio("0", "1");
            interval["rawDuration"] = null;
            fields["intervals"] = new object[] { interval };
            AssertFailure(fields, "InvalidOfflineAllocation", LedgerPath + "/intervals/0/rawDuration");

            ((Dictionary<string, object>)interval["end"])["utcTicks"] = "0";
            interval["rawDuration"] = Ratio("0", "1");
            var result = new ProgressSaveLedgerReader().Read(fields);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Intervals[0].RawDuration, Is.EqualTo(ExactValue.Zero));
        }

        [Test]
        public void Read_CheckpointMissingNullableAnchor_Rejects()
        {
            var fields = GenesisLedger();
            ((Dictionary<string, object>)fields["checkpoint"]).Remove("generationAnchor");
            AssertFailure(fields, "MissingField", LedgerPath + "/checkpoint/generationAnchor");
        }

        [TestCase("priorGenerations", 257)]
        [TestCase("intervals", 257)]
        [TestCase("receipts", 1025)]
        public void Read_DetailAboveRetentionLimit_RejectsBeforeReadingRows(string field, int count)
        {
            var fields = GenesisLedger();
            fields[field] = new object[count];
            AssertFailure(fields, "SaveHistoryBudgetExceeded", LedgerPath + "/" + field);
        }

        [Test]
        public void Read_DuplicateHistoryKeys_RejectsWithoutCollapsingRows()
        {
            var fields = GenesisLedger();
            fields["priorGenerations"] = new object[] { Generation(), Generation() };
            AssertFailure(fields, "InconsistentSaveHistory", LedgerPath + "/priorGenerations/1/generationId");
            fields["priorGenerations"] = Array.Empty<object>();
            fields["intervals"] = new object[] { Interval(open: true), Interval(open: true) };
            AssertFailure(fields, "InconsistentSaveHistory", LedgerPath + "/intervals/1/ordinal");
        }

        [Test]
        public void Read_DispositionWithoutSourceOrReason_RejectsLocallyInvalidSpan()
        {
            var fields = GenesisLedger();
            var interval = Interval(open: false);
            fields["intervals"] = new object[] { interval };
            var source = interval["policySource"];
            interval["policySource"] = null;
            AssertFailure(fields, "InvalidOfflineAllocation", LedgerPath + "/intervals/0/spans/0");
            interval["policySource"] = source;
            ((Dictionary<string, object>)((object[])interval["spans"])[1])["reason"] = null;
            AssertFailure(fields, "InvalidOfflineAllocation", LedgerPath + "/intervals/0/spans/1");
        }

        [Test]
        public void ConstructEnvelope_CompletePayload_PreservesOwnerAndDetachedParts()
        {
            object[] areas = PayloadAreas();
            var payload = ConstructPayload(areas);
            var envelope = new ProgressSaveEnvelope(Header(), payload);

            Assert.That(envelope.Header.Owner.GameId, Is.EqualTo("game-0003"));
            Assert.That(envelope.Header.Owner.SlotId, Is.EqualTo("slot-0002"));
            Assert.That(envelope.Payload, Is.SameAs(payload));
            Assert.That(envelope.Payload.Ledger.LineageId, Is.EqualTo(Lineage));
        }

        [TestCase(0, "provenance")]
        [TestCase(1, "state")]
        [TestCase(2, "facts")]
        [TestCase(3, "time")]
        [TestCase(4, "observation")]
        [TestCase(5, "lifecycle")]
        [TestCase(6, "capture")]
        [TestCase(7, "ledger")]
        public void ConstructPayload_MissingArea_Rejects(int index, string name)
        {
            object[] areas = PayloadAreas();
            areas[index] = null;
            Assert.That(Assert.Throws<ArgumentNullException>(() => ConstructPayload(areas)).ParamName, Is.EqualTo(name));
        }

        [Test]
        public void ConstructEnvelope_MissingHeaderOrPayload_Rejects()
        {
            Assert.That(Assert.Throws<ArgumentNullException>(() => new ProgressSaveEnvelope(null, ConstructPayload(PayloadAreas()))).ParamName,
                Is.EqualTo("header"));
            Assert.That(Assert.Throws<ArgumentNullException>(() => new ProgressSaveEnvelope(Header(), null)).ParamName, Is.EqualTo("payload"));
        }

        private static Dictionary<string, object> GenesisLedger()
        {
            return new Dictionary<string, object>
            {
                ["lineageId"] = Lineage, ["generationId"] = Genesis, ["generationSequence"] = "1", ["parentGenerationId"] = null,
                ["nextIntervalOrdinal"] = "2", ["priorGenerations"] = Array.Empty<object>(), ["intervals"] = Array.Empty<object>(),
                ["receipts"] = Array.Empty<object>(), ["checkpoint"] = new Dictionary<string, object>
                {
                    ["retiredThroughIntervalOrdinal"] = "0", ["consumedOfflineSeconds"] = Ratio("0", "1"),
                    ["automationTotals"] = Array.Empty<object>(), ["generationAnchor"] = null
                }
            };
        }

        private static Dictionary<string, object> Generation()
        {
            return new Dictionary<string, object> { ["generationId"] = Genesis, ["sequence"] = "1", ["parentGenerationId"] = null };
        }

        private static Dictionary<string, object> Interval(bool open)
        {
            return new Dictionary<string, object>
            {
                ["ordinal"] = "1", ["start"] = Boundary(StartId, Genesis, "Suspend", "0"),
                ["end"] = open ? null : Boundary(EndId, Current, "Resume", "10000000"), ["diagnostic"] = null,
                ["rawDuration"] = open ? null : Ratio("1", "1"), ["policySource"] = open ? null : PolicySource(),
                ["spans"] = open ? Array.Empty<object>() : new object[]
                {
                    new Dictionary<string, object> { ["rawFrom"] = Ratio("0", "1"), ["rawTo"] = Ratio("1", "2"), ["disposition"] = "Approved", ["reason"] = null, ["productionIds"] = new object[] { "automation-0001" } },
                    new Dictionary<string, object> { ["rawFrom"] = Ratio("1", "2"), ["rawTo"] = Ratio("1", "1"), ["disposition"] = "Excluded", ["reason"] = "CapExceeded", ["productionIds"] = Array.Empty<object>() }
                },
                ["consumed"] = open ? Ratio("0", "1") : Ratio("1", "2")
            };
        }

        private static Dictionary<string, object> Boundary(string id, string generation, string role, string ticks)
        {
            return new Dictionary<string, object>
            {
                ["boundaryId"] = id, ["generationId"] = generation, ["observationRevision"] = "2", ["role"] = role,
                ["utcStatus"] = "Measured", ["utcTicks"] = ticks, ["diagnostic"] = null, ["paused"] = false
            };
        }

        private static Dictionary<string, object> PolicySource()
        {
            return new Dictionary<string, object>
            {
                ["definitionIdentity"] = new string('a', 64), ["supportIdentity"] = "7:Product", ["offlinePolicySchema"] = 1,
                ["offlinePolicyVersion"] = Convert.ToBase64String(new byte[32])
            };
        }

        private static Dictionary<string, object> Receipt(object[] deltas)
        {
            return new Dictionary<string, object>
            {
                ["span"] = new Dictionary<string, object> { ["intervalOrdinal"] = "1", ["from"] = Ratio("0", "1"), ["to"] = Ratio("1", "2") },
                ["generationId"] = Current, ["gameplayRevision"] = "3", ["automationDeltas"] = deltas
            };
        }

        private static Dictionary<string, object> Delta()
        {
            return new Dictionary<string, object> { ["contentId"] = "automation-0001", ["completedUnitCycles"] = "1", ["produced"] = Ratio("2", "3") };
        }

        private static Dictionary<string, object> Ratio(string numerator, string denominator)
        {
            return new Dictionary<string, object> { ["numericSchema"] = 1, ["numerator"] = numerator, ["denominator"] = denominator };
        }

        private static ProgressSaveEnvelopeHeader Header()
        {
            var key = ProgressSaveKey.Create("game-0003", "slot-0002").Value;
            var fields = new Dictionary<string, object>
            {
                ["saveSchema"] = 1, ["gameId"] = key.GameId, ["slotId"] = key.SlotId, ["contentRevision"] = 1,
                ["numericSchema"] = 1, ["timeSchema"] = 1, ["payload"] = new Dictionary<string, object>()
            };
            return ProgressSaveEnvelopeHeader.Read(fields, key).Value;
        }

        private static object[] PayloadAreas()
        {
            var source = new Dictionary<string, object>
            {
                ["definitionSchema"] = 1, ["graphRevision"] = 1, ["supportRevision"] = 2, ["identifierPolicyRevision"] = 3,
                ["registryRevision"] = 1, ["configurationIdentity"] = "config", ["graphIdentity"] = "graph", ["supportIdentity"] = "7:Product",
                ["featurePolicyIdentity"] = "policy", ["isTestSupport"] = false, ["prototypePolicySchema"] = 1, ["prototypePolicyRevision"] = 1,
                ["policySourceVersion"] = Convert.ToBase64String(new byte[32]), ["policyIdentity"] = new string('b', 64),
                ["definitionIdentity"] = new string('a', 64)
            };
            return new object[]
            {
                ProgressSaveProvenance.Read(source).Value,
                new ProgressSaveState("resource-0001", ExactValue.Zero, Array.Empty<AutomationState>()),
                new ProgressSaveFacts("resource-0001", BigInteger.Zero, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero, ExactValue.Zero,
                    Array.Empty<AutomationFacts>()),
                new ProgressSaveTime(ExactValue.Zero, ExactValue.Zero, 0, ExactValue.Zero, Array.Empty<ProgressSaveTime.PendingSegment>()),
                new ProgressSaveObservation(0, ProgressSaveObservation.Measurement.Unmeasured, null, "Not measured"),
                new ProgressSaveLifecycle(false, false, false, false, null, null, null),
                new ProgressSaveCapture(0, 0), new ProgressSaveLedgerReader().Read(GenesisLedger()).Value
            };
        }

        private static ProgressSavePayload ConstructPayload(object[] areas)
        {
            return new ProgressSavePayload((ProgressSaveProvenance)areas[0], (ProgressSaveState)areas[1], (ProgressSaveFacts)areas[2],
                (ProgressSaveTime)areas[3], (ProgressSaveObservation)areas[4], (ProgressSaveLifecycle)areas[5],
                (ProgressSaveCapture)areas[6], (ProgressSaveLedger)areas[7]);
        }

        private static void AssertFailure(object value, string code, string path)
        {
            var result = new ProgressSaveLedgerReader().Read(value);
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(path));
        }
    }
}
