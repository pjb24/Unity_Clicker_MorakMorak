using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MorakMorak.Contracts
{
    public sealed class FeatureConfigurationSnapshot
    {
        public FeatureRevisionStamp Revision { get; }
        public string ThemeId { get; }
        public bool IsTestSupport { get; }
        public IReadOnlyDictionary<string, FeatureSelection> Features { get; }
        public IReadOnlyList<FeatureSupportInput.Registration> Support { get; }
        public IReadOnlyList<FeatureItemRequirement> Items { get; }
        public IReadOnlyList<Content> Contents { get; }

        public FeatureConfigurationSnapshot(FeatureRevisionStamp revision, string themeId, bool isTestSupport,
            IDictionary<string, FeatureSelection> features, IEnumerable<FeatureSupportInput.Registration> support,
            IEnumerable<FeatureItemRequirement> items, IEnumerable<Content> contents)
        {
            if (revision == null || features == null || support == null || items == null || contents == null)
            {
                throw new ArgumentNullException("snapshot input");
            }

            Revision = revision;
            ThemeId = themeId;
            IsTestSupport = isTestSupport;
            Features = new ReadOnlyDictionary<string, FeatureSelection>(new Dictionary<string, FeatureSelection>(features, StringComparer.Ordinal));
            Support = new List<FeatureSupportInput.Registration>(support).AsReadOnly();
            Items = new List<FeatureItemRequirement>(items).AsReadOnly();
            Contents = new List<Content>(contents).AsReadOnly();
        }

        public sealed class Content
        {
            public string Id { get; }
            public IReadOnlyList<Reference> References { get; }

            public Content(string id, IEnumerable<Reference> references)
            {
                if (references == null)
                {
                    throw new ArgumentNullException(nameof(references));
                }

                Id = id;
                References = new List<Reference>(references).AsReadOnly();
            }
        }

        public sealed class Reference
        {
            public string Id { get; }
            public string ExpectedKind { get; }

            public Reference(string id, string expectedKind)
            {
                Id = id;
                ExpectedKind = expectedKind;
            }
        }
    }
}
