namespace MorakMorak.Contracts
{
    // Permission dispatch receipt, not a gameplay transaction/durability result.
    public sealed class FeatureExecutionReceipt
    {
        public FeatureEvaluationStamp Stamp
        {
            get;
        }

        public string FeatureId
        {
            get;
        }

        public string ContentId
        {
            get;
        }

        public string AreaKey
        {
            get;
        }

        public FeatureExecutionReceipt(FeatureEvaluationStamp stamp, string featureId, string contentId, string areaKey)
        {
            Stamp = stamp;
            FeatureId = featureId;
            ContentId = contentId;
            AreaKey = areaKey;
        }
    }
}
