namespace MorakMorak.Contracts
{
    public interface IPresentationViewFactory
    {
        // Builds an inactive view; failure must leave the currently published view intact.
        FeatureValidationResult<IPreparedPresentationView> Prepare(DerivedPresentationSnapshot plan, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability);
    }
}
