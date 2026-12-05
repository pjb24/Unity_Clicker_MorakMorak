using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public static class GameplayStateLimits
    {
        public const int MaximumGroups = 1024;
        public const int MaximumFactsPerDelta = 1024;
        public const int MaximumIdentityCharacters = 256;

        // Bound enumeration before materializing it, including caller supplied lazy sequences.
        internal static IReadOnlyList<T> Copy<T>(IEnumerable<T> source, int maximum)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            List<T> copy = new List<T>();
            foreach (T value in source)
            {
                if (copy.Count >= maximum)
                {
                    throw new PolicyException("GameplayCollectionLimitExceeded");
                }

                copy.Add(value);
            }

            return copy.AsReadOnly();
        }
    }
}
