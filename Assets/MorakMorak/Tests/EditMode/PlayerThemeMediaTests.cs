using System;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerThemeMediaTests
    {
        private const string AssetsRoot = "Assets/MorakMorak/Art/ThemeMedia/";
        private sealed class Audio : IUnityPresentationFeedbackFactory
        {
            internal int Plays, Releases;
            internal AudioClip LastClip;
            internal bool ThrowOnPlay;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            {
                Assert.That(clip != null, Is.True);
                LastClip = clip;
                return FeatureValidationResult<IUnityPresentationFeedback>.Success(new Lease(this));
            }
            private sealed class Lease : IUnityPresentationFeedback
            {
                private readonly Audio _owner;
                private bool _closed;
                internal Lease(Audio owner) { _owner = owner; }
                public bool IsValid { get { return !_closed; } }
                public void Play() { _owner.Plays++; if (_owner.ThrowOnPlay) { throw new InvalidOperationException("AudioFailure"); } }
                public void Dispose() { if (!_closed) { _closed = true; _owner.Releases++; } }
            }
        }
        private sealed class View : IPlayerGameplayView
        {
            public void Render(GameplayQuerySnapshot query, bool running) { }
            public void SetPressed(string action) { }
            public void ShowSuccess(string action, ExactValue amount) { }
            public void ShowDiagnostic(FeatureDiagnostic diagnostic) { }
            public void CancelFeedback() { }
        }
        private static ThemeAssetCatalog[] Catalogs()
        {
            return new[] { AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(AssetsRoot + "warm-catalog.asset"),
                AssetDatabase.LoadAssetAtPath<ThemeAssetCatalog>(AssetsRoot + "cool-catalog.asset") };
        }
        private static TextAsset[] Definitions()
        {
            return new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(AssetsRoot + "theme-0001.json"),
                AssetDatabase.LoadAssetAtPath<TextAsset>(AssetsRoot + "theme-0002.json") };
        }
        private static FeatureValidationResult<PlayerThemeMedia> Prepare(ProductDomainTestData run, Audio audio, string selection = "warm")
        {
            return PlayerThemeMediaLoader.Prepare(run.Product,
                AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/" + selection + ".json"), Definitions(), Catalogs(), audio);
        }
        private static GameSessionResult Gesture(PlayerGameplayController controller, string action)
        {
            controller.Down(1, 0, 0, action);
            return controller.Up(1, 0, 0, action);
        }

        [TestCase("warm", "warm-star.png")]
        [TestCase("cool", "cool-medal.png")]
        public void ActualAssets_TwoThemesResolveTheirOwnSpriteAndAudio(string selection, string iconFile)
        {
            using (var run = new ProductDomainTestData())
            {
                var audio = new Audio();
                using (var media = GameplayModelTestData.Valid(Prepare(run, audio, selection)))
                {
                    Assert.That(media.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(AssetsRoot + iconFile)));
                    Assert.That(media.Icon != null, Is.True);
                    Assert.That(media.IsValid, Is.True);
                    GameSessionTestData.Success(run.TapAt(0));
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, run.Current.Gameplay.State.Stamp), Is.True);
                    Assert.That(audio.Plays, Is.EqualTo(1));
                    Assert.That(audio.LastClip, Is.SameAs(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetsRoot + selection + "-click.ogg")));
                }
                Assert.That(audio.Releases, Is.EqualTo(1));
                Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(AssetsRoot + iconFile) != null, Is.True);
                Assert.That(Catalogs()[0] != null && Catalogs()[1] != null, Is.True);
            }
        }

        [Test]
        public void ActualController_OnlyPublishedTapPlaysAndBlockedPurchaseDuplicateAndLateInputDoNot()
        {
            using (var run = new ProductDomainTestData())
            {
                var audio = new Audio();
                using (var media = GameplayModelTestData.Valid(Prepare(run, audio)))
                {
                    var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, new View(), media);
                    try
                    {
                        GameSessionTestData.Success(Gesture(controller, PlayerPointerModel.TapAction));
                        var stamp = run.Current.Gameplay.State.Stamp;
                        Assert.That(audio.Plays, Is.EqualTo(1));
                        Assert.That(controller.Up(1, 0, 0, PlayerPointerModel.TapAction), Is.Null);
                        Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, stamp), Is.False);
                        Assert.That(media.PublishedSuccess("automation-0001", stamp), Is.False);
                        GameSessionTestData.Error(Gesture(controller, "automation-0001"), "InsufficientResource");
                        controller.SetBlocked(true);
                        Assert.That(Gesture(controller, PlayerPointerModel.TapAction), Is.Null);
                        controller.SetBlocked(false);
                        controller.Down(1, 0, 0, PlayerPointerModel.TapAction); controller.ResetInput();
                        Assert.That(controller.Up(1, 0, 0, PlayerPointerModel.TapAction), Is.Null);
                        Assert.That(audio.Plays, Is.EqualTo(1));
                        Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                        for (int index = 0; index < 9; index++) { GameSessionTestData.Success(Gesture(controller, PlayerPointerModel.TapAction)); }
                        Assert.That(audio.Plays, Is.EqualTo(10));
                        GameSessionTestData.Success(Gesture(controller, "automation-0001"));
                        Assert.That(audio.Plays, Is.EqualTo(10)); // A successful purchase has a fresh stamp but no action-sound role.
                        Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.Zero));
                        Assert.That(run.Current.Gameplay.State.Automations[0].Owned.ToString(), Is.EqualTo("1"));
                    }
                    finally { controller.Dispose(); }
                    Assert.That(audio.Releases, Is.EqualTo(10));
                    media.Dispose();
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, run.Current.Gameplay.State.Stamp), Is.False);
                }
            }
        }

        [Test]
        public void ForeignExecutionAndOldRevision_CannotTriggerFeedback()
        {
            using (var run = new ProductDomainTestData())
            {
                var audio = new Audio();
                using (var media = GameplayModelTestData.Valid(Prepare(run, audio)))
                {
                    var stamp = run.Current.Gameplay.State.Stamp;
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, stamp), Is.False);
                    var foreign = new GameplayStamp(new GameplayStamp.Scope(), stamp.Evaluation, stamp.DefinitionIdentity, 100);
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, foreign), Is.False);
                    Assert.That(audio.Plays, Is.Zero);
                }
            }
        }

        [Test]
        public void FeedbackException_ConsumesStampAndPreservesThePublishedTap()
        {
            using (var run = new ProductDomainTestData())
            {
                var audio = new Audio { ThrowOnPlay = true };
                using (var media = GameplayModelTestData.Valid(Prepare(run, audio)))
                using (var controller = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, new View(), media))
                {
                    GameSessionTestData.Success(Gesture(controller, PlayerPointerModel.TapAction));
                    Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
                    Assert.That(controller.LastDiagnostic.Code, Is.EqualTo("PlayerSuccessFeedbackFailed"));
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, run.Current.Gameplay.State.Stamp), Is.False);
                    Assert.That(audio.Plays, Is.EqualTo(1));
                    Assert.That(audio.Releases, Is.EqualTo(1));
                }
            }
        }

        [TestCase("off")]
        [TestCase("configured")]
        public void NeutralOrUndeclaredMedia_DoesNotRequireAudioAndDoesNotPlay(string selection)
        {
            using (var run = new ProductDomainTestData())
            {
                TextAsset selected = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/" + selection + ".json");
                var original = new[] { AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Themes/theme-0001.json") };
                using (var media = GameplayModelTestData.Valid(PlayerThemeMediaLoader.Prepare(run.Product, selected, original, new ThemeAssetCatalog[0], null)))
                {
                    Assert.That(media.Icon, Is.Null);
                    GameSessionTestData.Success(run.TapAt(0));
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, run.Current.Gameplay.State.Stamp), Is.False);
                }
            }
        }

        [Test]
        public void DeclaredMedia_MissingCatalogOrAudioOutputIsAnError()
        {
            using (var run = new ProductDomainTestData())
            {
                ConfigurationTestData.Error(Prepare(run, null), "MissingPlayerThemeAudioOutput");
                var selection = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MorakMorak/Authoring/Selections/warm.json");
                ConfigurationTestData.Error(PlayerThemeMediaLoader.Prepare(run.Product, selection, Definitions(), new ThemeAssetCatalog[0], new Audio()), "MissingUnityThemeCatalog");
            }
        }

        [Test]
        public void NoSelectionOverride_PreservesTheProductsInitialThemeOff()
        {
            using (var run = new ProductDomainTestData())
            using (var media = GameplayModelTestData.Valid(PlayerThemeMediaLoader.Prepare(run.Product, null, Definitions(), Catalogs(), null)))
            {
                Assert.That(media.Icon, Is.Null);
                Assert.That(run.Product.Definition.PresentationSelection.Mode, Is.EqualTo(ThemeSelectionMode.Off));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DestroyedBorrowedAsset_InvalidatesLeaseWithoutDestroyingTheOtherOriginal(bool destroySprite)
        {
            var data = new GameplayModelTestData();
            var texture = new Texture2D(2, 2);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
            var clip = AudioClip.Create("isolated-media-test", 16, 1, 44100, false);
            var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalog>();
            try
            {
                catalog.Configure("theme-0001", new[] {
                    new ThemeAssetCatalog.Entry("request-icon", ThemeRoleKind.Sprite, sprite),
                    new ThemeAssetCatalog.Entry("request-sound", ThemeRoleKind.Audio, clip) });
                var input = ThemeTestData.Definition();
                ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "request-icon"),
                    ThemeTestData.Role("action-sound", "audio", "request-sound"));
                var theme = GameplayModelTestData.Valid(new ThemeDefinitionValidator(data.Catalog).Validate(input));
                var audio = new Audio();
                using (var media = GameplayModelTestData.Valid(PlayerThemeMedia.Prepare(theme, new[] { catalog }, audio, data.Stamp)))
                {
                    if (destroySprite) { UnityEngine.Object.DestroyImmediate(sprite); }
                    else { UnityEngine.Object.DestroyImmediate(clip); }
                    Assert.That(media.IsValid, Is.False);
                    Assert.That(media.PublishedSuccess(PlayerPointerModel.TapAction, data.At(1)), Is.False);
                    Assert.That(audio.Plays, Is.Zero);
                }
                Assert.That(destroySprite ? clip != null : sprite != null, Is.True);
                Assert.That(texture != null && catalog != null, Is.True);
            }
            finally
            {
                if (sprite != null) { UnityEngine.Object.DestroyImmediate(sprite); }
                if (clip != null) { UnityEngine.Object.DestroyImmediate(clip); }
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void AuthoredSlot_RebindRestoresNewIconAfterOldViewDisposal()
        {
            using (var run = new ProductDomainTestData())
            using (var warm = GameplayModelTestData.Valid(Prepare(run, new Audio(), "warm")))
            using (var cool = GameplayModelTestData.Valid(Prepare(run, new Audio(), "cool")))
            {
                var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml").CloneTree();
                var oldView = new PlayerGameplayView(tree, run.Product.Definition.Policy, warm);
                using (var oldController = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, oldView, warm))
                {
                    oldView.Activate(oldController);
                    using (var newView = new PlayerGameplayView(tree, run.Product.Definition.Policy, cool))
                    using (var newController = new PlayerGameplayController(run.Product.Binding, run.Product, run.Product.Definition.Policy, newView, cool))
                    {
                        oldController.Dispose(); oldView.Dispose();
                        newView.Activate(newController);
                        Assert.That(newView.DecorationSlot.Q<Image>("player-action-icon").sprite, Is.SameAs(cool.Icon));
                    }
                }
                Assert.That(tree.Q<Image>("player-action-icon").sprite, Is.Null);
            }
        }
    }
}
