using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    // Provision only: not conditions, affordability, capacity or item consumption.
    public sealed class FeatureItemAvailabilityState
    {
        public FeatureItemRequirement Requirement
        {
            get;
        }

        public bool IsAvailable
        {
            get;
        }

        public IReadOnlyList<FeatureBlockReason> BlockReasons
        {
            get;
        }

        public FeatureItemAvailabilityState(FeatureItemRequirement requirement, IEnumerable<FeatureBlockReason> blockReasons)
        {
            if (requirement == null || blockReasons == null)
            {
                throw new ArgumentNullException("item availability input");
            }

            Requirement = requirement;
            BlockReasons = new List<FeatureBlockReason>(blockReasons).AsReadOnly();
            IsAvailable = BlockReasons.Count == 0;
        }
    }
}
