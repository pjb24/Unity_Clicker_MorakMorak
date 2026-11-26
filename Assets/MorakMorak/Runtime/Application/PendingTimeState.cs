using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // Immutable candidate values only. Publishing game state and durable saves is a later system responsibility.
    public sealed class PendingTimeState
    {
        private readonly ExactValue[] _pending;
        public ExactValue Committed
        {
            get;
        }

        public long LastSequence
        {
            get;
        }

        public IReadOnlyList<ExactValue> Pending
        {
            get;
        }

        public PendingTimeState(ExactValue committed, IEnumerable<ExactValue> pending, long lastSequence)
        {
            TimePolicy.RequireDuration(committed, "InvalidDuration");
            if (pending == null)
            {
                throw new ArgumentNullException(nameof(pending));
            }

            if (lastSequence < 0)
            {
                throw new PolicyException("InvalidTimeSequence");
            }

            _pending = new List<ExactValue>(pending).ToArray();
            foreach (ExactValue part in _pending)
            {
                TimePolicy.RequireDuration(part, "InvalidDuration");
            }

            Committed = committed;
            LastSequence = lastSequence;
            Pending = Array.AsReadOnly(_pending);
        }

        public ExactValue PendingTotal(NumericPolicy numbers)
        {
            ExactValue total = ExactValue.Zero;
            foreach (ExactValue part in _pending)
            {
                total = numbers.Add(total, part);
            }

            return total;
        }

        public sealed class ApplyResult
        {
            public PendingTimeState Candidate
            {
                get;
            }

            public string Status
            {
                get;
            }

            public ApplyResult(PendingTimeState candidate, string status)
            {
                Candidate = candidate;
                Status = status;
            }
        }

        public ApplyResult Apply(long sequence, long take, bool success, NumericPolicy numbers)
        {
            if (numbers == null)
            {
                throw new ArgumentNullException(nameof(numbers));
            }

            if (sequence <= 0 || take < 0)
            {
                throw new PolicyException("InvalidTimeSequence");
            }

            if (sequence <= LastSequence)
            {
                return new ApplyResult(this, "AlreadyApplied");
            }

            if (sequence - LastSequence != 1)
            {
                throw new PolicyException("OutOfOrder");
            }

            if (take > _pending.Length)
            {
                throw new PolicyException("InvalidTimeSequence");
            }

            if (take > TimePolicy.MaximumSegments)
            {
                throw new PolicyException("TimeBatchLimitExceeded");
            }

            if (!success)
            {
                return new ApplyResult(this, "Deferred");
            }

            ExactValue prefix = ExactValue.Zero;
            for (int index = 0; index < take; index++)
            {
                prefix = numbers.Add(prefix, _pending[index]);
            }

            ExactValue newCommitted = numbers.Add(Committed, prefix);
            List<ExactValue> remaining = new List<ExactValue>();
            for (int index = (int)take; index < _pending.Length; index++)
            {
                remaining.Add(_pending[index]);
            }

            return new ApplyResult(new PendingTimeState(newCommitted, remaining, sequence), "Applied");
        }
    }
}
