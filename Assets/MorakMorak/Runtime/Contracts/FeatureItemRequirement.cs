using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class FeatureItemRequirement
    {
        public string OwnerFeatureId { get; }
        public string ContentId { get; }
        public string AreaKey { get; }
        public IReadOnlyList<string> AdditionalFeatureIds { get; }

        public FeatureItemRequirement(string ownerFeatureId, string contentId, string areaKey, IEnumerable<string> additionalFeatureIds)
        {
            OwnerFeatureId = ownerFeatureId;
            ContentId = contentId;
            AreaKey = areaKey;
            if (additionalFeatureIds != null)
            {
                AdditionalFeatureIds = new List<string>(additionalFeatureIds).AsReadOnly();
            }
        }
    }
}
