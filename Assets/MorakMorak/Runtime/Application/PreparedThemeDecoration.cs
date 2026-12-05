using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Only the coordinator consumes/releases this binding; callers cannot dispose shared ownership.
    public sealed class PreparedThemeDecoration
    {
        internal ThemeDecorationCoordinator Owner { get; }
        internal IPreparedThemeAssets Assets { get; }
        internal IPreparedThemeDecoration Decoration { get; }
        internal ThemeAssetCatalogSnapshot ExpectedCatalog { get; }
        internal bool Released { get; set; }
        public ThemeDecorationRequest Request { get; }
        public long Generation { get { return Request.Generation; } }
        public bool IsValid { get { return !Released && (Assets == null || Assets.IsValid) && Decoration.IsValid; } }

        internal PreparedThemeDecoration(ThemeDecorationCoordinator owner, ThemeDecorationRequest request,
            IPreparedThemeAssets assets, IPreparedThemeDecoration decoration, ThemeAssetCatalogSnapshot expectedCatalog)
        { Owner = owner; Request = request; Assets = assets; Decoration = decoration; ExpectedCatalog = expectedCatalog; }
    }
}
