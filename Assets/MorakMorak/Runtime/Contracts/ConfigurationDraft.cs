using System;
using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class ConfigurationDraft
    {
        public string Text
        {
            get;
        }

        public int Revision
        {
            get;
        }

        public IReadOnlyList<FeatureItemRequirement> Items
        {
            get;
        }

        public ConfigurationDraft(string text, int revision, IEnumerable<FeatureItemRequirement> items)
        {
            if (text == null || items == null || revision < 1)
            {
                throw new ArgumentException("Invalid draft input.");
            }

            Text = text;
            Revision = revision;
            Items = new List<FeatureItemRequirement>(items).AsReadOnly();
        }
    }
}
