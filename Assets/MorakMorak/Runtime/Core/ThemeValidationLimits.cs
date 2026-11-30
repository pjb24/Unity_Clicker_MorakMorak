namespace MorakMorak.Core
{
    public static class ThemeValidationLimits
    {
        public const int MaximumCharacters = MorakMorak.Contracts.PresentationDataLimits.ThemeCharacters;
        public const int MaximumBytes = MorakMorak.Contracts.PresentationDataLimits.ThemeBytes;
        public const int MaximumDepth = MorakMorak.Contracts.PresentationDataLimits.ThemeDepth;
        public const int MaximumRoles = 7;
        public const int MaximumTextCharacters = 256;
        public const int MaximumAssetKeyCharacters = 64;
        public const int MaximumSelectionCharacters = MorakMorak.Contracts.PresentationDataLimits.SelectionCharacters;
        public const int MaximumSelectionBytes = MorakMorak.Contracts.PresentationDataLimits.SelectionBytes;
        public const int MaximumSelectionDepth = MorakMorak.Contracts.PresentationDataLimits.SelectionDepth;
        public const int MaximumCatalogThemes = 4096;
        public const int MaximumValueNodes = 4096;
    }
}
