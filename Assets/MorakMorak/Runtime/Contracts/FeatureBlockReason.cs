using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FeatureBlockReason
    {
        public string CauseFeatureId
        {
            get;
        }

        public FeatureBlockReasonKind Kind
        {
            get;
        }

        public IReadOnlyList<IReadOnlyList<string>> Paths
        {
            get;
        }

        public FeatureBlockReason(string causeFeatureId, FeatureBlockReasonKind kind, IEnumerable<IEnumerable<string>> paths)
        {
            if (paths == null)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            if (kind != FeatureBlockReasonKind.RequestedOff && kind != FeatureBlockReasonKind.NotImplemented)
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            List<IReadOnlyList<string>> copied = new List<IReadOnlyList<string>>();
            foreach (IEnumerable<string> path in paths)
            {
                if (path == null)
                {
                    throw new ArgumentException("A reason path cannot be null.");
                }

                copied.Add(new List<string>(path).AsReadOnly());
            }

            CauseFeatureId = causeFeatureId;
            Kind = kind;
            Paths = copied.AsReadOnly();
        }
    }
}
