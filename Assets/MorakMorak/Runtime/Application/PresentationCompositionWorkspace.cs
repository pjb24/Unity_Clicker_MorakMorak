using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // One serialized preview owner. No mutable game quantities, files, Unity objects or async jobs.
    public sealed class PresentationCompositionWorkspace : IDisposable
    {
        private readonly IConfigurationCodec _codec;
        private readonly PresentationPackageLoader _loader;
        private readonly IThemeAssetResolver _assets;
        private readonly IPresentationViewFactory _views;
        private readonly bool _allowTestSupport;
        private readonly FeatureConfigurationWorkspace _startup;
        private Dictionary<string, ThemeRecord> _themes = new Dictionary<string, ThemeRecord>(StringComparer.Ordinal);
        private int _generation;
        private bool _busy;
        private bool _disposed;
        public PresentationCompositionDraft Draft
        {
            get;
            private set;
        }

        public PreparedPresentationComposition Prepared
        {
            get;
            private set;
        }

        public AppliedPresentationComposition Current
        {
            get;
            private set;
        }

        public FeatureDiagnostic CleanupError
        {
            get;
            private set;
        }

        public ConfigurationLifetime Lifetime
        {
            get
            {
                return _disposed ? ConfigurationLifetime.Closed : Current == null ? _startup.Lifetime : Current.Workspace.Lifetime;
            }
        }

        public PresentationCompositionWorkspace(IConfigurationCodec codec, IPresentationDataCodec dataCodec, IThemeAssetResolver assets, IPresentationViewFactory views, bool allowTestSupport = false)
        {
            if (codec == null || dataCodec == null || assets == null || views == null)
            {
                throw new ArgumentNullException("composition ports");
            }

            _codec = codec;
            _loader = new PresentationPackageLoader(dataCodec);
            _assets = assets;
            _views = views;
            _allowTestSupport = allowTestSupport;
            _startup = new FeatureConfigurationWorkspace(codec, allowTestSupport);
        }

        public FeatureValidationResult<PresentationCompositionDraft> LoadAndSelect(IPresentationPackageSource source, string gameId, string selectionKey = null)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PresentationCompositionDraft>(blocked);
            }

            _busy = true;
            try
            {
                FeatureValidationResult<PreparedPresentationPackage> loaded = _loader.Load(source);
                return loaded.IsValid ? SelectCore(loaded.Value, gameId, selectionKey, null) : Failure<PresentationCompositionDraft>(loaded.Error);
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<PresentationCompositionDraft> Select(PreparedPresentationPackage package, string gameId, string selectionKey = null)
        {
            return SelectRequest(package, gameId, selectionKey, null);
        }

        public FeatureValidationResult<PresentationCompositionDraft> SelectForTesting(PreparedPresentationPackage package, string gameId, string selectionKey, FeatureSupportInput support)
        {
            if (!_allowTestSupport || support == null || !support.IsTestScope)
            {
                return Fail<PresentationCompositionDraft>("TestFeatureSupportNotAllowed", "support");
            }

            return SelectRequest(package, gameId, selectionKey, support);
        }

        private FeatureValidationResult<PresentationCompositionDraft> SelectRequest(PreparedPresentationPackage package, string gameId, string selectionKey, FeatureSupportInput support)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PresentationCompositionDraft>(blocked);
            }

            _busy = true;
            try
            {
                return SelectCore(package, gameId, selectionKey, support);
            }
            finally
            {
                _busy = false;
            }
        }

        private FeatureValidationResult<PresentationCompositionDraft> SelectCore(PreparedPresentationPackage package, string gameId, string selectionKey, FeatureSupportInput support)
        {
            if (package == null)
            {
                return Fail<PresentationCompositionDraft>("MissingPresentationPackage", "package");
            }

            if (Current != null && gameId != Current.Draft.GameId)
            {
                return Fail<PresentationCompositionDraft>("ConfigurationOwnerMismatch", "configuration.gameId");
            }

            FeatureValidationResult<DerivedPresentationSnapshot> plan = package.Resolve(gameId, selectionKey);
            if (!plan.IsValid)
            {
                return Failure<PresentationCompositionDraft>(plan.Error);
            }

            FeatureValidationResult<string> text = _codec.Encode(plan.Value.Configuration);
            if (!text.IsValid)
            {
                return Failure<PresentationCompositionDraft>(text.Error);
            }

            if (_generation == int.MaxValue)
            {
                return Fail<PresentationCompositionDraft>("PresentationGenerationExhausted", "generation");
            }

            FeatureConfigurationSnapshot configuration = plan.Value.Configuration;
            FeatureSupportInput selected = support ?? new FeatureSupportInput(configuration.Revision.SupportRevision, false, configuration.Support);
            Draft = new PresentationCompositionDraft(this, ++_generation, package, gameId, selectionKey, text.Value, selected, false);
            DropPrepared();
            return FeatureValidationResult<PresentationCompositionDraft>.Success(Draft);
        }

        public FeatureValidationResult<PresentationCompositionDraft> Edit(string configurationText)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PresentationCompositionDraft>(blocked);
            }

            if (Draft == null || configurationText == null)
            {
                return Fail<PresentationCompositionDraft>("MissingPresentationDraft", "draft");
            }

            if (_generation == int.MaxValue)
            {
                return Fail<PresentationCompositionDraft>("PresentationGenerationExhausted", "generation");
            }

            _busy = true;
            try
            {
                Draft = new PresentationCompositionDraft(this, ++_generation, Draft.Package, Draft.GameId, Draft.SelectionKey, configurationText, Draft.Support, true);
                DropPrepared();
                return FeatureValidationResult<PresentationCompositionDraft>.Success(Draft);
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<PresentationCompositionDraft> SelectTheme(string selectionKey)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PresentationCompositionDraft>(blocked);
            }

            if (Draft == null)
            {
                return Fail<PresentationCompositionDraft>("MissingPresentationDraft", "draft");
            }

            if (_generation == int.MaxValue)
            {
                return Fail<PresentationCompositionDraft>("PresentationGenerationExhausted", "generation");
            }

            _busy = true;
            try
            {
                FeatureValidationResult<DerivedPresentationSnapshot> selection = Draft.Package.Resolve(Draft.GameId, selectionKey);
                if (!selection.IsValid)
                {
                    return Failure<PresentationCompositionDraft>(selection.Error);
                }

                Draft = new PresentationCompositionDraft(this, ++_generation, Draft.Package, Draft.GameId, selectionKey, Draft.ConfigurationText, Draft.Support, Draft.IsEditedConfiguration);
                DropPrepared();
                return FeatureValidationResult<PresentationCompositionDraft>.Success(Draft);
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<PreparedPresentationComposition> Prepare(ConfigurationRestoreContext context)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PreparedPresentationComposition>(blocked);
            }

            if (!CanApply())
            {
                return Fail<PreparedPresentationComposition>("LiveConfigurationChangeNotSupported", "lifetime");
            }

            if (Draft == null)
            {
                return Fail<PreparedPresentationComposition>("MissingPresentationDraft", "draft");
            }

            _busy = true;
            PreparedPresentationResources resources = null;
            IPreparedPresentationView view = null;
            try
            {
                DropPrepared();
                PresentationCompositionDraft draft = Draft;
                FeatureConfigurationSnapshot basis = draft.Package.Configurations[draft.GameId];
                FeatureConfigurationWorkspace stage = new FeatureConfigurationWorkspace(_codec, _allowTestSupport);
                FeatureValidationResult<PreparedFeatureConfiguration> opened = stage.Open(draft.ConfigurationText, basis.Items, draft.Package.Catalog, draft.Package.Graph, draft.Support, basis.Revision.PolicyRevision);
                if (!opened.IsValid)
                {
                    return Failure<PreparedPresentationComposition>(opened.Error);
                }

                PreparedFeatureConfiguration candidate = opened.Value;
                if (candidate.Configuration.Revision.GameId != draft.GameId)
                {
                    return Fail<PreparedPresentationComposition>("ConfigurationOwnerMismatch", "configuration.gameId");
                }

                ConfigurationBundleIdentity baseline = new ConfigurationBundleIdentity(basis, draft.Package.Graph, draft.Package.Catalog);
                if (candidate.Configuration.Revision.ContentRevision < basis.Revision.ContentRevision)
                {
                    return Fail<PreparedPresentationComposition>("StaleConfigurationRevision", "contentRevision");
                }

                if (candidate.Configuration.Revision.ContentRevision == basis.Revision.ContentRevision && candidate.Identity.Definition != baseline.Definition)
                {
                    return Fail<PreparedPresentationComposition>("ConfigurationRevisionConflict", "contentRevision");
                }

                if (Current != null && Current.HasProgress && (context == null || !context.IsKnown || !context.HasProgress))
                {
                    return Fail<PreparedPresentationComposition>("CompatibilityReviewRequired", "restore");
                }

                FeatureDiagnostic conflict = Current == null ? null : FeatureConfigurationWorkspace.Compare(Current.Configuration.Candidate, candidate, Current.HasProgress);
                if (conflict != null)
                {
                    return Failure<PreparedPresentationComposition>(conflict);
                }

                FeatureValidationResult<AppliedFeatureConfiguration> applied = stage.Apply(candidate, context);
                if (!applied.IsValid)
                {
                    return Failure<PreparedPresentationComposition>(applied.Error);
                }

                FeatureValidationResult<DerivedPresentationSnapshot> plan = draft.Package.ResolveConfiguration(candidate.Configuration, draft.SelectionKey);
                if (!plan.IsValid)
                {
                    return Failure<PreparedPresentationComposition>(plan.Error);
                }

                string identity = ThemeIdentity(draft.Package, plan.Value.Theme);
                conflict = CheckTheme(plan.Value.Theme, identity);
                if (conflict != null)
                {
                    return Failure<PreparedPresentationComposition>(conflict);
                }

                FeatureValidationResult<PreparedPresentationResources> prepared = PreparedPresentationPackage.PrepareResolved(plan, new AssetOwnershipGuard(this));
                if (!prepared.IsValid)
                {
                    return Failure<PreparedPresentationComposition>(prepared.Error);
                }

                resources = prepared.Value;
                FeatureValidationResult<IPreparedPresentationView> binding = _views.Prepare(plan.Value, resources.Assets, applied.Value.Availability);
                if (binding == null)
                {
                    return Fail<PreparedPresentationComposition>("MissingPresentationViewResult", "view");
                }

                if (!binding.IsValid)
                {
                    return Failure<PreparedPresentationComposition>(binding.Error);
                }

                view = binding.Value;
                if (Current != null && ReferenceEquals(view, Current.View))
                {
                    view = null; // Borrowed from Current: it must not be disposed by this failed attempt.
                    return Fail<PreparedPresentationComposition>("PresentationViewReuseNotAllowed", "view");
                }

                if (!resources.IsValid || !view.IsValid)
                {
                    return Fail<PreparedPresentationComposition>("InvalidPreparedPresentation", "view");
                }

                Prepared = new PreparedPresentationComposition(this, draft, stage, resources, view, identity, context.HasProgress);
                resources = null;
                view = null;
                return FeatureValidationResult<PreparedPresentationComposition>.Success(Prepared);
            }
            finally
            {
                if (view != null)
                {
                    Retire(view.Dispose);
                }

                if (resources != null)
                {
                    Retire(resources.Dispose);
                }

                _busy = false;
            }
        }

        public FeatureValidationResult<AppliedPresentationComposition> Apply(PreparedPresentationComposition candidate)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<AppliedPresentationComposition>(blocked);
            }

            if (!CanApply())
            {
                return Fail<AppliedPresentationComposition>("LiveConfigurationChangeNotSupported", "lifetime");
            }

            if (candidate == null || candidate.Owner != this || !ReferenceEquals(candidate, Prepared) || !ReferenceEquals(candidate.Draft, Draft) || candidate.Draft.Generation != _generation || candidate.Consumed || candidate.Released)
            {
                return Fail<AppliedPresentationComposition>("StalePresentationCandidate", "candidate");
            }

            _busy = true;
            bool committed = false;
            try
            {
                if (!candidate.IsValid)
                {
                    return Fail<AppliedPresentationComposition>("InvalidPreparedPresentation", "candidate");
                }

                FeatureDiagnostic conflict = Current == null ? null : FeatureConfigurationWorkspace.Compare(Current.Configuration.Candidate, candidate.Workspace.Applied.Candidate, Current.HasProgress);
                if (conflict != null)
                {
                    return Failure<AppliedPresentationComposition>(conflict);
                }

                conflict = CheckTheme(candidate.Plan.Theme, candidate.ThemeIdentity);
                if (conflict != null)
                {
                    return Failure<AppliedPresentationComposition>(conflict);
                }

                if (Lifetime == ConfigurationLifetime.Initializing && candidate.Workspace.Lifetime == ConfigurationLifetime.Editing)
                {
                    FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> transition = candidate.Workspace.Transition(ConfigurationLifetime.Initializing);
                    if (!transition.IsValid)
                    {
                        return Failure<AppliedPresentationComposition>(transition.Error);
                    }
                }

                AppliedPresentationComposition next = new AppliedPresentationComposition(candidate);
                Dictionary<string, ThemeRecord> history = new Dictionary<string, ThemeRecord>(_themes, StringComparer.Ordinal);
                if (candidate.Plan.Theme != null)
                {
                    history[candidate.Plan.Theme.ThemeId] = new ThemeRecord(candidate.Plan.Theme.Revision, candidate.ThemeIdentity);
                }

                FeatureValidationResult<IPreparedPresentationView> published = candidate.View.Publish();
                if (published == null || !published.IsValid)
                {
                    return Failure<AppliedPresentationComposition>(published == null ? new FeatureDiagnostic("MissingPresentationPublication", "view") : published.Error);
                }

                if (!ReferenceEquals(published.Value, candidate.View))
                {
                    throw new InvalidOperationException("A view publisher must return its own lease after a successful atomic publication.");
                }

                AppliedPresentationComposition previous = Current;
                candidate.Consumed = true;
                _themes = history;
                Current = next; // Only externally visible root publication, with the same Applied and view inputs.
                Prepared = null;
                committed = true;
                if (previous != null)
                {
                    Retire(previous.Release);
                }

                return FeatureValidationResult<AppliedPresentationComposition>.Success(next);
            }
            finally
            {
                if (!committed)
                {
                    DropPrepared();
                }

                _busy = false;
            }
        }

        public FeatureValidationResult<PresentationCompositionDraft> Cancel()
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<PresentationCompositionDraft>(blocked);
            }

            if (Draft == null)
            {
                return Fail<PresentationCompositionDraft>("MissingPresentationDraft", "draft");
            }

            _busy = true;
            try
            {
                DropPrepared();
                return FeatureValidationResult<PresentationCompositionDraft>.Success(Draft);
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> Transition(ConfigurationLifetime next)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<FeatureConfigurationWorkspace.ConfigurationLifetimeValue>(blocked);
            }

            _busy = true;
            try
            {
                FeatureConfigurationWorkspace workspace = Current == null ? _startup : Current.Workspace;
                FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> result = workspace.Transition(next);
                if (result.IsValid && next == ConfigurationLifetime.Closed)
                {
                    CloseCore();
                }

                return result;
            }
            finally
            {
                _busy = false;
            }
        }

        public FeatureValidationResult<FeatureExecutionReceipt> ExecuteFeature(AppliedPresentationComposition expected, string featureId, Action handler)
        {
            return Execute(expected, featureId, null, null, false, handler);
        }

        public FeatureValidationResult<FeatureExecutionReceipt> ExecuteItem(AppliedPresentationComposition expected, string ownerFeatureId, string contentId, string areaKey, Action handler)
        {
            return Execute(expected, ownerFeatureId, contentId, areaKey, true, handler);
        }

        private FeatureValidationResult<FeatureExecutionReceipt> Execute(AppliedPresentationComposition expected, string featureId, string contentId, string areaKey, bool item, Action handler)
        {
            FeatureDiagnostic blocked = RequestError();
            if (blocked != null)
            {
                return Failure<FeatureExecutionReceipt>(blocked);
            }

            if (expected == null || !ReferenceEquals(expected, Current))
            {
                return Fail<FeatureExecutionReceipt>("StalePresentationEvaluation", "execution");
            }

            _busy = true;
            try
            {
                if (!expected.IsValid)
                {
                    return Fail<FeatureExecutionReceipt>("InvalidAppliedPresentation", "execution");
                }

                return item ? expected.Workspace.ExecuteItem(expected.Configuration, featureId, contentId, areaKey, handler) : expected.Workspace.ExecuteFeature(expected.Configuration, featureId, handler);
            }
            finally
            {
                _busy = false;
            }
        }

        public void Dispose()
        {
            if (_busy)
            {
                throw new InvalidOperationException("PresentationRequestInProgress");
            }

            if (_disposed)
            {
                return;
            }

            _busy = true;
            try
            {
                CloseCore();
            }
            finally
            {
                _busy = false;
            }
        }

        private void CloseCore()
        {
            _disposed = true;
            DropPrepared();
            AppliedPresentationComposition previous = Current;
            Current = null;
            if (previous != null)
            {
                Retire(previous.Release);
            }
        }

        private void DropPrepared()
        {
            PreparedPresentationComposition previous = Prepared;
            Prepared = null;
            if (previous != null)
            {
                Retire(previous.Release);
            }
        }

        private void Retire(Action release)
        {
            try
            {
                release();
            }
            catch (Exception error)
            {
                // Publication already succeeded, or only an abandoned candidate is being cleaned up.
                // Never report this as rollback of a committed root or hide the port failure.
                CleanupError = new FeatureDiagnostic("PresentationCleanupFailed", "cleanup", details: error.ToString());
            }
        }

        private bool CanApply()
        {
            return Lifetime == ConfigurationLifetime.Editing || Lifetime == ConfigurationLifetime.Initializing;
        }

        private FeatureDiagnostic RequestError()
        {
            if (_busy)
            {
                return new FeatureDiagnostic("PresentationRequestInProgress", "request");
            }

            return _disposed ? new FeatureDiagnostic("PresentationCompositionClosed", "lifetime") : null;
        }

        private FeatureDiagnostic CheckTheme(ThemeDefinitionSnapshot theme, string identity)
        {
            ThemeRecord previous;
            if (theme != null && _themes.TryGetValue(theme.ThemeId, out previous))
            {
                if (theme.Revision < previous.Revision)
                {
                    return new FeatureDiagnostic("StaleThemeRevision", "theme.themeRevision", theme.ThemeId);
                }

                if (theme.Revision == previous.Revision && identity != previous.Identity)
                {
                    return new FeatureDiagnostic("ThemeRevisionConflict", "theme.themeRevision", theme.ThemeId);
                }
            }

            return null;
        }

        private static string ThemeIdentity(PreparedPresentationPackage package, ThemeDefinitionSnapshot theme)
        {
            if (theme == null)
            {
                return null;
            }

            List<string> parts = new List<string>();
            foreach (ThemeRoleValue role in theme.Roles.Values)
            {
                parts.Add(ConfigurationBundleIdentity.Row(role.Key, role.Kind.ToString(), role.Value));
            }

            foreach (PresentationPackageEntry entry in package.Manifest.Entries)
            {
                if (entry.Kind == PresentationDocumentKind.ThemeAssets && (entry.Key == theme.ThemeId || entry.Key.StartsWith(theme.ThemeId + "/", StringComparison.Ordinal)))
                {
                    parts.Add(ConfigurationBundleIdentity.Row("asset", entry.Key, entry.SourceSha256, entry.PayloadSha256));
                }
            }

            parts.Sort(StringComparer.Ordinal);
            return ConfigurationBundleIdentity.Row(parts.ToArray());
        }

        private static FeatureValidationResult<T> Failure<T>(FeatureDiagnostic error)
            where T : class
        {
            return FeatureValidationResult<T>.Failure(error);
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string field)
            where T : class
        {
            return Failure<T>(new FeatureDiagnostic(code, field));
        }

        private sealed class ThemeRecord
        {
            internal readonly int Revision;
            internal readonly string Identity;
            internal ThemeRecord(int revision, string identity)
            {
                Revision = revision;
                Identity = identity;
            }
        }

        private sealed class AssetOwnershipGuard : IThemeAssetResolver
        {
            private readonly PresentationCompositionWorkspace _owner;
            internal AssetOwnershipGuard(PresentationCompositionWorkspace owner)
            {
                _owner = owner;
            }

            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                FeatureValidationResult<IPreparedThemeAssets> result = _owner._assets.Prepare(theme);
                if (result != null && result.IsValid && _owner.Current != null && ReferenceEquals(result.Value, _owner.Current.Resources.Assets))
                {
                    return Fail<IPreparedThemeAssets>("PresentationAssetReuseNotAllowed", "assets");
                }

                return result;
            }
        }
    }
}
