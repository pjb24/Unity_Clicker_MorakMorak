namespace MorakMorak.Contracts
{
    public interface IThemeDecorationHost
    {
        // Borrow assets; never release them or create UI/instances. Neutral theme/assets may be null.
        // Success transfers a fresh inactive decoration lease to the coordinator.
        FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation);
        // Serialized atomic swap from the expected CURRENT generation (initially the host's baseline).
        // False/exception preserves the old view. No callbacks, loading or fallible setup inside the swap.
        bool TryPublish(IPreparedThemeDecoration candidate, long expectedGeneration);
    }
}
