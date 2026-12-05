using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeDecorationCoordinatorTests
    {
        private sealed class Assets : IPreparedThemeAssetsV2
        {
            public string ThemeId { get; set; }
            public int ThemeRevision { get; set; }
            public ThemeAssetCatalogSnapshot Catalog { get; set; }
            public bool IsValid { get; set; } = true;
            internal int Disposals;
            internal bool ThrowOnDispose;
            public void Dispose() { Disposals++; IsValid = false; if (ThrowOnDispose) { throw new InvalidOperationException("asset cleanup"); } }
        }
        private sealed class Resolver : IThemeAssetResolver
        {
            internal readonly List<Assets> Created = new List<Assets>();
            internal string Mode = "ok";
            internal Assets Reuse;
            internal ThemeAssetCatalogSnapshot Catalog;
            internal Action OnPrepare;
            internal int Calls;
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                Calls++; if (OnPrepare != null) { OnPrepare(); }
                if (Mode == "throw") { throw new InvalidOperationException("asset prepare"); }
                if (Mode == "null") { return null; }
                if (Mode == "fail") { return FeatureValidationResult<IPreparedThemeAssets>.Failure(new FeatureDiagnostic("TestAssetFailure", "test.assets")); }
                if (Reuse != null) { return FeatureValidationResult<IPreparedThemeAssets>.Success(Reuse); }
                var value = new Assets { ThemeId = Mode == "identity" ? "wrong-owner" : theme.ThemeId, ThemeRevision = theme.Revision, Catalog = Catalog, IsValid = Mode != "invalid" };
                Created.Add(value); return FeatureValidationResult<IPreparedThemeAssets>.Success(value);
            }
        }
        private sealed class View : IPreparedThemeDecoration
        {
            internal Host Host;
            public string ThemeId { get; set; }
            public int ThemeRevision { get; set; }
            public long Generation { get; set; }
            public bool IsValid { get; set; } = true;
            public bool IsPublished { get; set; }
            internal int Disposals;
            internal bool ThrowOnDispose;
            internal Action OnDispose;
            public void Dispose()
            {
                Disposals++; IsValid = false; IsPublished = false;
                if (ReferenceEquals(Host.Current, this)) { Host.Current = null; }
                if (OnDispose != null) { OnDispose(); }
                if (ThrowOnDispose) { throw new InvalidOperationException("view cleanup"); }
            }
        }
        private sealed class Host : IThemeDecorationHost
        {
            internal readonly List<View> Created = new List<View>();
            internal readonly List<long> ExpectedGenerations = new List<long>();
            internal string Mode = "ok";
            internal bool FailPublish, ThrowPublish;
            internal View Reuse, Current;
            internal long CurrentGeneration;
            internal Action<IPreparedThemeAssets> OnPrepare;
            internal Action OnPublish;
            internal int PrepareCalls;
            public FeatureValidationResult<IPreparedThemeDecoration> Prepare(ThemeDefinitionSnapshot theme, IPreparedThemeAssets assets, long generation)
            {
                PrepareCalls++; if (OnPrepare != null) { OnPrepare(assets); }
                if (Mode == "throw") { throw new InvalidOperationException("view prepare"); }
                if (Mode == "null") { return null; }
                if (Mode == "fail") { return FeatureValidationResult<IPreparedThemeDecoration>.Failure(new FeatureDiagnostic("TestViewFailure", "test.view")); }
                if (Reuse != null) { return FeatureValidationResult<IPreparedThemeDecoration>.Success(Reuse); }
                var value = new View { Host = this, ThemeId = Mode == "identity" ? "wrong-owner" : theme == null ? null : theme.ThemeId,
                    ThemeRevision = theme == null ? 0 : theme.Revision, Generation = Mode == "generation" ? generation + 1 : generation,
                    IsValid = Mode != "invalid", IsPublished = Mode == "published" };
                Created.Add(value); return FeatureValidationResult<IPreparedThemeDecoration>.Success(value);
            }
            public bool TryPublish(IPreparedThemeDecoration candidate, long expectedGeneration)
            {
                ExpectedGenerations.Add(expectedGeneration); if (OnPublish != null) { OnPublish(); }
                if (ThrowPublish) { throw new InvalidOperationException("view publish"); }
                if (FailPublish || expectedGeneration != CurrentGeneration) { return false; }
                if (Current != null) { Current.IsPublished = false; }
                Current = (View)candidate; Current.IsPublished = true; CurrentGeneration = candidate.Generation;
                return true;
            }
        }
        private GameplayModelTestData _data;
        private ThemeDefinitionSnapshot _theme;
        private Resolver _resolver;
        private Host _host;
        private ThemeDecorationCoordinator _coordinator;
        [SetUp] public void SetUp()
        {
            _data = new GameplayModelTestData(); _theme = ThemeV2TestData.Theme("v2minimal");
            _resolver = new Resolver(); _host = new Host(); _coordinator = new ThemeDecorationCoordinator(_data.Stamp, _resolver, _host);
        }
        [TearDown] public void TearDown() { _coordinator.Dispose(); }
        private PreparedThemeDecoration Prepare()
        {
            var result = _coordinator.Prepare(_theme, null); Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code); return result.Value;
        }
        private PreparedThemeDecoration Publish()
        { var value = Prepare(); Assert.That(_coordinator.Publish(value).IsValid, Is.True); return value; }
        private static ThemeAssetCatalogSnapshot Catalog(ThemeDefinitionSnapshot theme)
        { return new ThemeAssetCatalogValidator().Validate(ThemeV2TestData.Base("v2full")["catalog"], theme).Value; }

        [Test]
        public void PrepareIsInactiveAndPublicationConsumesOnlyTheLatestOwnedCandidate()
        {
            var candidate = Prepare(); Assert.That(_coordinator.Current, Is.Null); Assert.That(_host.Current, Is.Null);
            Assert.That(_host.Created[0].IsPublished, Is.False); Assert.That(_host.ExpectedGenerations, Is.Empty);
            Assert.That(candidate.Request.State, Is.EqualTo(ThemeDecorationRequestState.Prepared));
            Assert.That(_coordinator.Publish(candidate).IsValid, Is.True); Assert.That(_coordinator.Current, Is.SameAs(candidate)); Assert.That(_coordinator.Pending, Is.Null);
            Assert.That(_host.Current, Is.SameAs(_host.Created[0])); Assert.That(_host.Current.IsPublished, Is.True);
            ThemeTestData.Error(_coordinator.Publish(candidate), "StaleThemeDecorationCandidate"); Assert.That(_host.ExpectedGenerations.Count, Is.EqualTo(1));
            Assert.That(_resolver.Created[0].Disposals, Is.Zero); Assert.That(_host.Created[0].Disposals, Is.Zero);
        }

        [Test]
        public void NewCurrentIsCommittedBeforeOldCleanupAndCleanupCannotHideReplacement()
        {
            var old = Publish(); var next = Prepare(); bool observed = false;
            _host.Created[0].OnDispose = () => { observed = ReferenceEquals(_coordinator.Current, next) && ReferenceEquals(_host.Current, _host.Created[1]); };
            Assert.That(_coordinator.Publish(next).IsValid, Is.True); Assert.That(observed, Is.True);
            Assert.That(old.Request.State, Is.EqualTo(ThemeDecorationRequestState.Retired)); Assert.That(old.IsValid, Is.False);
            Assert.That(_host.Created[0].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[0].Disposals, Is.EqualTo(1));
            Assert.That(_host.Created[1].IsPublished, Is.True); Assert.That(next.IsValid, Is.True);
        }

        [TestCase("null", "MissingThemeAssetResult")] [TestCase("fail", "TestAssetFailure")]
        [TestCase("throw", "ThemeDecorationPreparationFailed")] [TestCase("invalid", "ThemeAssetIdentityMismatch")] [TestCase("identity", "ThemeAssetIdentityMismatch")]
        public void AssetPreparationFailuresPreserveCurrentAndReleaseOnlyNewOwnership(string mode, string diagnostic)
        {
            var old = Publish(); _resolver.Mode = mode;
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), diagnostic);
            Assert.That(_coordinator.Current, Is.SameAs(old)); Assert.That(_host.Current, Is.SameAs(_host.Created[0])); Assert.That(_coordinator.Pending, Is.Null);
            Assert.That(_host.Created[0].Disposals, Is.Zero); Assert.That(_resolver.Created[0].Disposals, Is.Zero);
            if (_resolver.Created.Count > 1) { Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1)); }
        }

        [TestCase("null", "MissingThemeDecorationResult")] [TestCase("fail", "TestViewFailure")]
        [TestCase("throw", "ThemeDecorationPreparationFailed")] [TestCase("invalid", "InvalidPreparedThemeDecoration")]
        [TestCase("published", "InvalidPreparedThemeDecoration")] [TestCase("identity", "InvalidPreparedThemeDecoration")]
        [TestCase("generation", "InvalidPreparedThemeDecoration")]
        public void ViewPreparationFailuresDoNotReleaseThePublishedView(string mode, string diagnostic)
        {
            var old = Publish(); _host.Mode = mode;
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), diagnostic);
            Assert.That(_coordinator.Current, Is.SameAs(old)); Assert.That(_coordinator.Pending, Is.Null); Assert.That(_host.Current, Is.SameAs(_host.Created[0]));
            Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[0].Disposals, Is.Zero); Assert.That(_host.Created[0].Disposals, Is.Zero);
            if (_host.Created.Count > 1) { Assert.That(_host.Created[1].Disposals, Is.EqualTo(1)); }
        }

        [TestCase(false)] [TestCase(true)]
        public void ReusedActiveOrRetiredAssetLeaseIsRejectedWithoutSecondDisposal(bool retired)
        {
            Publish(); var borrowed = _resolver.Created[0]; if (retired) { Publish(); }
            var current = _coordinator.Current; int disposals = borrowed.Disposals; _resolver.Reuse = borrowed;
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), "ThemeDecorationLeaseReuseNotAllowed");
            Assert.That(borrowed.Disposals, Is.EqualTo(disposals)); Assert.That(_coordinator.Current, Is.SameAs(current)); Assert.That(current.IsValid, Is.True);
        }

        [TestCase(false)] [TestCase(true)]
        public void ReusedActiveOrRetiredViewLeaseIsNotAdoptedOrDisposedAgain(bool retired)
        {
            Publish(); var borrowed = _host.Created[0]; if (retired) { Publish(); }
            var current = _coordinator.Current; int disposals = borrowed.Disposals; _host.Reuse = borrowed;
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), "ThemeDecorationLeaseReuseNotAllowed");
            Assert.That(borrowed.Disposals, Is.EqualTo(disposals)); Assert.That(_resolver.Created[_resolver.Created.Count - 1].Disposals, Is.EqualTo(1));
            Assert.That(_coordinator.Current, Is.SameAs(current)); Assert.That(current.IsValid, Is.True);
        }

        [Test]
        public void CancelAndSupersessionReleasePendingOnceAndStalePublicationKeepsNewPending()
        {
            var current = Publish(); var old = Prepare(); var latest = Prepare();
            Assert.That(old.Request.State, Is.EqualTo(ThemeDecorationRequestState.Cancelled)); Assert.That(_host.Created[1].Disposals, Is.EqualTo(1));
            ThemeTestData.Error(_coordinator.Publish(old), "StaleThemeDecorationCandidate"); Assert.That(_coordinator.Pending, Is.SameAs(latest));
            Assert.That(_coordinator.Cancel(old), Is.False); Assert.That(_coordinator.Cancel(latest), Is.True); Assert.That(_coordinator.Cancel(latest), Is.False);
            Assert.That(_host.Created[2].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[2].Disposals, Is.EqualTo(1)); Assert.That(_coordinator.Current, Is.SameAs(current));
        }

        [TestCase(false)] [TestCase(true)]
        public void PublicationFailurePreservesPhysicalAndLogicalCurrentAndSkippedGenerationIsSafe(bool throws)
        {
            var old = Publish(); var failed = Prepare(); _host.FailPublish = !throws; _host.ThrowPublish = throws;
            ThemeTestData.Error(_coordinator.Publish(failed), "ThemeDecorationPublicationFailed");
            Assert.That(_coordinator.Current, Is.SameAs(old)); Assert.That(_host.Current, Is.SameAs(_host.Created[0])); Assert.That(_host.Created[1].Disposals, Is.EqualTo(1));
            Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1)); Assert.That(_host.Created[0].Disposals, Is.Zero);
            _host.FailPublish = false; _host.ThrowPublish = false; var latest = Prepare(); Assert.That(latest.Generation, Is.EqualTo(3));
            Assert.That(_coordinator.Publish(latest).IsValid, Is.True); Assert.That(_host.ExpectedGenerations[2], Is.EqualTo(1));
        }

        [TestCase("asset")] [TestCase("view")] [TestCase("fingerprint")]
        public void InvalidatedCandidateCannotReachThePublicationPort(string mode)
        {
            var old = Publish(); var full = ThemeV2TestData.Theme(); var expected = Catalog(full); _resolver.Catalog = expected;
            var result = _coordinator.Prepare(full, new[] { "tap-surface", "automation-row", "scene-decoration" }, expected);
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            if (mode == "asset") { _resolver.Created[1].IsValid = false; }
            if (mode == "view") { _host.Created[1].IsValid = false; }
            if (mode == "fingerprint") { _resolver.Created[1].Catalog = new ThemeAssetCatalogSnapshot(expected.ThemeId, expected.ThemeRevision, expected.Entries, expected.Effects, "different-fingerprint"); }
            ThemeTestData.Error(_coordinator.Publish(result.Value), "InvalidPreparedThemeDecoration");
            Assert.That(_host.ExpectedGenerations.Count, Is.EqualTo(1)); Assert.That(_coordinator.Current, Is.SameAs(old));
            Assert.That(_host.Created[1].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1));
        }

        [TestCase(false)] [TestCase(true)]
        public void InvalidDeclarationPreservesPreviousPendingAndDoesNotCallFactories(bool missingCatalog)
        {
            var pending = Prepare(); var theme = ThemeV2TestData.Theme();
            ThemeTestData.Error(_coordinator.Prepare(theme, null, missingCatalog ? null : Catalog(theme)), missingCatalog ? "MissingThemeAssetProvenance" : "MissingPreparedDecorationSlot");
            Assert.That(_coordinator.Pending, Is.SameAs(pending)); Assert.That(_resolver.Calls, Is.EqualTo(1)); Assert.That(_host.Created[0].Disposals, Is.Zero);
            Assert.That(_coordinator.Publish(pending).IsValid, Is.True);
        }

        [Test]
        public void ForeignOrNullCandidateCannotConsumeAnotherOwnersPending()
        {
            var own = Prepare(); var other = new ThemeDecorationCoordinator(_data.Stamp, new Resolver(), new Host());
            try
            {
                var foreign = other.Prepare(_theme, null).Value;
                ThemeTestData.Error(_coordinator.Publish(foreign), "StaleThemeDecorationCandidate"); ThemeTestData.Error(_coordinator.Publish(null), "StaleThemeDecorationCandidate");
                Assert.That(_coordinator.Cancel(foreign), Is.False); Assert.That(_coordinator.Cancel(null), Is.False);
                Assert.That(_coordinator.Pending, Is.SameAs(own)); Assert.That(other.Pending, Is.SameAs(foreign)); Assert.That(foreign.IsValid, Is.True);
            }
            finally { other.Dispose(); }
        }

        [Test]
        public void NeutralPublicationSkipsResolverAndReleasesPreviousThemeWithoutGameReset()
        {
            var old = Publish(); var neutral = _coordinator.Prepare(null, null); Assert.That(neutral.IsValid, Is.True);
            Assert.That(_resolver.Calls, Is.EqualTo(1)); Assert.That(_coordinator.Publish(neutral.Value).IsValid, Is.True);
            Assert.That(_coordinator.Current.Request.Theme, Is.Null); Assert.That(_host.Current.ThemeId, Is.Null);
            Assert.That(old.Request.State, Is.EqualTo(ThemeDecorationRequestState.Retired)); Assert.That(_resolver.Created[0].Disposals, Is.EqualTo(1));
        }

        [Test]
        public void ReentrantPrepareAndPublicationAreRejectedWhilePortsAreRunning()
        {
            string prepareError = null, publishError = null; var old = Publish();
            _resolver.OnPrepare = () => { prepareError = _coordinator.Prepare(_theme, null).Error.Code; Assert.That(_coordinator.Cancel(old), Is.False); };
            var next = Prepare(); _host.OnPublish = () => { publishError = _coordinator.Publish(next).Error.Code; };
            Assert.That(_coordinator.Publish(next).IsValid, Is.True);
            Assert.That(prepareError, Is.EqualTo("ThemeDecorationCoordinatorBusy")); Assert.That(publishError, Is.EqualTo("ThemeDecorationCoordinatorBusy"));
        }

        [TestCase(false)] [TestCase(true)]
        public void CloseRequestedDuringPreparationIsDeferredAndReleasesAllOwnedLeases(bool inHost)
        {
            Publish(); if (inHost) { _host.OnPrepare = assets => _coordinator.Dispose(); } else { _resolver.OnPrepare = () => _coordinator.Dispose(); }
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), "ThemeDecorationCoordinatorClosed");
            Assert.That(_coordinator.IsClosed, Is.True); Assert.That(_coordinator.Current, Is.Null); Assert.That(_coordinator.Pending, Is.Null); Assert.That(_host.Current, Is.Null);
            foreach (var lease in _resolver.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
            foreach (var lease in _host.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
        }

        [TestCase(false)] [TestCase(true)]
        public void CloseDuringSwapOrOldCleanupFinishesCommitThenClosesWithoutDoubleRelease(bool inCleanup)
        {
            Publish(); var next = Prepare();
            if (inCleanup) { _host.Created[0].OnDispose = () => _coordinator.Dispose(); } else { _host.OnPublish = () => _coordinator.Dispose(); }
            ThemeTestData.Error(_coordinator.Publish(next), "ThemeDecorationCoordinatorClosed");
            Assert.That(_coordinator.IsClosed, Is.True); Assert.That(_coordinator.Current, Is.Null); Assert.That(_host.Current, Is.Null); _coordinator.Dispose();
            foreach (var lease in _resolver.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
            foreach (var lease in _host.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
        }

        [Test]
        public void CleanupExceptionsAreRecordedWithoutUndoingTheNewCurrentOrSkippingAssets()
        {
            Publish(); _host.Created[0].ThrowOnDispose = true; _resolver.Created[0].ThrowOnDispose = true;
            var next = Prepare(); Assert.That(_coordinator.Publish(next).IsValid, Is.True); Assert.That(_coordinator.Current, Is.SameAs(next));
            Assert.That(_coordinator.CleanupError.Code, Is.EqualTo("ThemeDecorationCleanupFailed"));
            Assert.That(_host.Created[0].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[0].Disposals, Is.EqualTo(1)); Assert.That(next.IsValid, Is.True);
        }

        [Test]
        public void InvalidatedAssetsDuringHostPreparationAreDetectedBeforeReadiness()
        {
            var old = Publish(); _host.OnPrepare = assets => ((Assets)assets).IsValid = false;
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), "InvalidPreparedThemeDecoration"); Assert.That(_coordinator.Current, Is.SameAs(old));
            Assert.That(_host.Created[1].Disposals, Is.EqualTo(1)); Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1));
        }

        [Test]
        public void ExistingHostGenerationIsThePublicationCompareAndSwapBaseline()
        {
            _coordinator.Dispose(); _host.CurrentGeneration = 12;
            _coordinator = new ThemeDecorationCoordinator(_data.Stamp, _resolver, _host, 12);
            var candidate = Prepare(); Assert.That(candidate.Generation, Is.EqualTo(13));
            Assert.That(_coordinator.Publish(candidate).IsValid, Is.True); Assert.That(_host.ExpectedGenerations[0], Is.EqualTo(12));
        }

        [Test]
        public void WrongAssetFingerprintIsRejectedBeforeHostPreparation()
        {
            var old = Publish(); var full = ThemeV2TestData.Theme(); var expected = Catalog(full);
            _resolver.Catalog = new ThemeAssetCatalogSnapshot(expected.ThemeId, expected.ThemeRevision, expected.Entries, expected.Effects, "different-fingerprint");
            ThemeTestData.Error(_coordinator.Prepare(full, new[] { "tap-surface", "automation-row", "scene-decoration" }, expected), "ThemeAssetIdentityMismatch");
            Assert.That(_host.PrepareCalls, Is.EqualTo(1)); Assert.That(_resolver.Created[1].Disposals, Is.EqualTo(1)); Assert.That(_coordinator.Current, Is.SameAs(old));
        }

        [Test]
        public void ClosedOwnerRejectsRequestsAndDisposeIsIdempotent()
        {
            Publish(); var pending = Prepare(); _coordinator.Dispose(); _coordinator.Dispose();
            ThemeTestData.Error(_coordinator.Prepare(_theme, null), "ThemeDecorationCoordinatorClosed");
            ThemeTestData.Error(_coordinator.Publish(pending), "ThemeDecorationCoordinatorClosed"); Assert.That(_coordinator.Cancel(pending), Is.False);
            foreach (var lease in _resolver.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
            foreach (var lease in _host.Created) { Assert.That(lease.Disposals, Is.EqualTo(1)); }
            Assert.Throws<ArgumentNullException>(() => new ThemeDecorationCoordinator(_data.Stamp, null, _host));
            Assert.Throws<ArgumentNullException>(() => new ThemeDecorationCoordinator(_data.Stamp, _resolver, null));
        }
    }
}
