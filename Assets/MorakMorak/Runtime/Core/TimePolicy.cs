using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class TimePolicy
    {
        public const int MaximumSegments = 128;
        private readonly NumericPolicy _numbers;
        public TimePolicy(NumericPolicy numbers)
        {
            if (numbers == null)
            {
                throw new ArgumentNullException(nameof(numbers));
            }

            _numbers = numbers;
        }

        public sealed class ClockSample
        {
            public string Epoch
            {
                get;
            }

            public long Counter
            {
                get;
            }

            public long Frequency
            {
                get;
            }

            public ClockSample(string epoch, long counter, long frequency)
            {
                Epoch = epoch;
                Counter = counter;
                Frequency = frequency;
            }
        }

        public sealed class CycleResult
        {
            public BigInteger Completed
            {
                get;
            }

            public ExactValue Progress
            {
                get;
            }

            public CycleResult(BigInteger completed, ExactValue progress)
            {
                Completed = completed;
                Progress = progress;
            }
        }

        public sealed class TimerResult
        {
            public string Status
            {
                get;
            }

            public ExactValue Remaining
            {
                get;
            }

            public TimerResult(string status, ExactValue remaining)
            {
                Status = status;
                Remaining = remaining;
            }
        }

        public sealed class GapResult
        {
            public string Diagnostic
            {
                get;
            }

            public ExactValue Duration
            {
                get;
            }

            public GapResult(string diagnostic, ExactValue duration)
            {
                Diagnostic = diagnostic;
                Duration = duration;
            }
        }

        public sealed class AllocationResult
        {
            public ExactValue ActivePlay
            {
                get;
            }

            public ExactValue Simulation
            {
                get;
            }

            public AllocationResult(ExactValue activePlay, ExactValue simulation)
            {
                ActivePlay = activePlay;
                Simulation = simulation;
            }
        }

        public sealed class LifecycleResult
        {
            public string State
            {
                get;
            }

            public string Action
            {
                get;
            }

            public LifecycleResult(string state, string action)
            {
                State = state;
                Action = action;
            }
        }

        public sealed class TimedEvent
        {
            public ExactValue Time
            {
                get;
            }

            public string Kind
            {
                get;
            }

            public long Sequence
            {
                get;
            }

            public string Id
            {
                get;
            }

            public TimedEvent(ExactValue time, string kind, long sequence, string id)
            {
                Time = time;
                Kind = kind;
                Sequence = sequence;
                Id = id;
            }
        }

        public static long ReadCounter(string text)
        {
            long result;
            if (text == null || text.Length > 20 || !Regex.IsMatch(text, @"\A-?(?:0|[1-9][0-9]*)\z") || !long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result))
            {
                throw new PolicyException("CounterOutOfRange");
            }

            return result;
        }

        public static long ReadSequence(string text)
        {
            long result;
            if (text == null || text.Length > 19 || !Regex.IsMatch(text, @"\A(?:0|[1-9][0-9]*)\z") || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out result))
            {
                throw new PolicyException("InvalidTimeSequence");
            }

            return result;
        }

        public static long ReadUtcTicks(string text)
        {
            long result;
            if (text == null || text.Length > 19 || !Regex.IsMatch(text, @"\A(?:0|[1-9][0-9]*)\z") || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out result) || result > 3155378975999999999L)
            {
                throw new PolicyException("TimestampOutOfRange");
            }

            return result;
        }

        public ExactValue MonotonicDelta(ClockSample previous, ClockSample current)
        {
            if (previous == null || current == null)
            {
                throw new ArgumentNullException("sample");
            }

            if (string.IsNullOrWhiteSpace(previous.Epoch) || previous.Epoch != current.Epoch)
            {
                throw new PolicyException("ClockDomainMismatch");
            }

            if (previous.Frequency <= 0 || current.Frequency <= 0)
            {
                throw new PolicyException("InvalidFrequency");
            }

            if (previous.Frequency != current.Frequency)
            {
                throw new PolicyException("FrequencyChanged");
            }

            if (current.Counter < previous.Counter)
            {
                throw new PolicyException("CounterRegression");
            }

            return ExactValue.Create(new BigInteger(current.Counter) - previous.Counter, previous.Frequency);
        }

        public GapResult UtcGap(long previous, long current)
        {
            if (previous < 0 || current < 0 || previous > 3155378975999999999L || current > 3155378975999999999L)
            {
                throw new PolicyException("TimestampOutOfRange");
            }

            if (current < previous)
            {
                return new GapResult("ClockRollback", ExactValue.Zero);
            }

            return new GapResult("Accepted", ExactValue.Create(new BigInteger(current) - previous, 10000000));
        }

        public static long ParseUtcText(string text)
        {
            if (text == null || !Regex.IsMatch(text, @"(?:Z|[+-][0-9]{2}:[0-9]{2})\z"))
            {
                throw new PolicyException("AmbiguousTimestamp");
            }

            if (text.Length > 33 || !Regex.IsMatch(text, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(?:\.[0-9]{1,7})?(?:Z|[+-][0-9]{2}:[0-9]{2})\z"))
            {
                throw new PolicyException("InvalidTimestamp");
            }

            DateTimeOffset instant;
            if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out instant))
            {
                throw new PolicyException("InvalidTimestamp");
            }

            return instant.UtcDateTime.Ticks;
        }

        public ExactValue ReadDuration(string text, string signError = "InvalidDuration")
        {
            try
            {
                return _numbers.Parse(text);
            }
            catch (PolicyException error)
            {
                if (error.Code == "InvalidSign")
                {
                    throw new PolicyException(signError);
                }

                throw;
            }
        }

        public CycleResult AdvanceCycle(ExactValue period, ExactValue progress, ExactValue elapsed, ExactValue previousPeriod = null)
        {
            RequireDuration(period, "InvalidPeriod");
            if (period.Numerator.IsZero)
            {
                throw new PolicyException("InvalidPeriod");
            }

            if (previousPeriod != null)
            {
                RequireDuration(previousPeriod, "InvalidPeriod");
                if (_numbers.Compare(period, previousPeriod) != 0)
                {
                    throw new PolicyException("UnsupportedPeriodTransition");
                }
            }

            RequireDuration(progress, "InvalidProgress");
            if (_numbers.Compare(progress, period) >= 0)
            {
                throw new PolicyException("InvalidProgress");
            }

            RequireDuration(elapsed, "InvalidDuration");
            ExactValue total = _numbers.Add(progress, elapsed);
            BigInteger completed = total.Numerator * period.Denominator / (total.Denominator * period.Numerator);
            ExactValue remaining = _numbers.Subtract(total, _numbers.Multiply(ExactValue.Create(completed, 1), period));
            return new CycleResult(completed, remaining);
        }

        public TimerResult Timer(ExactValue start, ExactValue duration, ExactValue now)
        {
            RequireDuration(start, "InvalidDuration");
            RequireDuration(duration, "InvalidDuration");
            RequireDuration(now, "InvalidDuration");
            if (duration.Numerator.IsZero)
            {
                throw new PolicyException("InvalidDuration");
            }

            ExactValue end = _numbers.Add(start, duration);
            if (_numbers.Compare(now, start) < 0)
            {
                return new TimerResult("NotStarted", duration);
            }

            if (_numbers.Compare(now, end) >= 0)
            {
                return new TimerResult("Expired", ExactValue.Zero);
            }

            return new TimerResult("Active", _numbers.Subtract(end, now));
        }

        public AllocationResult Allocate(string route, ExactValue delta, ExactValue raw, ExactValue approved)
        {
            switch (route)
            {
                case "Running":
                    RequireDuration(delta, "InvalidDuration");
                    return new AllocationResult(delta, delta);
                case "GameplayPause":
                    RequireDuration(delta, "InvalidDuration");
                    return new AllocationResult(ExactValue.Zero, ExactValue.Zero);
                case "OfflineAccepted":
                    RequireDuration(raw, "InvalidDuration");
                    RequireDuration(approved, "InvalidDuration");
                    if (_numbers.Compare(approved, raw) > 0)
                    {
                        throw new PolicyException("InvalidOfflineAllocation");
                    }

                    return new AllocationResult(ExactValue.Zero, approved);
                default:
                    throw new PolicyException("InvalidTimeRoute");
            }
        }

        public static LifecycleResult Lifecycle(string state, string signal)
        {
            if (state != "Running" && state != "Paused" && state != "Suspended" && state != "SuspendedPaused")
            {
                throw new PolicyException("InvalidLifecycleEvent");
            }

            switch (signal)
            {
                case "FocusLost":
                    return new LifecycleResult(state, "NoOp");
                case "Suspend":
                    if (state == "Running")
                    {
                        return new LifecycleResult("Suspended", "CaptureRunningAndOpenWall");
                    }

                    if (state == "Paused")
                    {
                        return new LifecycleResult("SuspendedPaused", "OpenExcludedPausedWall");
                    }

                    break;
                case "Resume":
                    if (state == "Suspended")
                    {
                        return new LifecycleResult("Running", "CloseWallAndReanchor");
                    }

                    if (state == "SuspendedPaused")
                    {
                        return new LifecycleResult("Paused", "CloseExcludedWallAndReanchor");
                    }

                    break;
                case "Pause":
                    if (state == "Running")
                    {
                        return new LifecycleResult("Paused", "CaptureRunningAndStop");
                    }

                    break;
                case "ResumePlay":
                    if (state == "Paused")
                    {
                        return new LifecycleResult("Running", "ReanchorWithoutOffline");
                    }

                    break;
                default:
                    throw new PolicyException("InvalidLifecycleEvent");
            }

            return new LifecycleResult(state, "NoOp");
        }

        public IReadOnlyList<TimedEvent> OrderEvents(IReadOnlyList<TimedEvent> events)
        {
            if (events == null)
            {
                throw new ArgumentNullException(nameof(events));
            }

            if (events.Count > MaximumSegments)
            {
                throw new PolicyException("TimeBatchLimitExceeded");
            }

            List<TimedEvent> ordered = new List<TimedEvent>();
            foreach (TimedEvent candidate in events)
            {
                if (candidate == null)
                {
                    throw new PolicyException("InvalidTimeSequence");
                }

                RequireDuration(candidate.Time, "InvalidDuration");
                Priority(candidate.Kind);
                if (candidate.Sequence < 0)
                {
                    throw new PolicyException("InvalidTimeSequence");
                }

                int index = 0;
                while (index < ordered.Count)
                {
                    TimedEvent other = ordered[index];
                    int comparison = _numbers.Compare(candidate.Time, other.Time);
                    if (comparison == 0)
                    {
                        comparison = Priority(candidate.Kind).CompareTo(Priority(other.Kind));
                    }

                    if (comparison == 0)
                    {
                        comparison = candidate.Sequence.CompareTo(other.Sequence);
                    }

                    if (comparison == 0)
                    {
                        throw new PolicyException("InvalidTimeSequence");
                    }

                    if (comparison < 0)
                    {
                        break;
                    }

                    index++;
                }

                ordered.Insert(index, candidate);
            }

            return ordered.AsReadOnly();
        }

        private static int Priority(string kind)
        {
            switch (kind)
            {
                case "Expire":
                    return 0;
                case "Production":
                    return 1;
                case "Input":
                    return 2;
                default:
                    throw new PolicyException("InvalidTimeSequence");
            }
        }

        public static void RequireDuration(ExactValue value, string code)
        {
            if (value == null || value.Numerator.Sign < 0)
            {
                throw new PolicyException(code);
            }
        }
    }
}
