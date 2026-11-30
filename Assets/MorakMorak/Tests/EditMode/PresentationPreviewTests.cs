using System;
using System.Collections.Generic;
using System.Reflection;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationPreviewTests
    {
        [TestCase("game-0001", "warm", "Warm", true)]
        [TestCase("game-0001", "cool", "Cool", true)]
        [TestCase("game-0001", "off", "MorakMorak", true)]
        [TestCase("game-0001", "configured", "Warm", true)]
        [TestCase("game-0002", "warm", "Warm", false)]
        [TestCase("game-0002", "cool", "Cool", false)]
        [TestCase("game-0002", "off", "MorakMorak", false)]
        [TestCase("game-0002", "configured", "Warm", false)]
        public void ActualSupply_CommonControllerAndUnityView_ShowIndependentMatrix(string game, string selection, string title, bool resource)
        {
            using (Harness h = new Harness())
            {
                h.Load(game, selection);
                Assert.That(h.Host.childCount, Is.Zero);
                AppliedPresentationComposition applied = h.Apply();
                Assert.That(h.Host.Q<Label>("morak-title").text, Is.EqualTo(title));
                Assert.That(h.Host.Q<Label>("morak-title").enableRichText, Is.False);
                Assert.That(h.Host.Q<Button>("morak-action").text, Is.EqualTo(selection == "cool" ? "요청 실행" : "실행 요청"));
                Assert.That(applied.Configuration.Candidate.Configuration.Features["feature-0005"].Requested, Is.EqualTo(resource));
                Assert.That(applied.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
                Assert.That(applied.Configuration.Availability.Features["feature-0006"].IsAvailable, Is.False);
                Assert.That(h.Host.Q<Label>("morak-availability").text, Does.Contain("미구현"));
                Assert.That(h.Controller.Start().IsValid, Is.True);
                h.Views.RefreshInput();
                Assert.That(h.Host.Q<Button>("morak-action").enabledSelf, Is.False);
                ThemeTestData.Error(h.Views.RequestAction(), "PresentationInputUnavailable");
                Assert.That(h.Callbacks, Is.Zero);
                Color32 expected = selection == "cool" ? new Color32(234, 244, 255, 255) : selection == "off" ? new Color32(32, 36, 43, 255) : new Color32(255, 244, 230, 255);
                Assert.That((Color32)h.Host.Q<VisualElement>("morak-preview").style.backgroundColor.value, Is.EqualTo(expected));
                Color32 foreground = selection == "cool" ? new Color32(20, 44, 70, 255) : selection == "off" ? new Color32(255, 255, 255, 255) : new Color32(59, 36, 20, 255);
                Color32 accent = selection == "cool" ? new Color32(140, 188, 230, 255) : selection == "off" ? new Color32(51, 65, 85, 255) : new Color32(230, 161, 92, 255);
                Assert.That((Color32)h.Host.Q<Label>("morak-title").style.color.value, Is.EqualTo(foreground));
                Assert.That((Color32)h.Host.Q<Button>("morak-action").style.backgroundColor.value, Is.EqualTo(accent));
            }
        }

        [Test]
        public void WarmCoolOff_PreserveBehaviorAndHideStagingUntilPublication()
        {
            using (Harness h = new Harness())
            {
                h.Load();
                h.Apply();
                VisualElement old = h.Host.Q<VisualElement>("morak-preview");
                foreach (string selection in new[]{"cool", "off", "warm"})
                {
                    Assert.That(h.Controller.Workspace.SelectTheme(selection).IsValid, Is.True);
                    FeatureValidationResult<PreparedPresentationComposition> prepared = h.Controller.Workspace.Prepare(ConfigurationRestoreContext.NewGame());
                    Assert.That(prepared.IsValid, Is.True);
                    Assert.That(h.Host.childCount, Is.EqualTo(2));
                    Assert.That(old.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                    VisualElement candidate = h.Host[1];
                    Assert.That(candidate.style.display.value, Is.EqualTo(DisplayStyle.None));
                    Assert.That(candidate.Q<Button>("morak-action").enabledSelf, Is.False);
                    Assert.That(h.Controller.Workspace.Apply(prepared.Value).IsValid, Is.True);
                    Assert.That(old.parent, Is.Null);
                    Assert.That(h.Host.childCount, Is.EqualTo(1));
                    Assert.That(h.Controller.Workspace.Current.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
                    Assert.That(h.Callbacks, Is.Zero);
                    old = candidate;
                }
            }
        }

        [TestCase("game-0001", 1)]
        [TestCase("game-0002", 0)]
        public void IsolatedTestingSupport_UsesSameAdapterAndCurrentExecutionGate(string game, int callbacks)
        {
            using (Harness h = new Harness(true))
            {
                h.Load(game, "cool", true);
                AppliedPresentationComposition root = h.Apply();
                Assert.That(h.Views.RequestAction().IsValid, Is.False); // Not Running yet.
                Assert.That(h.Controller.Start().IsValid, Is.True);
                for (int index = 0; index < 4; index++)
                {
                    h.Views.RefreshInput();
                }

                Assert.That(h.Views.RequestAction().IsValid, Is.EqualTo(callbacks == 1));
                Assert.That(h.Callbacks, Is.EqualTo(callbacks));
                Assert.That(h.Quantity, Is.EqualTo(7 + callbacks));
                Assert.That(root.Configuration.Availability.IsTestSupport, Is.True);
                Assert.That(h.Package.Configurations[game].Support, Is.Empty);
                ThemeTestData.Error(h.Controller.ApplyDraft(), "LiveConfigurationChangeNotSupported");
                Assert.That(h.Controller.Workspace.Current, Is.SameAs(root));
            }
        }

        [Test]
        public void ButtonSubscription_RepeatedRefreshAndReplacement_DoNotDuplicateOrRetainCallbacks()
        {
            using (Harness h = new Harness(true))
            {
                h.Load(testing: true);
                h.Apply();
                Button old = h.Host.Q<Button>("morak-action");
                h.Controller.Workspace.SelectTheme("cool");
                h.Apply();
                Button current = h.Host.Q<Button>("morak-action");
                h.Controller.Start();
                for (int index = 0; index < 4; index++)
                {
                    h.Views.RefreshInput();
                }

                InvokeRegisteredClick(old);
                Assert.That(h.Callbacks, Is.Zero);
                InvokeRegisteredClick(current);
                Assert.That(h.Callbacks, Is.EqualTo(1));
                h.Controller.Dispose();
                InvokeRegisteredClick(current);
                Assert.That(h.Callbacks, Is.EqualTo(1));
                Assert.That(h.Host.childCount, Is.Zero);
            }
        }

        [Test]
        public void PreviewRequests_RejectOldPlanAndForeignAvailabilityEvenWhenRevisionsMatch()
        {
            using (Harness h = new Harness(true))
            {
                h.Load(testing: true);
                AppliedPresentationComposition before = h.Apply();
                h.Controller.Workspace.SelectTheme("cool");
                AppliedPresentationComposition current = h.Apply();
                h.Controller.Start();
                ThemeTestData.Error(h.Controller.Request(before.Plan, before.Configuration.Availability), "StalePresentationEvaluation");
                ThemeTestData.Error(h.Controller.Request(current.Plan, before.Configuration.Availability), "StalePresentationEvaluation");
                Assert.That(h.Controller.CanRequest(before.Plan, current.Configuration.Availability), Is.False);
                Assert.That(h.Callbacks, Is.Zero);
            }
        }

        [TestCase("json")]
        [TestCase("selection")]
        [TestCase("io")]
        [TestCase("cancel")]
        public void InvalidInputOrCancel_PreservesVisibleCurrentAndFeatureTruth(string fault)
        {
            using (Harness h = new Harness())
            {
                h.Load();
                AppliedPresentationComposition before = h.Apply();
                VisualElement visible = h.Host[0];
                if (fault == "json")
                {
                    h.Controller.Workspace.Edit("{");
                    Assert.That(h.Controller.ApplyDraft().IsValid, Is.False);
                }

                if (fault == "selection")
                {
                    Assert.That(h.Controller.Workspace.SelectTheme("unknown").IsValid, Is.False);
                }

                if (fault == "io")
                {
                    PresentationPackageTestData source = new PresentationPackageTestData(true);
                    source.FailPath = source.Entries[0].PayloadPath;
                    Assert.That(h.Controller.Workspace.LoadAndSelect(source, "game-0001").IsValid, Is.False);
                }

                if (fault == "cancel")
                {
                    h.Controller.Workspace.SelectTheme("cool");
                    Assert.That(h.Controller.Workspace.Prepare(ConfigurationRestoreContext.NewGame()).IsValid, Is.True);
                    Assert.That(h.Controller.Workspace.Cancel().IsValid, Is.True);
                }

                Assert.That(h.Controller.Workspace.Current, Is.SameAs(before));
                Assert.That(h.Host.childCount, Is.EqualTo(1));
                Assert.That(h.Host[0], Is.SameAs(visible));
                Assert.That(visible.Q<Label>("morak-title").text, Is.EqualTo("Warm"));
                Assert.That(before.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
                Assert.That(h.Callbacks, Is.Zero);
                Assert.That(h.Quantity, Is.EqualTo(7));
            }
        }

        [Test]
        public void UnassignedConfigured_IsNeutralWithNoticeAndDoesNotTurnOffRequestedFeature()
        {
            using (Harness h = new Harness())
            {
                PresentationPackageTestData source = new PresentationPackageTestData(true);
                source.Entries.RemoveAll(entry => entry.Kind == PresentationDocumentKind.Theme || entry.Kind == PresentationDocumentKind.Selection && (entry.Key == "warm" || entry.Key == "cool"));
                Assert.That(h.Controller.Workspace.LoadAndSelect(source, "game-0001", "configured").IsValid, Is.True);
                AppliedPresentationComposition applied = h.Apply();
                Assert.That(applied.Plan.State, Is.EqualTo(ThemePresentationState.NeutralUnassigned));
                Assert.That(applied.Plan.Notice.Code, Is.EqualTo("ThemeUnassigned"));
                Assert.That(h.Host.Q<Label>("morak-title").text, Is.EqualTo("MorakMorak"));
                Assert.That(applied.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
            }
        }

        [TestCase("missing-role")]
        [TestCase("wrong-kind")]
        [TestCase("missing-color")]
        public void MalformedTypedRoles_AreRejectedBeforeStagingWithoutNeutralFallback(string fault)
        {
            using (Harness h = new Harness())
            {
                h.Load();
                AppliedPresentationComposition current = h.Apply();
                List<ThemeRoleValue> roles = new List<ThemeRoleValue>(current.Plan.Theme.Roles.Values);
                roles.RemoveAll(role => role.Key == "title");
                if (fault == "wrong-kind")
                {
                    roles.Add(new ThemeRoleValue("title", ThemeRoleKind.Audio, "tone"));
                }

                if (fault == "missing-color")
                {
                    roles.Add(current.Plan.Theme.Roles["title"]);
                    roles.RemoveAll(role => role.Key == "background");
                    roles.Add(new ThemeRoleValue("background", ThemeRoleKind.Color, "#000000FF"));
                }

                DerivedPresentationSnapshot invalid = WithTheme(current.Plan, new ThemeDefinitionSnapshot(1, "theme-0001", 1, roles));
                ThemeTestData.Error(PresentationDisplayPlan.Create(invalid), "InvalidPresentationRole");
                Assert.That(h.Host.childCount, Is.EqualTo(1));
                Assert.That(h.Controller.Workspace.Current, Is.SameAs(current));
            }
        }

        [Test]
        public void PlainTextMapping_DoesNotInterpretMarkupAndNoThemeNameSwitchExistsInView()
        {
            using (Harness h = new Harness())
            {
                h.Load();
                AppliedPresentationComposition current = h.Apply();
                List<ThemeRoleValue> roles = new List<ThemeRoleValue>(current.Plan.Theme.Roles.Values);
                roles.RemoveAll(role => role.Key == "title");
                roles.Add(new ThemeRoleValue("title", ThemeRoleKind.Text, "<b>Custom</b>\nTitle"));
                DerivedPresentationSnapshot plan = WithTheme(current.Plan, new ThemeDefinitionSnapshot(1, "theme-0001", 2, roles));
                IPreparedThemeAssets assets = new UnityThemeAssetResolver(new ThemeAssetCatalog[0]).Prepare(plan.Theme).Value;
                try
                {
                    IPreparedPresentationView view = h.Views.Prepare(plan, assets, current.Configuration.Availability).Value;
                    Assert.That(view, Is.Not.Null);
                    Assert.That(h.Host[1].Q<Label>("morak-title").text, Is.EqualTo("<b>Custom</b>\nTitle"));
                    Assert.That(h.Host[1].Q<Label>("morak-title").enableRichText, Is.False);
                    view.Dispose();
                    Assert.That(h.Host[0].Q<Label>("morak-title").text, Is.EqualTo("Warm"));
                }
                finally
                {
                    assets.Dispose();
                }
            }
        }

        [TestCase("icon")]
        [TestCase("sound")]
        [TestCase("catalog")]
        public void OptionalUnityReferences_DestroyedObjectsInvalidateViewWithoutDestroyingSharedAssets(string destroy)
        {
            using (OptionalView h = new OptionalView())
            {
                Assert.That(h.View.IsValid, Is.True);
                Assert.That(h.Host.Q<Image>("morak-icon").sprite, Is.SameAs(h.Sprite));
                if (destroy == "icon")
                {
                    Object.DestroyImmediate(h.Sprite);
                }

                if (destroy == "sound")
                {
                    Object.DestroyImmediate(h.Clip);
                }

                if (destroy == "catalog")
                {
                    Object.DestroyImmediate(h.Catalog);
                }

                Assert.That(h.View.IsValid, Is.False);
                Assert.That(h.Factory.RequestAction().IsValid, Is.False);
                Assert.That(h.Requests, Is.Zero);
                h.View.Dispose();
                h.View.Dispose();
                Assert.That(h.Feedback.Last.Disposals, Is.EqualTo(1));
                Assert.That(h.Texture != null, Is.True);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Feedback_PlaysOnlyAfterAcceptedRequestAndItsFailureNeverRetriesExecution(bool reject)
        {
            using (OptionalView h = new OptionalView())
            {
                Assert.That(h.View.Publish().IsValid, Is.True);
                h.Reject = reject;
                h.Feedback.Last.Throw = true;
                Assert.That(h.Factory.RequestAction().IsValid, Is.EqualTo(!reject));
                Assert.That(h.Requests, Is.EqualTo(1));
                Assert.That(h.Feedback.Last.Plays, Is.EqualTo(reject ? 0 : 1));
                if (!reject)
                {
                    Assert.That(h.Factory.LastError.Code, Is.EqualTo("PresentationFeedbackFailed"));
                }

                h.View.Dispose();
                Assert.That(h.Clip != null, Is.True);
                Assert.That(h.Sprite != null, Is.True);
            }
        }

        [TestCase("request")]
        [TestCase("feedback")]
        public void InputReentry_DoesNotDispatchTwiceAndGuardResets(string phase)
        {
            using (OptionalView h = new OptionalView())
            {
                h.View.Publish();
                Action reenter = () => ThemeTestData.Error(h.Factory.RequestAction(), "PresentationInputInProgress");
                if (phase == "request")
                {
                    h.BeforeRequest = reenter;
                }
                else
                {
                    h.Feedback.Last.BeforePlay = reenter;
                }

                Assert.That(h.Factory.RequestAction().IsValid, Is.True);
                Assert.That(h.Requests, Is.EqualTo(1));
                Assert.That(h.Factory.RequestAction().IsValid, Is.True);
                Assert.That(h.Requests, Is.EqualTo(2));
            }
        }

        [Test]
        public void FeedbackLeaseReuseAndMissingFeedback_AreRejectedWithoutReleasingCurrent()
        {
            using (OptionalView h = new OptionalView())
            {
                h.View.Publish();
                Feedback active = h.Feedback.Last;
                h.Feedback.Borrow = active;
                ThemeTestData.Error(h.Factory.Prepare(h.Plan, h.Assets, h.Availability), "PresentationFeedbackReuseNotAllowed");
                Assert.That(active.Disposals, Is.Zero);
                Assert.That(h.Host.childCount, Is.EqualTo(1));
                using (UnityPresentationViewFactory noFeedback = new UnityPresentationViewFactory(new VisualElement(), (p, a) => false, h.Request))
                {
                    ThemeTestData.Error(noFeedback.Prepare(h.Plan, h.Assets, h.Availability), "MissingPresentationFeedback");
                }

                Assert.That(h.View.IsValid, Is.True);
            }
        }

        [Test]
        public void DisposedAssetsAndForeignEvaluation_PreventPublicationAndKeepCurrent()
        {
            using (Harness h = new Harness())
            {
                h.Load();
                AppliedPresentationComposition current = h.Apply();
                IPreparedThemeAssets assets = new UnityThemeAssetResolver(new ThemeAssetCatalog[0]).Prepare(current.Plan.Theme).Value;
                try
                {
                    FeatureConfigurationSnapshot other = h.Package.Configurations["game-0002"];
                    FeatureAvailabilitySnapshot foreign = new FeatureAvailabilityEvaluator().Evaluate(other, h.Package.Graph, new FeatureEvaluationStamp.Scope(), 1).Value;
                    ThemeTestData.Error(h.Views.Prepare(current.Plan, assets, foreign), "PresentationEvaluationMismatch");
                    IPreparedPresentationView pending = h.Views.Prepare(current.Plan, assets, current.Configuration.Availability).Value;
                    assets.Dispose();
                    ThemeTestData.Error(pending.Publish(), "InvalidPresentationPublication");
                    pending.Dispose();
                    Assert.That(h.Host.childCount, Is.EqualTo(1));
                    Assert.That(current.IsValid, Is.True);
                }
                finally
                {
                    assets.Dispose();
                }
            }
        }

        [Test]
        public void NativeFeedbackWithoutSource_RejectsBeforePlaybackAndCreatesNoObjects()
        {
            using (AudioSourcePresentationFeedback feedback = new AudioSourcePresentationFeedback(null))
            {
                ThemeTestData.Error(feedback.Prepare(null), "InvalidPresentationAudio");
            }
        }

        private static void InvokeRegisteredClick(Button button)
        {
            // Exercise subscription dispatch, not actual pointer/panel delivery or visual success.
            MethodInfo invoke = typeof(Clickable).GetMethod("Invoke", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(invoke, Is.Not.Null);
            invoke.Invoke(button.clickable, new object[]{null});
        }

        private static DerivedPresentationSnapshot WithTheme(DerivedPresentationSnapshot basis, ThemeDefinitionSnapshot theme)
        {
            return new DerivedPresentationSnapshot(basis.Configuration, basis.Selection, ThemePresentationState.Themed, theme, theme.ThemeId, null);
        }

        private sealed class Harness : IDisposable
        {
            internal readonly VisualElement Host = new VisualElement();
            internal readonly UnityPresentationViewFactory Views;
            internal readonly PresentationPreviewController Controller;
            internal PreparedPresentationPackage Package;
            internal int Callbacks, Quantity = 7;
            internal Harness(bool testing = false)
            {
                Views = new UnityPresentationViewFactory(Host, (p, a) => Controller != null && Controller.CanRequest(p, a), (p, a) => Controller.Request(p, a));
                Controller = new PresentationPreviewController(new ConfigurationJsonCodec(), new PresentationDataCodec(), new UnityThemeAssetResolver(new ThemeAssetCatalog[0]), Views, testing ? (Action)(() =>
                {
                    Callbacks++;
                    Quantity++;
                }

                ) : null, testing);
            }

            internal void Load(string game = "game-0001", string selection = "warm", bool testing = false)
            {
                FeatureValidationResult<PresentationCompositionDraft> result = Controller.Workspace.LoadAndSelect(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot()), game, selection);
                Assert.That(result.IsValid, Is.True);
                Package = result.Value.Package;
                if (testing)
                {
                    FeatureSupportInput support = new FeatureSupportInput(1, true, new[]{new FeatureSupportInput.Registration("feature-0005", "Test.Resource"), new FeatureSupportInput.Registration("feature-0006", "Test.Tap")});
                    Assert.That(Controller.Workspace.SelectForTesting(Package, game, selection, support).IsValid, Is.True);
                }
            }

            internal AppliedPresentationComposition Apply()
            {
                FeatureValidationResult<AppliedPresentationComposition> result = Controller.ApplyDraft();
                Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
                Views.RefreshInput();
                return result.Value;
            }

            public void Dispose()
            {
                Controller.Dispose();
                Views.Dispose();
            }
        }

        private sealed class OptionalView : IDisposable
        {
            internal readonly VisualElement Host = new VisualElement();
            internal readonly FeedbackFactory Feedback = new FeedbackFactory();
            internal readonly Texture2D Texture = new Texture2D(2, 2);
            internal readonly Sprite Sprite;
            internal readonly AudioClip Clip = AudioClip.Create("preview-test", 4, 1, 44100, false);
            internal readonly ThemeAssetCatalog Catalog = ScriptableObject.CreateInstance<ThemeAssetCatalog>();
            internal readonly DerivedPresentationSnapshot Plan;
            internal readonly FeatureAvailabilitySnapshot Availability;
            internal readonly IPreparedThemeAssets Assets;
            internal readonly UnityPresentationViewFactory Factory;
            internal readonly IPreparedPresentationView View;
            internal int Requests;
            internal bool Reject;
            internal Action BeforeRequest;
            internal OptionalView()
            {
                Sprite = Sprite.Create(Texture, new Rect(0, 0, 2, 2), Vector2.zero);
                FeatureCatalog catalog = ThemeTestData.Catalog();
                FeatureConfigurationSnapshot configuration = ThemeTestData.Configuration(catalog);
                Dictionary<string, object> definition = ThemeTestData.Definition();
                ThemeTestData.AddRoles(definition, ThemeTestData.Role("action-icon", "sprite", "request-icon"), ThemeTestData.Role("action-sound", "audio", "tone"));
                ThemeDefinitionSnapshot theme = new ThemeDefinitionValidator(catalog).Validate(definition).Value;
                Plan = new DerivedPresentationSnapshot(configuration, new ThemeSelectionSnapshot(1, ThemeSelectionMode.Configured, null, false), ThemePresentationState.Themed, theme, theme.ThemeId, null);
                // Use the reviewed real graph; this helper tests adapter dispatch, not permission evaluation.
                PreparedPresentationPackage package = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot())).Value;
                Availability = new FeatureAvailabilityEvaluator().Evaluate(configuration, package.Graph, new FeatureEvaluationStamp.Scope(), 1).Value;
                Catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("request-icon", ThemeRoleKind.Sprite, Sprite), new ThemeAssetCatalog.Entry("tone", ThemeRoleKind.Audio, Clip)});
                Assets = new UnityThemeAssetResolver(new[]{Catalog}).Prepare(theme).Value;
                Factory = new UnityPresentationViewFactory(Host, (p, a) => true, Request, Feedback);
                FeatureValidationResult<IPreparedPresentationView> result = Factory.Prepare(Plan, Assets, Availability);
                Assert.That(result.IsValid, Is.True);
                View = result.Value;
            }

            internal FeatureValidationResult<FeatureExecutionReceipt> Request(DerivedPresentationSnapshot plan, FeatureAvailabilitySnapshot availability)
            {
                Requests++;
                if (BeforeRequest != null)
                {
                    BeforeRequest();
                }

                return Reject ? FeatureValidationResult<FeatureExecutionReceipt>.Failure(new FeatureDiagnostic("FixtureRequestRejected", "request")) : FeatureValidationResult<FeatureExecutionReceipt>.Success(new FeatureExecutionReceipt(availability.Stamp, "feature-0006", null, null));
            }

            public void Dispose()
            {
                Factory.Dispose();
                Assets.Dispose();
                if (Sprite != null)
                {
                    Object.DestroyImmediate(Sprite);
                }

                if (Clip != null)
                {
                    Object.DestroyImmediate(Clip);
                }

                Object.DestroyImmediate(Texture);
                if (Catalog != null)
                {
                    Object.DestroyImmediate(Catalog);
                }
            }
        }

        private sealed class FeedbackFactory : IUnityPresentationFeedbackFactory
        {
            internal Feedback Last, Borrow;
            public FeatureValidationResult<IUnityPresentationFeedback> Prepare(AudioClip clip)
            {
                Last = Borrow ?? new Feedback();
                return FeatureValidationResult<IUnityPresentationFeedback>.Success(Last);
            }
        }

        private sealed class Feedback : IUnityPresentationFeedback
        {
            internal int Plays, Disposals;
            internal bool Throw;
            internal Action BeforePlay;
            public bool IsValid
            {
                get
                {
                    return Disposals == 0;
                }
            }

            public void Play()
            {
                Plays++;
                if (BeforePlay != null)
                {
                    BeforePlay();
                }

                if (Throw)
                {
                    throw new InvalidOperationException("feedback fixture");
                }
            }

            public void Dispose()
            {
                Disposals++;
            }
        }
    }
}
