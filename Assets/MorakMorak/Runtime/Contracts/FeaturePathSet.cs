using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FeaturePathSet
    {
        public string FeatureId
        {
            get;
        }

        public string CauseFeatureId
        {
            get;
        }

        public IReadOnlyList<IReadOnlyList<string>> Paths
        {
            get;
        }

        public FeaturePathSet(string featureId, string causeFeatureId, IEnumerable<IEnumerable<string>> paths)
        {
            if (paths == null)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            List<IReadOnlyList<string>> copied = new List<IReadOnlyList<string>>();
            foreach (IEnumerable<string> path in paths)
            {
                if (path == null)
                {
                    throw new ArgumentException("A dependency path cannot be null.");
                }

                copied.Add(new List<string>(path).AsReadOnly());
            }

            FeatureId = featureId;
            CauseFeatureId = causeFeatureId;
            Paths = copied.AsReadOnly();
        }
    }
}
