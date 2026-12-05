using System;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerPresentationPreparationTests
    {
        private sealed class Resolver : IThemeAssetResolver
        {
            internal IThemeAssetResolver Inner = new VersionedUnityThemeAssetResolver(null, null, null);
            internal IPreparedThemeAssets Last;
            internal Action Callback;
            internal int Calls;
            internal bool Reuse, Throw, ReturnNull, Reject;
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                Calls++;
                if (Callback != null) { Callback(); }
                if (Throw) { throw new InvalidOperationException(); }
                if (ReturnNull) { return null; }
                if (Reject) { return FeatureValidationResult<IPreparedThemeAssets>.Failure(new FeatureDiagnostic("Rejected", "test")); }
                if (Reuse && Last != null) { return FeatureValidationResult<IPreparedThemeAssets>.Success(Last); }
                var result = Inner.Prepare(theme); if (result.IsValid) { Last = result.Value; } return result;
            }
        }
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Calls;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            { Calls++; throw new InvalidOperationException("Pending candidate must not play"); }
        }
        private sealed class ForeignAssets : IPreparedThemeAssets, IThemeAssetResolver
        {
            internal int Releases;
            internal bool ThrowOnClose;
            public string ThemeId { get { return "theme-0001"; } }
            public int ThemeRevision { get { return 1; } }
            public bool IsValid { get { return Releases == 0; } }
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            { return FeatureValidationResult<IPreparedThemeAssets>.Success(this); }
            public void Dispose() { Releases++; if (ThrowOnClose) { throw new InvalidOperationException(); } }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void UnsupportedAssetLease_IsReleasedOnceEvenWhenCleanupThrows(bool throwing)
        {
            var assets = new ForeignAssets { ThrowOnClose = throwing };
            using (var owner = new PlayerPresentationPreparer())
            {
                var source = new PlayerThemeSource(Theme(), assets); var stamp = new GameplayModelTestData().Stamp;
                ThemeTestData.Error(Prepare(owner, source, stamp), "MissingUnityPresentationAssets");
                Assert.That(assets.Releases, Is.EqualTo(1)); Assert.That(owner.CleanupError != null, Is.EqualTo(throwing));
                ThemeTestData.Error(Prepare(owner, source, stamp, 2), "PlayerPresentationAssetLeaseReuseNotAllowed");
                Assert.That(assets.Releases, Is.EqualTo(1));
            }
        }
        private static ThemeDefinitionSnapshot Theme(int schema = 2)
        {
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = schema;
            return GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
        }
        private static FeatureValidationResult<PreparedPlayerPresentation> Prepare(PlayerPresentationPreparer owner, PlayerThemeSource source,
            GameplayStamp stamp, long generation = 1, PlayerPresentationBindings bindings = null, string[] contents = null, Audio audio = null)
        { return owner.Prepare(source, bindings ?? new PlayerPresentationBindings(), null, stamp, generation, contents ?? new string[0], new Shader[0], audio); }

        [TestCase(1)]
        [TestCase(2)]
        public void LegacyAndV2_CandidatesOwnFreshResourcesWithoutPublishing(int schema)
        {
            var data = new GameplayModelTestData(); var resolver = new Resolver();
            using (var owner = new PlayerPresentationPreparer())
            using (var candidate = GameplayModelTestData.Valid(Prepare(owner, new PlayerThemeSource(Theme(schema), resolver), data.Stamp)))
            {
                Assert.That(resolver.Calls, Is.EqualTo(1)); Assert.That(candidate.IsValid, Is.True);
                Assert.That(candidate.Theme.Schema, Is.EqualTo(schema)); Assert.That(candidate.Generation, Is.EqualTo(1));
                Assert.That(candidate.Catalog, Is.Null); Assert.That(candidate.CopyEffectSettings(), Is.Empty);
                candidate.Dispose(); candidate.Dispose(); Assert.That(candidate.IsValid, Is.False);
                Assert.That(resolver.Last.IsValid, Is.False);
            }
        }
        [Test]
        public void Off_NeverCallsResolverAndHasNoAssets()
        {
            var resolver = new Resolver { Throw = true };
            using (var owner = new PlayerPresentationPreparer())
            using (var candidate = GameplayModelTestData.Valid(Prepare(owner, new PlayerThemeSource(null, resolver), new GameplayModelTestData().Stamp)))
            { Assert.That(resolver.Calls, Is.Zero); Assert.That(candidate.Theme, Is.Null); Assert.That(candidate.Media.Icon, Is.Null); }
        }
        [TestCase("throw", "PlayerPresentationPreparationFailed")]
        [TestCase("null", "MissingThemeAssetResult")]
        [TestCase("reject", "Rejected")]
        public void ResolverFailure_DoesNotPublishAndAllowsFreshRetry(string failure, string code)
        {
            var resolver = new Resolver { Throw = failure == "throw", ReturnNull = failure == "null", Reject = failure == "reject" };
            var source = new PlayerThemeSource(Theme(), resolver); var stamp = new GameplayModelTestData().Stamp;
            using (var owner = new PlayerPresentationPreparer())
            {
                ThemeTestData.Error(Prepare(owner, source, stamp), code);
                resolver.Throw = resolver.ReturnNull = resolver.Reject = false;
                using (var next = GameplayModelTestData.Valid(Prepare(owner, source, stamp, 2))) { Assert.That(next.IsValid, Is.True); }
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ActiveOrRetiredAssetLease_CannotBeReused(bool retire)
        {
            var resolver = new Resolver { Reuse = true }; var source = new PlayerThemeSource(Theme(), resolver);
            var stamp = new GameplayModelTestData().Stamp;
            using (var owner = new PlayerPresentationPreparer())
            using (var first = GameplayModelTestData.Valid(Prepare(owner, source, stamp)))
            {
                if (retire) { first.Dispose(); }
                ThemeTestData.Error(Prepare(owner, source, stamp, 2), "PlayerPresentationAssetLeaseReuseNotAllowed");
                Assert.That(first.IsValid, Is.EqualTo(!retire));
            }
        }
        [TestCase(0)]
        [TestCase(1)]
        public void NonIncreasingGeneration_IsRejectedBeforeResolver(long next)
        {
            var resolver = new Resolver(); var source = new PlayerThemeSource(Theme(), resolver); var stamp = new GameplayModelTestData().Stamp;
            using (var owner = new PlayerPresentationPreparer())
            using (var first = GameplayModelTestData.Valid(Prepare(owner, source, stamp)))
            { ThemeTestData.Error(Prepare(owner, source, stamp, next), "StalePlayerPresentationGeneration"); Assert.That(resolver.Calls, Is.EqualTo(1)); }
        }
        [Test]
        public void CloseDuringResolver_ReleasesReturnedAssetsAndRejectsFurtherCalls()
        {
            var owner = new PlayerPresentationPreparer(); var resolver = new Resolver { Callback = owner.Dispose };
            var source = new PlayerThemeSource(Theme(), resolver); var stamp = new GameplayModelTestData().Stamp;
            ThemeTestData.Error(Prepare(owner, source, stamp), "PlayerPresentationPreparerClosed");
            Assert.That(resolver.Last.IsValid, Is.False);
            ThemeTestData.Error(Prepare(owner, source, stamp, 2), "PlayerPresentationPreparerClosed"); owner.Dispose();
        }
        [Test]
        public void ReentrantPreparation_IsRejectedWithoutConsumingOuterGeneration()
        {
            using (var owner = new PlayerPresentationPreparer())
            {
                var resolver = new Resolver(); var source = new PlayerThemeSource(Theme(), resolver); var stamp = new GameplayModelTestData().Stamp;
                resolver.Callback = () => ThemeTestData.Error(Prepare(owner, source, stamp, 2), "PlayerPresentationPreparerBusy");
                using (var first = GameplayModelTestData.Valid(Prepare(owner, source, stamp))) { Assert.That(resolver.Calls, Is.EqualTo(1)); }
            }
        }
        [Test]
        public void ClosingFactory_DoesNotCloseTransferredCandidatesOrNewerCandidate()
        {
            var owner = new PlayerPresentationPreparer(); var resolver = new Resolver();
            var source = new PlayerThemeSource(Theme(), resolver); var stamp = new GameplayModelTestData().Stamp;
            using (var first = GameplayModelTestData.Valid(Prepare(owner, source, stamp)))
            using (var second = GameplayModelTestData.Valid(Prepare(owner, source, stamp, 2)))
            {
                owner.Dispose(); first.Dispose(); Assert.That(second.IsValid, Is.True);
                Assert.That(second.IsUsableFor(stamp, 2), Is.True);
            }
        }
        [Test]
        public void Candidate_RejectsForeignExecutionOldRevisionAndWrongGenerationAndReturnsCopies()
        {
            var data = new GameplayModelTestData(); var contents = new[] { "automation-0001" };
            using (var owner = new PlayerPresentationPreparer())
            using (var candidate = GameplayModelTestData.Valid(Prepare(owner, new PlayerThemeSource(null, null), data.At(2), contents: contents)))
            {
                contents[0] = "changed"; var copy = candidate.CopyContentIds(); copy[0] = "changed-again";
                Assert.That(candidate.CopyContentIds()[0], Is.EqualTo("automation-0001"));
                Assert.That(candidate.CopyEffectSettings(), Is.Not.SameAs(candidate.CopyEffectSettings()));
                Assert.That(candidate.IsUsableFor(data.At(3), 1), Is.True);
                Assert.That(candidate.IsUsableFor(data.At(1), 1), Is.False);
                Assert.That(candidate.IsUsableFor(new GameplayStamp(new GameplayStamp.Scope(), data.Stamp.Evaluation, data.Stamp.DefinitionIdentity, 3), 1), Is.False);
                Assert.That(candidate.IsUsableFor(data.At(3), 2), Is.False);
                candidate.Dispose(); Assert.That(candidate.IsUsableFor(data.At(3), 1), Is.False);
            }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ActualMedia_PreparationNeverPlaysAndBorrowedMediaNeverDisposesAssets(bool missingAudio)
        {
            const string root = "Assets/MorakMorak/Art/ThemeMedia/";
            var catalog = AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(root + "warm-catalog.asset");
            using (var run = new ProductDomainTestData())
            using (var owner = new PlayerPresentationPreparer())
            {
                var source = GameplayModelTestData.Valid(PlayerThemeMediaLoader.ResolveSource(run.Product,
                    AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/warm.json"),
                    new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(root + "theme-0001.json") }, new[] { catalog }));
                var resolver = new Resolver { Inner = source.Resolver }; var audio = new Audio();
                var result = Prepare(owner, new PlayerThemeSource(source.Theme, resolver), run.Current.Gameplay.State.Stamp, audio: missingAudio ? null : audio);
                if (missingAudio)
                { ThemeTestData.Error(result, "MissingPlayerThemeAudioOutput"); Assert.That(resolver.Last.IsValid, Is.False); }
                else
                {
                    using (var candidate = GameplayModelTestData.Valid(result))
                    {
                        Assert.That(candidate.Media.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(root + "warm-star.png")));
                        GameSessionTestData.Success(run.TapAt(0));
                        Assert.That(candidate.Media.PublishedSuccess(PlayerPointerModel.TapAction, run.Current.Gameplay.State.Stamp), Is.False);
                        Assert.That(audio.Calls, Is.Zero); candidate.Media.Dispose();
                        Assert.That(resolver.Last.IsValid, Is.True); Assert.That(candidate.IsValid, Is.False);
                    }
                    Assert.That(resolver.Last.IsValid, Is.False);
                }
                Assert.That(catalog != null, Is.True);
            }
        }
        [Test]
        public void MissingProvenance_RejectsBeforeResolverAndPreservesPreviousCandidate()
        {
            var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-surface", "ui-template", "tap"));
            var theme = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
            // V2 asset roles require a verified catalog before the resolver is called.
            var resolver = new Resolver();
            using (var owner = new PlayerPresentationPreparer())
            using (var first = GameplayModelTestData.Valid(Prepare(owner, new PlayerThemeSource(null, null), new GameplayModelTestData().Stamp)))
            {
                ThemeTestData.Error(Prepare(owner, new PlayerThemeSource(theme, resolver), first.Execution, 2), "MissingThemeAssetProvenance");
                Assert.That(resolver.Calls, Is.Zero); Assert.That(first.IsValid, Is.True);
            }
        }
        [TestCase("valid")]
        [TestCase("binding")]
        [TestCase("fingerprint")]
        public void V2CatalogAndEffectSettings_AreVerifiedAndPartialFailureReleasesAssets(string change)
        {
            var prefab = new GameObject("test-source"); prefab.SetActive(false);
            var anchor = new GameObject("test-anchor");
            var instance = new GameObject("test-instance"); instance.SetActive(false); instance.transform.SetParent(anchor.transform, false);
            var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}");
            try
            {
                var raw = ThemeTestData.Definition(); raw["themeSchema"] = 2;
                ThemeTestData.AddRoles(raw, ThemeTestData.Role("tap-success-effect", "effect-prefab", "effect-root"));
                var theme = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
                string guid = new string('1', 32);
                var entries = new[] { new ThemeAssetCatalogSnapshot.Entry("effect-root", ThemeRoleKind.EffectPrefab,
                    new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(GameObject).FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]) };
                var settings = new[] { new ThemeAssetCatalogSnapshot.Effect("effect-root", 1000, 1, "anchor-local") };
                var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision, entries, settings, "test-preparation");
                catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", prefab) }); catalog.RecordEditorValidation(descriptor.Fingerprint);
                var resolver = new Resolver { Inner = new VersionedUnityThemeAssetResolver(null, new[] { catalog },
                    new System.Collections.Generic.Dictionary<string, ThemeAssetCatalogSnapshot> { { theme.ThemeId, descriptor } }) };
                var expected = change == "fingerprint" ? new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision, entries, settings, "different") : descriptor;
                var bindings = change == "binding" ? new PlayerPresentationBindings() : new PlayerPresentationBindings(null,
                    new PlayerPresentationBindings.Ui[0], new PlayerPresentationBindings.ObjectSlot[0], new[] {
                    new PlayerPresentationBindings.EffectSlot(theme.ThemeId, "effect-root", null, "anchor-local", prefab, anchor.transform, instance, new Rect(0, 0, 1, 1)) }, new PlayerPresentationBindings.Panel[0]);
                using (var owner = new PlayerPresentationPreparer())
                using (var previous = GameplayModelTestData.Valid(Prepare(owner, new PlayerThemeSource(null, null), new GameplayModelTestData().Stamp)))
                {
                    var result = Prepare(owner, new PlayerThemeSource(theme, resolver, expected), previous.Execution, 2, bindings);
                    if (change == "valid")
                    {
                        using (var candidate = GameplayModelTestData.Valid(result))
                        {
                            Assert.That(candidate.Catalog, Is.SameAs(descriptor)); Assert.That(candidate.CopyEffectSettings().Count, Is.EqualTo(1));
                            candidate.CopyEffectSettings().Clear(); Assert.That(candidate.CopyEffectSettings().Count, Is.EqualTo(1));
                            Assert.That(instance.activeSelf, Is.False); Assert.That(candidate.Bindings.CopyEffects().Length, Is.EqualTo(1));
                        }
                    }
                    else { ThemeTestData.Error(result, change == "binding" ? "InvalidPlayerPresentationBinding" : "ThemeAssetIdentityMismatch"); }
                    Assert.That(resolver.Last.IsValid, Is.False); Assert.That(previous.IsValid, Is.True);
                    Assert.That(instance.activeSelf, Is.False); Assert.That(prefab != null && catalog != null, Is.True);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance); UnityEngine.Object.DestroyImmediate(anchor);
                UnityEngine.Object.DestroyImmediate(prefab); UnityEngine.Object.DestroyImmediate(catalog); UnityEngine.Object.DestroyImmediate(text);
            }
        }
    }
}
