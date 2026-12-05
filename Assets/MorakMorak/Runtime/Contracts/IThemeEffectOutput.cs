namespace MorakMorak.Contracts
{
    public interface IThemeEffectOutput
    {
        // Successfully published input only. Success transfers one fresh active lease of that generation.
        // Failure/exception must leave no tentative playback behind. Borrowed ports/assets stay caller-owned.
        FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request);
    }
}
