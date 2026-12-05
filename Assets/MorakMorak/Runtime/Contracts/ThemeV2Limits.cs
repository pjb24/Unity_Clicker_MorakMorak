namespace MorakMorak.Contracts
{
    public static class ThemeV2Limits
    {
        public const int MaximumRoles = 14;
        public const int CatalogCharacters = 131072, CatalogBytes = 524288, CatalogDepth = 12, CatalogValueNodes = 16384;
        public const int Entries = 64, EntryDependencies = 16, TotalDependencies = 256, StyleSheets = 4;
        public const int UiNodes = 128, UiDepth = 8, UiSourceBytes = 65536;
        public const int PrefabObjects = 128, PrefabDepth = 8, Components = 256, Renderers = 32, MaterialSlots = 32;
        public const int ParticleSystems = 8, Particles = 512, EffectDurationMs = 2000, ConcurrentPerRole = 8, ConcurrentPerView = 16;
    }
}
