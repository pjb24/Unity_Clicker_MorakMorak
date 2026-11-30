namespace MorakMorak.Contracts
{
    public interface IThemeAssetResolver
    {
        FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme);
    }
}
