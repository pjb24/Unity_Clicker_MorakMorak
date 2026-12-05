using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // Candidate resource owner, not an active/published view. Physical outputs are assembled by the later host.
    public sealed class PreparedPlayerPresentation : IDisposable
    {
        private readonly PreparedUnityThemeAssets _assets;
        private readonly Dictionary<string, ThemeAssetCatalogSnapshot.Effect> _settings;
        private readonly string[] _contents;
        public ThemeDefinitionSnapshot Theme { get; }
        public ThemeAssetCatalogSnapshot Catalog { get; }
        public GameplayStamp Execution { get; }
        public long Generation { get; }
        public PlayerPresentationBindings.Resolved Bindings { get; }
        // Borrowed by view/controller. Disposing it never transfers/disposes this owner's asset lease.
        public PlayerThemeMedia Media { get; }
        public bool IsClosed { get; private set; }
        public FeatureDiagnostic CleanupError { get; private set; }
        public bool IsValid { get { return !IsClosed && (_assets == null || _assets.IsValid) && Media.IsValid; } }
        // Only Presentation composition code may borrow it; no public raw lease or disposal authority.
        internal PreparedUnityThemeAssets BorrowedAssets { get { return _assets; } }
        internal PreparedPlayerPresentation(ThemeDefinitionSnapshot theme, GameplayStamp execution, long generation,
            PreparedUnityThemeAssets assets, PlayerThemeMedia media, PlayerPresentationBindings.Resolved bindings,
            string[] contents, Dictionary<string, ThemeAssetCatalogSnapshot.Effect> settings)
        {
            Theme = theme; Execution = execution; Generation = generation; _assets = assets; Media = media; Bindings = bindings;
            Catalog = assets == null ? null : assets.Catalog; _contents = (string[])contents.Clone(); _settings = settings;
        }
        public string[] CopyContentIds() { return (string[])_contents.Clone(); }
        public Dictionary<string, ThemeAssetCatalogSnapshot.Effect> CopyEffectSettings()
        { return new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>(_settings, StringComparer.Ordinal); }
        // Newer gameplay revisions are normal; execution scope and the host's candidate generation must match.
        public bool IsUsableFor(GameplayStamp current, long generation)
        { return IsValid && generation == Generation && current != null && Execution.SameExecution(current) && current.Revision >= Execution.Revision; }
        public void Dispose()
        {
            if (IsClosed) { return; } IsClosed = true;
            try { Media.Dispose(); }
            catch (Exception error) { CleanupError = new FeatureDiagnostic("PlayerPresentationCleanupFailed", "player.presentation", details: error.GetType().Name); }
            finally { if (_assets != null) { _assets.Dispose(); } }
        }
    }
}
