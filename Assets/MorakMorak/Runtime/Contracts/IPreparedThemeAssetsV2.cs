namespace MorakMorak.Contracts
{
    public interface IPreparedThemeAssetsV2 : IPreparedThemeAssets
    {
        ThemeAssetCatalogSnapshot Catalog { get; }
    }
}
