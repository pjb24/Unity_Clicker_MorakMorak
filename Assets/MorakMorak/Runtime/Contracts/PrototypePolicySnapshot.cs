using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;

namespace MorakMorak.Contracts
{
    // Detached definition values only. Construction does not authorize gameplay or Apply.
    public sealed class PrototypePolicySnapshot
    {
        public int Revision { get; }
        public string ResourceId { get; }
        public string ResourceName { get; }
        public ExactValue InitialAmount { get; }
        public ExactValue TapAmount { get; }
        public IReadOnlyDictionary<string, Automation> Automations { get; }
        public IReadOnlyDictionary<string, ExactValue> Input { get; }
        public IReadOnlyDictionary<string, ExactValue> Layout { get; }

        public PrototypePolicySnapshot(int revision, string resourceId, string resourceName, ExactValue initialAmount,
            ExactValue tapAmount, IEnumerable<Automation> automations, IDictionary<string, ExactValue> input, IDictionary<string, ExactValue> layout)
        {
            if (resourceId == null || resourceName == null || initialAmount == null || tapAmount == null || automations == null || input == null || layout == null)
            {
                throw new ArgumentNullException("prototype policy values");
            }

            Revision = revision;
            ResourceId = resourceId;
            ResourceName = resourceName;
            InitialAmount = initialAmount;
            TapAmount = tapAmount;
            SortedDictionary<string, Automation> rows = new SortedDictionary<string, Automation>(StringComparer.Ordinal);
            foreach (Automation row in automations)
            {
                if (row == null)
                {
                    throw new ArgumentNullException(nameof(automations));
                }

                rows.Add(row.Id, row);
            }

            Automations = new ReadOnlyDictionary<string, Automation>(rows);
            Input = new ReadOnlyDictionary<string, ExactValue>(new Dictionary<string, ExactValue>(input, StringComparer.Ordinal));
            Layout = new ReadOnlyDictionary<string, ExactValue>(new Dictionary<string, ExactValue>(layout, StringComparer.Ordinal));
        }

        public sealed class Automation
        {
            public string Id { get; }
            public string DisplayName { get; }
            public string ResourceId { get; }
            public ExactValue BasePrice { get; }
            public ExactValue GrowthRatio { get; }
            public ExactValue Production { get; }
            public ExactValue PeriodSeconds { get; }
            public BigInteger InitialCount { get; }

            public Automation(string id, string displayName, string resourceId, ExactValue basePrice, ExactValue growthRatio,
                ExactValue production, ExactValue periodSeconds, BigInteger initialCount)
            {
                if (id == null || displayName == null || resourceId == null || basePrice == null || growthRatio == null || production == null || periodSeconds == null)
                {
                    throw new ArgumentNullException("automation policy values");
                }

                Id = id;
                DisplayName = displayName;
                ResourceId = resourceId;
                BasePrice = basePrice;
                GrowthRatio = growthRatio;
                Production = production;
                PeriodSeconds = periodSeconds;
                InitialCount = initialCount;
            }
        }
    }
}
