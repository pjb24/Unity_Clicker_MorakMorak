namespace MorakMorak.Contracts
{
    public interface IPresentationPackageSource
    {
        FeatureValidationResult<PresentationPackageFile> ReadManifest();
        FeatureValidationResult<PresentationPackageFile> Read(string relativePath);
    }
}
