using System;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ClockCaptureState
    {
        public TimePolicy.ClockSample Anchor
        {
            get;
        }

        public ExactValue Pending
        {
            get;
        }

        public ClockCaptureState(TimePolicy.ClockSample anchor, ExactValue pending)
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            TimePolicy.RequireDuration(pending, "InvalidDuration");
            Anchor = anchor;
            Pending = pending;
        }

        public ClockCaptureState Observe(TimePolicy.ClockSample sample, TimePolicy time, NumericPolicy numbers)
        {
            if (time == null || numbers == null)
            {
                throw new ArgumentNullException("policy");
            }

            ExactValue elapsed = time.MonotonicDelta(Anchor, sample);
            ExactValue candidate = numbers.Add(Pending, elapsed);
            return new ClockCaptureState(sample, candidate);
        }
    }
}
