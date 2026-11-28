using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MorakMorak.Contracts
{
    // Read-only evaluation data. Session application and execution permission are separate boundaries.
    public sealed class FeatureAvailabilitySnapshot
    {
        public FeatureEvaluationStamp Stamp
        {
            get;
        }

        public bool IsTestSupport
        {
            get;
        }

        public IReadOnlyDictionary<string, FeatureAvailabilityState> Features
        {
            get;
        }

        public int PathTokens
        {
            get;
        }

        public IReadOnlyList<FeatureItemAvailabilityState> Items
        {
            get;
        }

        public FeatureAvailabilitySnapshot(FeatureEvaluationStamp stamp, bool isTestSupport, IDictionary<string, FeatureAvailabilityState> features, int pathTokens, IEnumerable<FeatureItemAvailabilityState> items = null)
        {
            if (stamp == null || features == null)
            {
                throw new ArgumentNullException("availability snapshot input");
            }

            if (pathTokens < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pathTokens));
            }

            Stamp = stamp;
            IsTestSupport = isTestSupport;
            Features = new ReadOnlyDictionary<string, FeatureAvailabilityState>(new SortedDictionary<string, FeatureAvailabilityState>(features, StringComparer.Ordinal));
            PathTokens = pathTokens;
            Items = new List<FeatureItemAvailabilityState>(items ?? new FeatureItemAvailabilityState[0]).AsReadOnly();
        }
    }
}
