using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FeatureAvailabilityState
    {
        public FeatureSelection Selection
        {
            get;
        }

        public string FeatureId
        {
            get
            {
                return Selection.FeatureId;
            }
        }

        public bool Requested
        {
            get
            {
                return Selection.Requested;
            }
        }

        public bool IsExplicit
        {
            get
            {
                return Selection.IsExplicit;
            }
        }

        public bool IsImplementationSupported
        {
            get
            {
                return Selection.IsImplementationSupported;
            }
        }

        public bool IsAvailable
        {
            get;
        }

        public IReadOnlyList<FeatureBlockReason> BlockReasons
        {
            get;
        }

        public FeatureAvailabilityState(FeatureSelection selection, IEnumerable<FeatureBlockReason> blockReasons)
        {
            if (selection == null || blockReasons == null)
            {
                throw new ArgumentNullException("availability state input");
            }

            Selection = selection;
            BlockReasons = new List<FeatureBlockReason>(blockReasons).AsReadOnly();
            IsAvailable = selection.Requested && selection.IsImplementationSupported && BlockReasons.Count == 0;
        }
    }
}
