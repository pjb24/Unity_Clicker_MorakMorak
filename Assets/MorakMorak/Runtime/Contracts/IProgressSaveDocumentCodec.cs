namespace MorakMorak.Contracts
{
    public interface IProgressSaveDocumentCodec
    {
        FeatureValidationResult<ProgressSaveEnvelope> ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner,
            ProgressSaveKey sourceKey, ProgressSaveValidationWork work);

        FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope, ProgressSaveValidationWork work);
    }
}
