using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // Validated selection/provenance and a borrowed resolver port; contains no owned asset lease.
    public sealed class PlayerThemeSource
    {
        public ThemeDefinitionSnapshot Theme { get; }
        public ThemeAssetCatalogSnapshot ExpectedCatalog { get; }
        public IThemeAssetResolver Resolver { get; }
        public PlayerThemeSource(ThemeDefinitionSnapshot theme, IThemeAssetResolver resolver, ThemeAssetCatalogSnapshot expectedCatalog = null)
        { Theme = theme; Resolver = resolver; ExpectedCatalog = expectedCatalog; }
    }
}
