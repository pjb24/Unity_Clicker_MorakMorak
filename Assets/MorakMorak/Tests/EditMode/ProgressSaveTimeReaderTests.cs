using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveTimeReaderTests
    {
        [Test]
        public void ReadTime_PartialHeadAndOfflineSpan_PreservesOriginalValuesInQueueOrder()
        {
            var running = Segment("5");
            var offline = Segment("6", "OfflineAccepted");
            offline["offlineSpan"] = Span();
            var fields = Time(running, offline);
            fields["headConsumed"] = Ratio("1", "7");
            fields["simulation"] = Ratio("5", "3");
            var result = new ProgressSaveTimeReader().ReadTime(fields);

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.LastCompletedReceipt, Is.EqualTo(4));
            Assert.That(result.Value.ActivePlay, Is.EqualTo(ExactValue.One));
            Assert.That(result.Value.Simulation, Is.EqualTo(ExactValue.Create(5, 3)));
            Assert.That(result.Value.HeadConsumed, Is.EqualTo(ExactValue.Create(1, 7)));
            Assert.That(result.Value.Pending[0].Receipt, Is.EqualTo(5));
            Assert.That(result.Value.Pending[0].Duration, Is.EqualTo(ExactValue.Create(2, 3)));
            Assert.That(result.Value.Pending[0].OfflineSpan, Is.Null);
            Assert.That(result.Value.Pending[0].Context.Revision, Is.EqualTo(2));
            Assert.That(result.Value.Pending[0].Context.DefinitionIdentity, Is.EqualTo(new string('a', 64)));
            Assert.That(result.Value.Pending[1].Receipt, Is.EqualTo(6));
            Assert.That(result.Value.Pending[1].Route, Is.EqualTo(ProgressSaveTime.PendingRoute.OfflineAccepted));
            Assert.That(result.Value.Pending[1].OfflineSpan.IntervalOrdinal, Is.EqualTo(9));
            Assert.That(result.Value.Pending[1].OfflineSpan.From, Is.EqualTo(ExactValue.Create(1, 3)));
            Assert.That(result.Value.Pending[1].OfflineSpan.To, Is.EqualTo(ExactValue.One));
        }

        [Test]
        public void ReadTime_InputCollectionsChanged_DetachesQueueContextAndTargets()
        {
            var segment = Segment("5");
            var targets = new object[] { "automation-0002", "automation-0001" };
            segment["productionIds"] = targets;
            var queue = new object[] { segment };
            var fields = Time(queue);
            var result = new ProgressSaveTimeReader().ReadTime(fields);

            Assert.That(result.IsValid, Is.True);
            queue[0] = null;
            targets[0] = "automation-0003";
            ((Dictionary<string, object>)segment["context"])["revision"] = "9";
            fields.Clear();

            Assert.That(result.Value.Pending.Count, Is.EqualTo(1));
            Assert.That(result.Value.Pending[0].Receipt, Is.EqualTo(5));
            Assert.That(result.Value.Pending[0].Context.Revision, Is.EqualTo(2));
            Assert.That(result.Value.Pending[0].ProductionIds, Is.EqualTo(new[] { "automation-0002", "automation-0001" }));
        }

        [TestCase("6", "7", 0)]
        [TestCase("5", "5", 1)]
        [TestCase("5", "7", 1)]
        [TestCase("5", "4", 1)]
        public void ReadTime_NonconsecutiveReceipts_RejectsWithoutSorting(string first, string second, int index)
        {
            AssertFailure(new ProgressSaveTimeReader().ReadTime(Time(Segment(first), Segment(second))), "InvalidTimeSequence",
                "#/payload/time/pending/" + index + "/receipt");
        }

        [Test]
        public void ReadTime_LastReceiptAtMaximum_AcceptsEmptyQueueAndRejectsWrap()
        {
            var reader = new ProgressSaveTimeReader();
            var fields = Time();
            fields["lastCompletedReceipt"] = "9223372036854775807";
            Assert.That(reader.ReadTime(fields).Value.LastCompletedReceipt, Is.EqualTo(long.MaxValue));
            fields["pending"] = new object[] { Segment("1") };
            AssertFailure(reader.ReadTime(fields), "InvalidTimeSequence", "#/payload/time/pending/0/receipt");
        }

        [TestCase(false, "1", "7")]
        [TestCase(true, "2", "3")]
        [TestCase(true, "3", "4")]
        public void ReadTime_InvalidHeadConsumed_RejectsWithoutTruncating(bool hasPending, string numerator, string denominator)
        {
            var fields = hasPending ? Time(Segment("5")) : Time();
            fields["headConsumed"] = Ratio(numerator, denominator);
            AssertFailure(new ProgressSaveTimeReader().ReadTime(fields), "InvalidProgress", "#/payload/time/headConsumed");
        }

        [Test]
        public void ReadTime_FullQueue_ReadsAcrossNumericBatchBoundaries()
        {
            var queue = new object[4096];
            for (int index = 0; index < queue.Length; index++)
            {
                queue[index] = Segment((5 + index).ToString(CultureInfo.InvariantCulture));
            }

            var reader = new ProgressSaveTimeReader();
            var result = reader.ReadTime(Time(queue));
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Pending.Count, Is.EqualTo(4096));
            Assert.That(result.Value.Pending[4095].Receipt, Is.EqualTo(4100));
            AssertFailure(reader.ReadTime(Time(new object[4097])), "PendingTimeCapacityExceeded", "#/payload/time/pending");
        }

        [TestCase("Running", false, true)]
        [TestCase("GameplayPause", false, true)]
        [TestCase("Suspended", false, true)]
        [TestCase("Running", true, false)]
        [TestCase("OfflineAccepted", false, false)]
        [TestCase("OfflineAccepted", true, true)]
        public void ReadTime_RouteAndSpan_RequireMatchingPresence(string route, bool hasSpan, bool valid)
        {
            var segment = Segment("5", route);
            if (hasSpan)
            {
                segment["offlineSpan"] = Span();
            }

            var result = new ProgressSaveTimeReader().ReadTime(Time(segment));
            if (valid)
            {
                Assert.That(result.IsValid, Is.True);
            }
            else
            {
                AssertFailure(result, "InvalidTimeSequence", "#/payload/time/pending/0/offlineSpan");
            }
        }

        [TestCase("1", "2")]
        [TestCase("1", "3")]
        [TestCase("1", "7")]
        public void ReadTime_OfflineSpanWidthDoesNotMatch_Rejects(string numerator, string denominator)
        {
            var offline = Segment("5", "OfflineAccepted");
            var span = Span();
            span["to"] = Ratio(numerator, denominator);
            offline["offlineSpan"] = span;
            AssertFailure(new ProgressSaveTimeReader().ReadTime(Time(offline)), "InvalidTimeSequence", "#/payload/time/pending/0/offlineSpan");
        }

        [Test]
        public void ReadTime_NullableSpanMissing_RejectsAndRequiresExplicitNull()
        {
            var segment = Segment("5");
            segment.Remove("offlineSpan");
            AssertFailure(new ProgressSaveTimeReader().ReadTime(Time(segment)), "MissingField", "#/payload/time/pending/0/offlineSpan");
        }

        [TestCase("receipt", "05", "InvalidTimeSequence")]
        [TestCase("receipt", 5, "InvalidTimeSequence")]
        [TestCase("receipt", "9223372036854775808", "InvalidTimeSequence")]
        [TestCase("route", "running", "InvalidTimeRoute")]
        [TestCase("route", 0, "InvalidTimeRoute")]
        public void ReadTime_InvalidSegmentValue_PointsToField(string field, object value, string code)
        {
            var segment = Segment("5");
            segment[field] = value;
            AssertFailure(new ProgressSaveTimeReader().ReadTime(Time(segment)), code, "#/payload/time/pending/0/" + field);
        }

        [Test]
        public void ReadTime_InvalidDurationOrDuplicateTargets_RejectsWithoutCoercion()
        {
            var reader = new ProgressSaveTimeReader();
            var segment = Segment("5");
            segment["duration"] = Ratio("0", "1");
            AssertFailure(reader.ReadTime(Time(segment)), "NonCanonical", "#/payload/time/pending/0/duration/numerator");
            segment["duration"] = Ratio("2", "3");
            segment["productionIds"] = new object[] { "automation-0001", "automation-0001" };
            AssertFailure(reader.ReadTime(Time(segment)), "DuplicateGameplayContent", "#/payload/time/pending/0/productionIds/1");
        }

        [TestCase("0", 0L)]
        [TestCase("3155378975999999999", 3155378975999999999L)]
        public void ReadObservation_MeasuredBoundary_PreservesValidExtremeUtcTicks(string wireTicks, long expected)
        {
            var result = new ProgressSaveTimeReader().ReadObservation(Observation("Measured", wireTicks, null));
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.UtcStatus, Is.EqualTo(ProgressSaveObservation.Measurement.Measured));
            Assert.That(result.Value.UtcTicks, Is.EqualTo(expected));
            Assert.That(result.Value.Diagnostic, Is.Null);
        }

        [Test]
        public void ReadObservation_UnmeasuredBoundary_PreservesNullAndOriginalDiagnostic()
        {
            var result = new ProgressSaveTimeReader().ReadObservation(Observation("Unmeasured", null, "Clock unavailable"));
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.Revision, Is.EqualTo(7));
            Assert.That(result.Value.UtcStatus, Is.EqualTo(ProgressSaveObservation.Measurement.Unmeasured));
            Assert.That(result.Value.UtcTicks, Is.Null);
            Assert.That(result.Value.Diagnostic, Is.EqualTo("Clock unavailable"));
        }

        [TestCase("Measured", null, null, "utcTicks", "InvalidSaveProvenance")]
        [TestCase("Measured", "0", "unexpected", "diagnostic", "InvalidSaveProvenance")]
        [TestCase("Unmeasured", "0", "unavailable", "utcTicks", "InvalidSaveProvenance")]
        [TestCase("Unmeasured", null, null, "diagnostic", "InvalidSaveProvenance")]
        [TestCase("Unmeasured", null, " ", "diagnostic", "InvalidSaveProvenance")]
        [TestCase("Measured", "3155378976000000000", null, "utcTicks", "InvalidCount")]
        [TestCase("Measured", "2026-12-14", null, "utcTicks", "InvalidCount")]
        public void ReadObservation_InvalidStatusPairOrTicks_Rejects(string status, object ticks, string diagnostic, string field, string code)
        {
            AssertFailure(new ProgressSaveTimeReader().ReadObservation(Observation(status, ticks, diagnostic)), code, "#/payload/observation/" + field);
        }

        [TestCase("utcTicks")]
        [TestCase("diagnostic")]
        public void ReadObservation_NullableFieldMissing_Rejects(string field)
        {
            var observation = Observation("Measured", "0", null);
            observation.Remove(field);
            AssertFailure(new ProgressSaveTimeReader().ReadObservation(observation), "MissingField", "#/payload/observation/" + field);
        }

        [Test]
        public void ReadLifecycle_UnmeasuredSuspendAndExcludedZero_PreservesNullAndZeroSeparately()
        {
            var fields = Lifecycle();
            var reader = new ProgressSaveTimeReader();
            var missing = reader.ReadLifecycle(fields).Value;
            fields["excludedWallDuration"] = Ratio("0", "1");
            var measuredZero = reader.ReadLifecycle(fields).Value;

            Assert.That(missing.Paused, Is.True);
            Assert.That(missing.Suspended, Is.True);
            Assert.That(missing.Closed, Is.False);
            Assert.That(missing.TimeFaulted, Is.True);
            Assert.That(missing.WallStartUtcTicks, Is.Null);
            Assert.That(missing.BoundaryDiagnostic, Is.EqualTo("Clock unavailable"));
            Assert.That(missing.ExcludedWallDuration, Is.Null);
            Assert.That(measuredZero.ExcludedWallDuration, Is.EqualTo(ExactValue.Zero));
        }

        [TestCase("wallStartUtcTicks")]
        [TestCase("boundaryDiagnostic")]
        [TestCase("excludedWallDuration")]
        public void ReadLifecycle_NullableFieldMissing_Rejects(string field)
        {
            var lifecycle = Lifecycle();
            lifecycle.Remove(field);
            AssertFailure(new ProgressSaveTimeReader().ReadLifecycle(lifecycle), "MissingField", "#/payload/lifecycle/" + field);
        }

        [Test]
        public void ReadLifecycle_WallStartWithoutSuspend_Rejects()
        {
            var lifecycle = Lifecycle();
            lifecycle["suspended"] = false;
            lifecycle["wallStartUtcTicks"] = "0";
            AssertFailure(new ProgressSaveTimeReader().ReadLifecycle(lifecycle), "InvalidSaveProvenance", "#/payload/lifecycle/wallStartUtcTicks");
        }

        [Test]
        public void ReadCapture_IndependentRevisions_PreservesEachAndRequiresItsField()
        {
            var reader = new ProgressSaveTimeReader();
            var fields = new Dictionary<string, object> { ["gameplayRevision"] = "0", ["observationRevision"] = "9223372036854775807" };
            var result = reader.ReadCapture(fields);
            fields.Remove("observationRevision");
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.GameplayRevision, Is.Zero);
            Assert.That(result.Value.ObservationRevision, Is.EqualTo(long.MaxValue));
            AssertFailure(reader.ReadCapture(fields), "MissingField", "#/payload/capture/observationRevision");
        }

        private static Dictionary<string, object> Time(params object[] pending)
        {
            return new Dictionary<string, object>
            {
                ["activePlay"] = Ratio("1", "1"), ["simulation"] = Ratio("1", "1"), ["lastCompletedReceipt"] = "4",
                ["headConsumed"] = Ratio("0", "1"), ["pending"] = pending
            };
        }

        private static Dictionary<string, object> Segment(string receipt, string route = "Running")
        {
            return new Dictionary<string, object>
            {
                ["receipt"] = receipt, ["route"] = route, ["duration"] = Ratio("2", "3"), ["productionIds"] = Array.Empty<object>(),
                ["context"] = new Dictionary<string, object> { ["definitionIdentity"] = new string('a', 64), ["revision"] = "2" },
                ["offlineSpan"] = null
            };
        }

        private static Dictionary<string, object> Span()
        {
            return new Dictionary<string, object> { ["intervalOrdinal"] = "9", ["from"] = Ratio("1", "3"), ["to"] = Ratio("1", "1") };
        }

        private static Dictionary<string, object> Observation(string status, object ticks, string diagnostic)
        {
            return new Dictionary<string, object> { ["revision"] = "7", ["utcStatus"] = status, ["utcTicks"] = ticks, ["diagnostic"] = diagnostic };
        }

        private static Dictionary<string, object> Lifecycle()
        {
            return new Dictionary<string, object>
            {
                ["paused"] = true, ["suspended"] = true, ["closed"] = false, ["timeFaulted"] = true,
                ["wallStartUtcTicks"] = null, ["boundaryDiagnostic"] = "Clock unavailable", ["excludedWallDuration"] = null
            };
        }

        private static Dictionary<string, object> Ratio(string numerator, string denominator)
        {
            return new Dictionary<string, object> { ["numericSchema"] = 1, ["numerator"] = numerator, ["denominator"] = denominator };
        }

        private static void AssertFailure<T>(FeatureValidationResult<T> result, string code, string path) where T : class
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(path));
        }
    }
}
