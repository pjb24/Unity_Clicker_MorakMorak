using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class TimePolicyTests
    {
        [TestCaseSource(typeof(PolicyCases), nameof(PolicyCases.Time))]
        public void TimePolicy_FixedCase_MatchesValueOrError(Dictionary<string, object> document)
        {
            PolicyCases.AssertCase(document, () => Evaluate(document));
        }

        private static TimePolicy.ClockSample Sample(object value)
        {
            Dictionary<string, object> sample = PolicyCases.Object(value);
            return new TimePolicy.ClockSample(PolicyCases.Text(sample, "epoch"), TimePolicy.ReadCounter(PolicyCases.Text(sample, "counter")), TimePolicy.ReadCounter(PolicyCases.Text(sample, "frequency")));
        }

        private static string Evaluate(Dictionary<string, object> document)
        {
            NumericPolicy numbers = new NumericPolicy(new NumericBudget());
            TimePolicy time = new TimePolicy(numbers);
            switch (PolicyCases.Text(document, "op"))
            {
                case "Monotonic":
                    return time.MonotonicDelta(Sample(document["previous"]), Sample(document["current"])).ToString();
                case "UtcGap":
                    TimePolicy.GapResult gap = time.UtcGap(TimePolicy.ReadUtcTicks(PolicyCases.Text(document, "previous")), TimePolicy.ReadUtcTicks(PolicyCases.Text(document, "current")));
                    return gap.Diagnostic + ":" + gap.Duration;
                case "UtcText":
                    return TimePolicy.ParseUtcText(PolicyCases.Text(document, "text")).ToString(CultureInfo.InvariantCulture);
                case "Cycle":
                    ExactValue period = time.ReadDuration(PolicyCases.Text(document, "period"), "InvalidPeriod");
                    ExactValue previous = PolicyCases.Get(document, "previousPeriod") == null ? null : time.ReadDuration(PolicyCases.Text(document, "previousPeriod"), "InvalidPeriod");
                    TimePolicy.CycleResult cycle = time.AdvanceCycle(period, time.ReadDuration(PolicyCases.Text(document, "progress"), "InvalidProgress"), time.ReadDuration(PolicyCases.Text(document, "elapsed")), previous);
                    return cycle.Completed.ToString(CultureInfo.InvariantCulture) + "|" + cycle.Progress;
                case "SplitCycle":
                    ExactValue splitPeriod = time.ReadDuration(PolicyCases.Text(document, "period"), "InvalidPeriod");
                    ExactValue progress = time.ReadDuration(PolicyCases.Text(document, "progress"), "InvalidProgress");
                    BigInteger count = BigInteger.Zero;
                    time.AdvanceCycle(splitPeriod, progress, ExactValue.Zero);
                    foreach (object part in (object[])document["parts"])
                    {
                        TimePolicy.CycleResult current = time.AdvanceCycle(splitPeriod, progress, time.ReadDuration((string)part));
                        count += current.Completed;
                        ExactValue.Create(count, 1);
                        progress = current.Progress;
                    }

                    return count.ToString(CultureInfo.InvariantCulture) + "|" + progress;
                case "Timer":
                    TimePolicy.TimerResult timer = time.Timer(time.ReadDuration(PolicyCases.Text(document, "start")), time.ReadDuration(PolicyCases.Text(document, "duration")), time.ReadDuration(PolicyCases.Text(document, "now")));
                    return timer.Status + "|" + timer.Remaining;
                case "Allocation":
                    string route = PolicyCases.Text(document, "route");
                    ExactValue delta = route == "Running" || route == "GameplayPause" ? time.ReadDuration(PolicyCases.Text(document, "delta")) : null;
                    ExactValue raw = route == "OfflineAccepted" ? time.ReadDuration(PolicyCases.Text(document, "raw")) : null;
                    ExactValue approved = route == "OfflineAccepted" ? time.ReadDuration(PolicyCases.Text(document, "approved")) : null;
                    TimePolicy.AllocationResult allocation = time.Allocate(route, delta, raw, approved);
                    return allocation.ActivePlay + "|" + allocation.Simulation;
                case "Lifecycle":
                    TimePolicy.LifecycleResult lifecycle = TimePolicy.Lifecycle(PolicyCases.Text(document, "state"), PolicyCases.Text(document, "event"));
                    return lifecycle.State + "|" + lifecycle.Action;
                case "Ledger":
                    long sequence = TimePolicy.ReadSequence(PolicyCases.Text(document, "sequence"));
                    long lastSequence = TimePolicy.ReadSequence(PolicyCases.Text(document, "lastSequence"));
                    long take = TimePolicy.ReadSequence(PolicyCases.Text(document, "take"));
                    ExactValue committed = time.ReadDuration(PolicyCases.Text(document, "committed"));
                    List<ExactValue> pending = new List<ExactValue>();
                    foreach (object part in (object[])document["pending"])
                    {
                        pending.Add(time.ReadDuration((string)part));
                    }

                    PendingTimeState state = new PendingTimeState(committed, pending, lastSequence);
                    PendingTimeState.ApplyResult applied = state.Apply(sequence, take, (bool)document["success"], numbers);
                    Assert.That(state.Committed, Is.SameAs(committed));
                    Assert.That(state.Pending.Count, Is.EqualTo(pending.Count));
                    return applied.Candidate.Committed + "|" + applied.Candidate.PendingTotal(numbers) + "|" + applied.Candidate.Pending.Count + "|" + applied.Status;
                case "Capture":
                    ClockCaptureState captured = new ClockCaptureState(Sample(document["previous"]), time.ReadDuration(PolicyCases.Text(document, "pending")));
                    foreach (object sample in (object[])document["samples"])
                    {
                        captured = captured.Observe(Sample(sample), time, numbers);
                    }

                    return captured.Pending + "|" + captured.Anchor.Counter.ToString(CultureInfo.InvariantCulture);
                case "Order":
                    List<TimePolicy.TimedEvent> events = new List<TimePolicy.TimedEvent>();
                    foreach (object value in (object[])document["events"])
                    {
                        Dictionary<string, object> input = PolicyCases.Object(value);
                        events.Add(new TimePolicy.TimedEvent(time.ReadDuration(PolicyCases.Text(input, "time")), PolicyCases.Text(input, "kind"), TimePolicy.ReadSequence(PolicyCases.Text(input, "sequence")), PolicyCases.Text(input, "id")));
                    }

                    List<string> ids = new List<string>();
                    foreach (TimePolicy.TimedEvent value in time.OrderEvents(events))
                    {
                        ids.Add(value.Id);
                    }

                    return string.Join(",", ids);
                default:
                    throw new InvalidOperationException("Unknown time test operation");
            }
        }
    }
}
