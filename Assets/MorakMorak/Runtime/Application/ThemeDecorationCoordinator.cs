using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Serialized owner of prepared/published leases. Physical atomicity belongs to the injected host.
    public sealed class ThemeDecorationCoordinator : IDisposable
    {
        private sealed class OwnershipMarker { }
        private readonly ConditionalWeakTable<object, OwnershipMarker> _seen = new ConditionalWeakTable<object, OwnershipMarker>();
        private readonly ThemeDecorationLifetime _lifetime;
        private readonly IThemeAssetResolver _resolver;
        private readonly IThemeDecorationHost _host;
        private readonly long _baselineGeneration;
        private bool _busy, _closeRequested;
        public PreparedThemeDecoration Pending { get; private set; }
        public PreparedThemeDecoration Current { get; private set; }
        public bool IsClosed { get; private set; }
        public FeatureDiagnostic CleanupError { get; private set; }

        public ThemeDecorationCoordinator(GameplayStamp execution, IThemeAssetResolver resolver, IThemeDecorationHost host, long initialGeneration = 0)
        {
            if (resolver == null || host == null) { throw new ArgumentNullException("decoration ports"); }
            _lifetime = new ThemeDecorationLifetime(execution, initialGeneration);
            _resolver = resolver; _host = host; _baselineGeneration = initialGeneration;
        }

        // Inputs are previously Core-validated snapshots. The host verifies actual prepared slots/types.
        public FeatureValidationResult<PreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme,
            IEnumerable<string> availableSlotRoles, ThemeAssetCatalogSnapshot expectedCatalog = null)
        {
            var blocked = RequestError(); if (blocked != null) { return FeatureValidationResult<PreparedThemeDecoration>.Failure(blocked); }
            _busy = true;
            IPreparedThemeAssets assets = null; IPreparedThemeDecoration decoration = null; ThemeDecorationRequest request = null;
            try
            {
                if (!ValidExpectedCatalog(theme, expectedCatalog)) { return Fail("MissingThemeAssetProvenance"); }
                var begun = _lifetime.BeginRequest(theme, availableSlotRoles);
                if (!begun.IsValid) { return FeatureValidationResult<PreparedThemeDecoration>.Failure(begun.Error); }
                request = begun.Value;
                var previous = Pending; Pending = null; Release(previous);
                if (_closeRequested) { return Fail("ThemeDecorationCoordinatorClosed"); }
                if (theme != null)
                {
                    var prepared = _resolver.Prepare(theme);
                    if (prepared == null) { return Fail("MissingThemeAssetResult"); }
                    if (!prepared.IsValid) { return FeatureValidationResult<PreparedThemeDecoration>.Failure(prepared.Error); }
                    if (!TakeOwnership(prepared.Value)) { return Fail("ThemeDecorationLeaseReuseNotAllowed"); }
                    assets = prepared.Value;
                    if (!ValidAssets(theme, assets, expectedCatalog)) { return Fail("ThemeAssetIdentityMismatch"); }
                }
                if (_closeRequested) { return Fail("ThemeDecorationCoordinatorClosed"); }
                var view = _host.Prepare(theme, assets, request.Generation);
                if (view == null) { return Fail("MissingThemeDecorationResult"); }
                if (!view.IsValid) { return FeatureValidationResult<PreparedThemeDecoration>.Failure(view.Error); }
                if (!TakeOwnership(view.Value)) { return Fail("ThemeDecorationLeaseReuseNotAllowed"); }
                decoration = view.Value;
                if (!ValidAssets(theme, assets, expectedCatalog) || !ValidDecoration(request, decoration) || decoration.IsPublished)
                { return Fail("InvalidPreparedThemeDecoration"); }
                if (_closeRequested) { return Fail("ThemeDecorationCoordinatorClosed"); }
                if (!_lifetime.TryMarkPrepared(request)) { return Fail("StaleThemeDecorationCandidate"); }
                Pending = new PreparedThemeDecoration(this, request, assets, decoration, expectedCatalog);
                assets = null; decoration = null;
                return FeatureValidationResult<PreparedThemeDecoration>.Success(Pending);
            }
            catch (Exception error) { return Fault("ThemeDecorationPreparationFailed", error); }
            finally
            {
                if (request != null && (Pending == null || !ReferenceEquals(Pending.Request, request))) { _lifetime.TryCancel(request); }
                Release(decoration); Release(assets); FinishOperation();
            }
        }

        public FeatureValidationResult<PreparedThemeDecoration> Publish(PreparedThemeDecoration candidate)
        {
            var blocked = RequestError(); if (blocked != null) { return FeatureValidationResult<PreparedThemeDecoration>.Failure(blocked); }
            if (candidate == null || !ReferenceEquals(candidate.Owner, this) || !ReferenceEquals(candidate, Pending) || !_lifetime.CanPublish(candidate.Request))
            { return Fail("StaleThemeDecorationCandidate"); }
            _busy = true; bool committed = false;
            try
            {
                if (!ValidAssets(candidate.Request.Theme, candidate.Assets, candidate.ExpectedCatalog)
                    || !ValidDecoration(candidate.Request, candidate.Decoration) || candidate.Decoration.IsPublished)
                { return Fail("InvalidPreparedThemeDecoration"); }
                if (_closeRequested) { return Fail("ThemeDecorationCoordinatorClosed"); }
                long expected = Current == null ? _baselineGeneration : Current.Generation;
                if (!_host.TryPublish(candidate.Decoration, expected)) { return Fail("ThemeDecorationPublicationFailed"); }
                // No external getter/callback between successful host swap and logical commit.
                if (!_lifetime.TryPublish(candidate.Request)) { throw new InvalidOperationException("Decoration publication invariant failed."); }
                var previous = Current; Current = candidate; Pending = null; committed = true;
                Release(previous);
                return _closeRequested ? Fail("ThemeDecorationCoordinatorClosed") : FeatureValidationResult<PreparedThemeDecoration>.Success(candidate);
            }
            catch (Exception error) { return Fault("ThemeDecorationPublicationFailed", error); }
            finally { if (!committed) { DropPending(); } FinishOperation(); }
        }

        public bool Cancel(PreparedThemeDecoration candidate)
        {
            if (RequestError() != null || candidate == null || !ReferenceEquals(candidate.Owner, this) || !ReferenceEquals(candidate, Pending)) { return false; }
            _busy = true;
            try { DropPending(); return true; }
            finally { FinishOperation(); }
        }

        public void Dispose()
        {
            if (IsClosed) { return; }
            if (_busy) { _closeRequested = true; return; }
            _busy = true;
            try { CloseCore(); }
            finally { _busy = false; }
        }

        private void DropPending()
        {
            var previous = Pending; Pending = null;
            if (previous != null) { _lifetime.TryCancel(previous.Request); Release(previous); }
        }
        private void CloseCore()
        {
            IsClosed = true; _closeRequested = false; _lifetime.Dispose();
            var pending = Pending; var current = Current; Pending = null; Current = null;
            Release(pending); Release(current);
        }
        private void FinishOperation()
        { try { if (_closeRequested) { CloseCore(); } } finally { _busy = false; } }
        private bool TakeOwnership(object lease)
        {
            OwnershipMarker existing;
            if (lease == null || _seen.TryGetValue(lease, out existing)) { return false; }
            _seen.Add(lease, new OwnershipMarker()); return true;
        }
        private void Release(PreparedThemeDecoration binding)
        {
            if (binding == null || binding.Released) { return; }
            binding.Released = true; Release(binding.Decoration); Release(binding.Assets);
        }
        private void Release(IDisposable resource)
        {
            if (resource == null) { return; }
            try { resource.Dispose(); }
            catch (Exception error) { CleanupError = new FeatureDiagnostic("ThemeDecorationCleanupFailed", "theme.decoration.cleanup", details: error.GetType().Name); }
        }
        private FeatureDiagnostic RequestError()
        {
            return IsClosed || _closeRequested ? new FeatureDiagnostic("ThemeDecorationCoordinatorClosed", "theme.decoration")
                : _busy ? new FeatureDiagnostic("ThemeDecorationCoordinatorBusy", "theme.decoration") : null;
        }
        private static bool ValidExpectedCatalog(ThemeDefinitionSnapshot theme, ThemeAssetCatalogSnapshot catalog)
        {
            if (catalog != null) { return theme != null && theme.Schema == 2 && catalog.ThemeId == theme.ThemeId && catalog.ThemeRevision == theme.Revision && !string.IsNullOrEmpty(catalog.Fingerprint); }
            return theme == null || theme.Schema != 2 || theme.AssetReferences.Count == 0;
        }
        private static bool ValidAssets(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, ThemeAssetCatalogSnapshot expected)
        {
            if (theme == null) { return assets == null; }
            if (assets == null || !assets.IsValid || assets.ThemeId != theme.ThemeId || assets.ThemeRevision != theme.Revision) { return false; }
            if (expected == null) { return theme.Schema != 2 || theme.AssetReferences.Count == 0; }
            var typed = assets as IPreparedThemeAssetsV2;
            return typed != null && typed.Catalog != null && typed.Catalog.ThemeId == theme.ThemeId && typed.Catalog.ThemeRevision == theme.Revision
                && typed.Catalog.Fingerprint == expected.Fingerprint;
        }
        private static bool ValidDecoration(ThemeDecorationRequest request, IPreparedThemeDecoration decoration)
        {
            return decoration != null && decoration.IsValid && decoration.Generation == request.Generation
                && decoration.ThemeId == (request.Theme == null ? null : request.Theme.ThemeId)
                && decoration.ThemeRevision == (request.Theme == null ? 0 : request.Theme.Revision);
        }
        private static FeatureValidationResult<PreparedThemeDecoration> Fail(string code)
        { return FeatureValidationResult<PreparedThemeDecoration>.Failure(new FeatureDiagnostic(code, "theme.decoration")); }
        private static FeatureValidationResult<PreparedThemeDecoration> Fault(string code, Exception error)
        { return FeatureValidationResult<PreparedThemeDecoration>.Failure(new FeatureDiagnostic(code, "theme.decoration", details: error.GetType().Name)); }
    }
}
