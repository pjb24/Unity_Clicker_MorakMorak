namespace MorakMorak.Contracts
{
    public sealed class ThemeSelectionSnapshot
    {
        public int Schema { get; }
        public ThemeSelectionMode Mode { get; }
        public string ThemeId { get; }
        public bool IsSpecified { get; }

        public ThemeSelectionSnapshot(int schema, ThemeSelectionMode mode, string themeId, bool isSpecified)
        {
            Schema = schema;
            Mode = mode;
            ThemeId = themeId;
            IsSpecified = isSpecified;
        }
    }
}
