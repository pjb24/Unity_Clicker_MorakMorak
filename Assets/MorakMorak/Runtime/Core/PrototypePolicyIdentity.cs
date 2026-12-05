using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Pure canonical value identity. Policy revision and source bytes are separate contracts.
    public static class PrototypePolicyIdentity
    {
        public static string Compute(PrototypePolicySnapshot policy)
        {
            StringBuilder text = new StringBuilder();
            Add(text, policy.ResourceId, policy.ResourceName, policy.InitialAmount.ToString(), policy.TapAmount.ToString());
            foreach (PrototypePolicySnapshot.Automation row in policy.Automations.Values)
            {
                Add(text, row.Id, row.DisplayName, row.ResourceId, row.BasePrice.ToString(), row.GrowthRatio.ToString(), row.Production.ToString(),
                    row.PeriodSeconds.ToString(), row.InitialCount.ToString(CultureInfo.InvariantCulture));
            }
            AddNumbers(text, policy.Input); AddNumbers(text, policy.Layout);
            return Hash(text.ToString());
        }

        internal static string Binding(FeatureConfigurationSnapshot configuration, string policyIdentity)
        {
            StringBuilder text = new StringBuilder();
            Add(text, configuration.Revision.GameId, policyIdentity);
            foreach (KeyValuePair<string, FeatureSelection> row in new SortedDictionary<string, FeatureSelection>(new Dictionary<string, FeatureSelection>(configuration.Features), StringComparer.Ordinal))
            {
                Add(text, row.Key, row.Value.Requested ? "On" : "Off", row.Value.IsExplicit ? "Explicit" : "Default");
            }
            return Hash(text.ToString());
        }

        private static void AddNumbers(StringBuilder text, IReadOnlyDictionary<string, ExactValue> values)
        {
            foreach (KeyValuePair<string, ExactValue> row in new SortedDictionary<string, ExactValue>(new Dictionary<string, ExactValue>(values), StringComparer.Ordinal))
            {
                Add(text, row.Key, row.Value.ToString());
            }
        }

        private static void Add(StringBuilder text, params string[] values)
        {
            foreach (string value in values)
            {
                text.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
            }
        }

        private static string Hash(string value)
        {
            using (SHA256 hash = SHA256.Create())
            {
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
