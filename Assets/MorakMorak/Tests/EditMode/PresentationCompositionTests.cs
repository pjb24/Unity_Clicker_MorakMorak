using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationCompositionTests
    {
        [Test]
        public void NewerAppliedGeneration_CannotBeOverwrittenByOldPreparedGeneration()
        {
            using (Harness h = new Harness())
            {
                h.Select();
                PreparedPresentationComposition warm = h.Prepare();
                View oldView = h.Views.Last;
                h.Workspace.SelectTheme("cool");
                AppliedPresentationComposition cool = h.Apply(h.Prepare());
                ThemeTestData.Error(h.Workspace.Apply(warm), "StalePresentationCandidate");
                Assert.That(h.Workspace.Current, Is.SameAs(cool));
                Assert.That(h.Views.Active.Plan.Theme.ThemeId, Is.EqualTo("theme-0002"));
                Assert.That(oldView.Disposals, Is.EqualTo(1));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SupportScopeOrImplementationChange_RequiresANewSupportRevision(bool changeScope)
        {
            using (Harness h = new Harness(true))
            {
                h.Select("game-0001", true);
                AppliedPresentationComposition current = h.Apply(h.Prepare());
                if (changeScope)
                {
                    h.Select();
                }
                else
                {
                    FeatureSupportInput changed = new FeatureSupportInput(1, true, new[]{new FeatureSupportInput.Registration("feature-0005", "Test.ResourceChanged"), new FeatureSupportInput.Registration("feature-0006", "Test.Tap")});
                    Assert.That(h.Workspace.SelectForTesting(h.Package, "game-0001", "cool", changed).IsValid, Is.True);
                }

                FeatureValidationResult<PreparedPresentationComposition> result = h.Workspace.Prepare(ConfigurationRestoreContext.NewGame());
                ThemeTestData.Error(result, "ConfigurationRevisionConflict");
                Assert.That(result.Error.Field, Is.EqualTo("supportRevision"));
                Assert.That(h.Workspace.Current, Is.SameAs(current));
            }
        }

        [Test]
        public void ProductWorkspace_CannotAcceptTestingSupport()
        {
            using (Harness h = new Harness())
            {
                FeatureSupportInput testing = new FeatureSupportInput(1, true, new FeatureSupportInput.Registration[0]);
                ThemeTestData.Error(h.Workspace.SelectForTesting(h.Package, "game-0001", "warm", testing), "TestFeatureSupportNotAllowed");
                Assert.That(h.Workspace.Draft, Is.Null);
                Assert.That(h.Workspace.Current, Is.Null);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingOrUnknownRestoreContext_IsRejectedBeforeAnyPortPreparation(bool unknown)
        {
            using (Harness h = new Harness())
            {
                h.Select();
                ThemeTestData.Error(h.Workspace.Prepare(unknown ? ConfigurationRestoreContext.Unknown() : null), "CompatibilityReviewRequired");
                Assert.That(h.Assets.Last, Is.Null);
                Assert.That(h.Views.Last, Is.Null);
                Assert.That(h.Workspace.Current, Is.Null);
            }
        }

        [Test]
        public void Prepare_IsInactiveAndUsesOneConfigurationAvailabilityAndAssetBundle()
        {
            using (Harness h = new Harness())
            {
                h.Select();
                PreparedPresentationComposition candidate = h.Prepare();
                Assert.That(h.Workspace.Current, Is.Null);
                Assert.That(h.Views.Active, Is.Null);
                Assert.That(h.Views.Last.Plan, Is.SameAs(candidate.Plan));
                Assert.That(h.Views.Last.Availability, Is.SameAs(candidate.Availability));
                Assert.That(h.Views.Last.Assets, Is.SameAs(h.Assets.Last));
                AppliedPresentationComposition applied = h.Apply(candidate);
                Assert.That(applied.Plan.Configuration, Is.SameAs(applied.Configuration.Candidate.Configuration));
                Assert.That(applied.Configuration.Availability, Is.SameAs(h.Views.Active.Availability));
                Assert.That(h.Assets.Last.Disposals, Is.Zero);
                Assert.That(h.Workspace.Prepared, Is.Null);
                ThemeTestData.Error(h.Workspace.Apply(candidate), "StalePresentationCandidate");
                Assert.That(h.Views.Active.Disposals, Is.Zero);
            }
        }

        [TestCase("cool", "theme-0002")]
        [TestCase("off", null)]
        [TestCase("configured", "theme-0001")]
        public void ThemeSwap_PublishesBeforeReleasingOldAndPreservesRequests(string selection, string theme)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition before = h.Start();
                View oldView = h.Views.Active;
                Lease oldAssets = h.Assets.Last;
                Assert.That(h.Workspace.SelectTheme(selection).IsValid, Is.True);
                PreparedPresentationComposition candidate = h.Prepare();
                Assert.That(h.Workspace.Current, Is.SameAs(before));
                Assert.That(h.Views.Active, Is.SameAs(oldView));
                h.Views.BeforePublish = () =>
                {
                    Assert.That(oldAssets.Disposals, Is.Zero);
                    Assert.That(oldView.Disposals, Is.Zero);
                    Assert.That(h.Workspace.Current, Is.SameAs(before));
                }

                ;
                AppliedPresentationComposition after = h.Apply(candidate);
                Assert.That(after.Plan.Theme == null ? null : after.Plan.Theme.ThemeId, Is.EqualTo(theme));
                Assert.That(after.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
                Assert.That(after.Configuration.Availability.Features["feature-0006"].IsAvailable, Is.False);
                Assert.That(oldAssets.Disposals, Is.EqualTo(1));
                Assert.That(oldView.Disposals, Is.EqualTo(1));
                Assert.That(h.Views.Active.Disposals, Is.Zero);
                Assert.That(h.Workspace.ExecuteFeature(before, "feature-0006", () => Assert.Fail()), Has.Property("Error").Property("Code").EqualTo("StalePresentationEvaluation"));
            }
        }

        [Test]
        public void DraftEditingAndThemeChoice_PreserveEditedTextAndDoNotMutateApplied()
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition before = h.Start();
                string edited = h.Workspace.Draft.ConfigurationText.Replace("\"contentRevision\":1", "\"contentRevision\":2").Replace("\"requested\":true", "\"requested\":false");
                Assert.That(h.Workspace.Edit(edited).IsValid, Is.True);
                Assert.That(h.Workspace.SelectTheme("cool").IsValid, Is.True);
                Assert.That(h.Workspace.Draft.ConfigurationText, Is.EqualTo(edited));
                Assert.That(h.Workspace.Draft.IsEditedConfiguration, Is.True);
                Assert.That(before.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.True);
                AppliedPresentationComposition after = h.Apply(h.Prepare());
                Assert.That(after.Configuration.Candidate.Configuration.Revision.ContentRevision, Is.EqualTo(2));
                Assert.That(after.Configuration.Candidate.Configuration.Features["feature-0006"].Requested, Is.False);
                Assert.That(after.Plan.Theme.ThemeId, Is.EqualTo("theme-0002"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SameRevisionChangedBehavior_IsRejectedEvenWithoutPreviouslyAppliedRoot(bool alreadyApplied)
        {
            using (Harness h = new Harness())
            {
                h.Select();
                if (alreadyApplied)
                {
                    h.Apply(h.Prepare());
                }

                AppliedPresentationComposition before = h.Workspace.Current;
                h.Workspace.Edit(h.Workspace.Draft.ConfigurationText.Replace("\"requested\":true", "\"requested\":false"));
                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "ConfigurationRevisionConflict");
                Assert.That(h.Workspace.Current, Is.SameAs(before));
            }
        }

        [Test]
        public void FreshStagingWorkspace_CannotResetAppliedRevisionHistory()
        {
            using (Harness h = new Harness())
            {
                h.Start();
                h.Workspace.Edit(h.Workspace.Draft.ConfigurationText.Replace("\"contentRevision\":1", "\"contentRevision\":2"));
                AppliedPresentationComposition revision2 = h.Apply(h.Prepare());
                h.Select();
                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "StaleConfigurationRevision");
                Assert.That(h.Workspace.Current, Is.SameAs(revision2));
            }
        }

        [TestCase("cancel")]
        [TestCase("edit")]
        [TestCase("selection")]
        public void CandidateInvalidation_ReleasesOnlyAbandonedResourcesAndRejectsStaleCandidate(string action)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition before = h.Start();
                PreparedPresentationComposition candidate = h.Prepare();
                View abandoned = h.Views.Last;
                Lease assets = h.Assets.Last;
                string text = h.Workspace.Draft.ConfigurationText;
                if (action == "cancel")
                {
                    Assert.That(h.Workspace.Cancel().IsValid, Is.True);
                }

                if (action == "edit")
                {
                    Assert.That(h.Workspace.Edit(text).IsValid, Is.True);
                }

                if (action == "selection")
                {
                    Assert.That(h.Workspace.SelectTheme("cool").IsValid, Is.True);
                }

                ThemeTestData.Error(h.Workspace.Apply(candidate), "StalePresentationCandidate");
                Assert.That(h.Workspace.Current, Is.SameAs(before));
                Assert.That(h.Workspace.Draft.ConfigurationText, Is.EqualTo(text));
                Assert.That(abandoned.Disposals, Is.EqualTo(1));
                Assert.That(assets.Disposals, Is.EqualTo(1));
                Assert.That(h.Views.Active.Disposals, Is.Zero);
            }
        }

        [Test]
        public void ForeignOwner_CannotConsumeOrDisposeCandidate()
        {
            using (Harness a = new Harness())
                using (Harness b = new Harness())
                {
                    a.Select();
                    PreparedPresentationComposition candidate = a.Prepare();
                    ThemeTestData.Error(b.Workspace.Apply(candidate), "StalePresentationCandidate");
                    Assert.That(candidate.IsValid, Is.True);
                    Assert.That(a.Assets.Last.Disposals, Is.Zero);
                    a.Apply(candidate);
                }
        }

        [TestCase("io")]
        [TestCase("selection")]
        [TestCase("owner")]
        public void RejectedSourceSelection_PreservesDraftPreparedAndCurrent(string fault)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition current = h.Start();
                PreparedPresentationComposition prepared = h.Prepare();
                PresentationCompositionDraft draft = h.Workspace.Draft;
                if (fault == "io")
                {
                    PresentationPackageTestData source = new PresentationPackageTestData(true);
                    source.FailPath = source.Entries[0].PayloadPath;
                    Assert.That(h.Workspace.LoadAndSelect(source, "game-0001").IsValid, Is.False);
                }

                if (fault == "selection")
                {
                    ThemeTestData.Error(h.Workspace.SelectTheme("missing"), "UnknownPackageSelection");
                }

                if (fault == "owner")
                {
                    ThemeTestData.Error(h.Workspace.Select(h.Package, "game-0002"), "ConfigurationOwnerMismatch");
                }

                Assert.That(h.Workspace.Draft, Is.SameAs(draft));
                Assert.That(h.Workspace.Prepared, Is.SameAs(prepared));
                Assert.That(h.Workspace.Current, Is.SameAs(current));
            }
        }

        [TestCase("{")]
        [TestCase("owner")]
        public void RejectedEditedConfiguration_KeepsInputAndCurrent(string input)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition before = h.Start();
                string text = input == "owner" ? h.Workspace.Draft.ConfigurationText.Replace("game-0001", "game-0002") : input;
                h.Workspace.Edit(text);
                Assert.That(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()).IsValid, Is.False);
                Assert.That(h.Workspace.Current, Is.SameAs(before));
                Assert.That(h.Workspace.Draft.ConfigurationText, Is.EqualTo(text));
                Assert.That(h.Views.Active.Disposals, Is.Zero);
            }
        }

        [TestCase("asset")]
        [TestCase("view")]
        [TestCase("view-throw")]
        [TestCase("publish")]
        [TestCase("publish-throw")]
        [TestCase("invalid-asset")]
        [TestCase("invalid-view")]
        public void PreparationAndPublicationFailures_PreserveCurrentAndReleaseAttempt(string fault)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition before = h.Start();
                View active = h.Views.Active;
                Lease activeAssets = h.Assets.Last;
                h.Workspace.SelectTheme("cool");
                h.Assets.Fail = fault == "asset";
                h.Views.FailPrepare = fault == "view";
                h.Views.ThrowPrepare = fault == "view-throw";
                if (fault == "view-throw")
                {
                    Assert.Throws<InvalidOperationException>(() => h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()));
                }
                else if (fault == "asset" || fault == "view")
                {
                    Assert.That(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()).IsValid, Is.False);
                }
                else
                {
                    PreparedPresentationComposition candidate = h.Prepare();
                    h.Views.FailPublish = fault == "publish";
                    h.Views.ThrowPublish = fault == "publish-throw";
                    if (fault == "invalid-asset")
                    {
                        h.Assets.Last.Valid = false;
                    }

                    if (fault == "invalid-view")
                    {
                        h.Views.Last.Valid = false;
                    }

                    if (fault == "publish-throw")
                    {
                        Assert.Throws<InvalidOperationException>(() => h.Workspace.Apply(candidate));
                    }
                    else
                    {
                        Assert.That(h.Workspace.Apply(candidate).IsValid, Is.False);
                    }

                    Assert.That(h.Views.Last.Disposals, Is.EqualTo(1));
                }

                Assert.That(h.Workspace.Current, Is.SameAs(before));
                Assert.That(h.Views.Active, Is.SameAs(active));
                Assert.That(active.Disposals, Is.Zero);
                Assert.That(activeAssets.Disposals, Is.Zero);
                if (fault != "asset")
                {
                    Assert.That(h.Assets.Last.Disposals, Is.EqualTo(1));
                }

                Assert.That(h.Workspace.Draft.SelectionKey, Is.EqualTo("cool"));
                Assert.That(h.Workspace.Cancel().IsValid, Is.True); // Guard released on all exceptions.
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BorrowedCurrentPorts_AreRejectedWithoutDisposingCurrent(bool borrowView)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition current = h.Start();
                Lease assets = h.Assets.Last;
                View view = h.Views.Active;
                if (borrowView)
                {
                    h.Views.Borrow = view;
                }
                else
                {
                    h.Assets.Borrow = assets;
                }

                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), borrowView ? "PresentationViewReuseNotAllowed" : "PresentationAssetReuseNotAllowed");
                Assert.That(h.Workspace.Current, Is.SameAs(current));
                Assert.That(assets.Disposals, Is.Zero);
                Assert.That(view.Disposals, Is.Zero);
            }
        }

        [TestCase("prepare")]
        [TestCase("publish")]
        [TestCase("dispose")]
        public void PortCallbacks_CannotReenterCompositionMutation(string phase)
        {
            using (Harness h = new Harness())
            {
                h.Start();
                int attempts = 0;
                Action reenter = () =>
                {
                    attempts++;
                    ThemeTestData.Error(h.Workspace.Edit("{}"), "PresentationRequestInProgress");
                    ThemeTestData.Error(h.Workspace.Cancel(), "PresentationRequestInProgress");
                    Assert.Throws<InvalidOperationException>(() => h.Workspace.Dispose());
                }

                ;
                if (phase == "prepare")
                {
                    h.Views.BeforePrepare = reenter;
                }

                if (phase == "publish")
                {
                    h.Views.BeforePublish = reenter;
                }

                if (phase == "dispose")
                {
                    h.Views.Active.BeforeDispose = reenter;
                }

                h.Apply(h.Prepare());
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(h.Workspace.Current.IsValid, Is.True);
            }
        }

        [TestCase("off")]
        [TestCase("cool")]
        public void ThemeRevisionHistory_SurvivesInterveningOtherThemeOrOff(string between)
        {
            using (Harness h = new Harness())
            {
                PreparedPresentationPackage revision2 = ThemePackage(2, "Warm 2");
                h.Workspace.Select(revision2, "game-0001", "warm");
                h.Apply(h.Prepare());
                h.Workspace.SelectTheme(between);
                AppliedPresentationComposition current = h.Apply(h.Prepare());
                h.Select();
                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "StaleThemeRevision");
                Assert.That(h.Workspace.Current, Is.SameAs(current));
                h.Workspace.Select(ThemePackage(2, "conflict"), "game-0001", "warm");
                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "ThemeRevisionConflict");
                h.Workspace.Select(revision2, "game-0001", "warm");
                Assert.That(h.Apply(h.Prepare()).Plan.Theme.Roles["title"].Value, Is.EqualTo("Warm 2"));
            }
        }

        [Test]
        public void ExistingProgress_CannotBeDowngradedToNewGameToBypassCompatibility()
        {
            using (Harness h = new Harness())
            {
                h.Select();
                FeatureConfigurationWorkspace source = new FeatureConfigurationWorkspace(new ConfigurationJsonCodec());
                FeatureConfigurationSnapshot basis = h.Package.Configurations["game-0001"];
                PreparedFeatureConfiguration opened = source.Open(h.Workspace.Draft.ConfigurationText, basis.Items, h.Package.Catalog, h.Package.Graph, new FeatureSupportInput(1, false, basis.Support), 1).Value;
                AppliedFeatureConfiguration restored = source.Apply(opened, ConfigurationRestoreContext.NewGame()).Value;
                ConfigurationRestoreContext existing = ConfigurationRestoreContext.Existing(restored);
                h.Apply(h.Prepare(existing));
                h.Workspace.SelectTheme("cool");
                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "CompatibilityReviewRequired");
                h.Apply(h.Prepare(existing)); // A theme-only swap is still compatible.
                h.Workspace.Edit(h.Workspace.Draft.ConfigurationText.Replace("\"contentRevision\":1", "\"contentRevision\":2"));
                ThemeTestData.Error(h.Workspace.Prepare(existing), "CompatibilityReviewRequired");
                Assert.That(h.Workspace.Current.Plan.Theme.ThemeId, Is.EqualTo("theme-0002"));
            }
        }

        [TestCase("Running")]
        [TestCase("Suspended")]
        [TestCase("Closing")]
        public void LiveLifetime_RejectsApplyAndPrepareWithoutResettingOwner(string state)
        {
            using (Harness h = new Harness())
            {
                AppliedPresentationComposition current = h.Start();
                PreparedPresentationComposition pending = h.Prepare();
                h.Run();
                if (state != "Running")
                {
                    Assert.That(h.Workspace.Transition((ConfigurationLifetime)Enum.Parse(typeof(ConfigurationLifetime), state)).IsValid, Is.True);
                }

                ThemeTestData.Error(h.Workspace.Prepare(ConfigurationRestoreContext.NewGame()), "LiveConfigurationChangeNotSupported");
                ThemeTestData.Error(h.Workspace.Apply(pending), "LiveConfigurationChangeNotSupported");
                Assert.That(h.Workspace.Transition(ConfigurationLifetime.Editing).IsValid, Is.False);
                Assert.That(h.Workspace.Current, Is.SameAs(current));
                Assert.That(h.Workspace.Edit(h.Workspace.Draft.ConfigurationText).IsValid, Is.True);
            }
        }

        [TestCase(false, "game-0001", 0)]
        [TestCase(true, "game-0001", 1)]
        [TestCase(true, "game-0002", 0)]
        public void Execution_UsesExactAppliedAvailabilityAndIsolatedSupport(bool supported, string game, int expected)
        {
            using (Harness h = new Harness(supported))
            {
                h.Select(game, supported);
                AppliedPresentationComposition root = h.Apply(h.Prepare());
                h.Run();
                int callbacks = 0;
                FeatureValidationResult<FeatureExecutionReceipt> result = h.Workspace.ExecuteFeature(root, "feature-0006", () =>
                {
                    callbacks++;
                    ThemeTestData.Error(h.Workspace.ExecuteFeature(root, "feature-0006", () => callbacks++), "PresentationRequestInProgress");
                }

                );
                Assert.That(result.IsValid, Is.EqualTo(expected == 1));
                Assert.That(callbacks, Is.EqualTo(expected));
                Assert.That(h.Package.Configurations[game].Support, Is.Empty);
                if (expected == 1)
                {
                    Assert.Throws<InvalidOperationException>(() => h.Workspace.ExecuteFeature(root, "feature-0006", () =>
                    {
                        throw new InvalidOperationException();
                    }

                    ));
                    Assert.That(h.Workspace.ExecuteFeature(root, "feature-0006", () => callbacks++).IsValid, Is.True);
                    h.Views.Active.Valid = false;
                    ThemeTestData.Error(h.Workspace.ExecuteFeature(root, "feature-0006", () => callbacks++), "InvalidAppliedPresentation");
                    Assert.That(callbacks, Is.EqualTo(2));
                }
            }
        }

        [Test]
        public void InitializingApply_KeepsLifetimeAndClosedOwnerReleasesExactlyOnce()
        {
            Harness h = new Harness();
            h.Select();
            Assert.That(h.Workspace.Transition(ConfigurationLifetime.Initializing).IsValid, Is.True);
            h.Apply(h.Prepare());
            Assert.That(h.Workspace.Lifetime, Is.EqualTo(ConfigurationLifetime.Initializing));
            View current = h.Views.Active;
            Lease assets = h.Assets.Last;
            PreparedPresentationComposition pending = h.Prepare();
            View abandoned = h.Views.Last;
            Assert.That(h.Workspace.Transition(ConfigurationLifetime.Closed).IsValid, Is.True);
            h.Dispose();
            Assert.That(current.Disposals, Is.EqualTo(1));
            Assert.That(assets.Disposals, Is.EqualTo(1));
            Assert.That(abandoned.Disposals, Is.EqualTo(1));
            Assert.That(pending.IsValid, Is.False);
            Assert.That(h.Views.Active, Is.Null);
            ThemeTestData.Error(h.Workspace.SelectTheme("cool"), "PresentationCompositionClosed");
        }

        [Test]
        public void CleanupPortFailure_IsReportedSeparatelyAfterSuccessfulPublicationAndStillReleasesAssets()
        {
            using (Harness h = new Harness())
            {
                h.Start();
                h.Views.Active.ThrowDispose = true;
                Lease oldAssets = h.Assets.Last;
                h.Workspace.SelectTheme("cool");
                AppliedPresentationComposition after = h.Apply(h.Prepare());
                Assert.That(h.Workspace.Current, Is.SameAs(after));
                Assert.That(h.Views.Active.Plan, Is.SameAs(after.Plan));
                Assert.That(oldAssets.Disposals, Is.EqualTo(1));
                Assert.That(h.Workspace.CleanupError.Code, Is.EqualTo("PresentationCleanupFailed"));
                h.Workspace.Cancel();
                Assert.That(h.Workspace.CleanupError, Is.Not.Null);
            }
        }

        [Test]
        public void GenerationExhaustion_DoesNotWrapOrDiscardPendingState()
        {
            using (Harness h = new Harness())
            {
                h.Select();
                PreparedPresentationComposition candidate = h.Prepare();
                typeof(PresentationCompositionWorkspace).GetField("_generation", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(h.Workspace, int.MaxValue);
                ThemeTestData.Error(h.Workspace.SelectTheme("cool"), "PresentationGenerationExhausted");
                ThemeTestData.Error(h.Workspace.Edit("{}"), "PresentationGenerationExhausted");
                Assert.That(h.Workspace.Prepared, Is.SameAs(candidate));
                Assert.That(candidate.IsValid, Is.True);
            }
        }

        private static PreparedPresentationPackage ThemePackage(int revision, string title)
        {
            PresentationPackageTestData source = new PresentationPackageTestData(true);
            for (int index = 0; index < source.Entries.Count; index++)
            {
                PresentationPackageEntry entry = source.Entries[index];
                if (entry.Kind != PresentationDocumentKind.Theme || entry.Key != "theme-0001")
                {
                    continue;
                }

                string text = Encoding.UTF8.GetString(source.Payloads[entry.PayloadPath]);
                text = Regex.Replace(text, "\"themeRevision\"\\s*:\\s*1(?=\\s*[,}])", "\"themeRevision\":" + revision).Replace("Warm", title);
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                string hash = new PresentationDataCodec().Hash(bytes);
                source.Payloads[entry.PayloadPath] = bytes;
                source.Entries[index] = new PresentationPackageEntry(entry.Kind, entry.Key, entry.SourcePath, hash, entry.PayloadPath, hash);
            }

            FeatureValidationResult<PreparedPresentationPackage> loaded = new PresentationPackageLoader(new PresentationDataCodec()).Load(source);
            Assert.That(loaded.IsValid, Is.True);
            return loaded.Value;
        }

        private sealed class Harness : IDisposable
        {
            internal readonly Assets Assets = new Assets();
            internal readonly Views Views = new Views();
            internal readonly PresentationCompositionWorkspace Workspace;
            internal readonly PreparedPresentationPackage Package;
            internal Harness(bool testing = false)
            {
                Workspace = new PresentationCompositionWorkspace(new ConfigurationJsonCodec(), new PresentationDataCodec(), Assets, Views, testing);
                FeatureValidationResult<PreparedPresentationPackage> loaded = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot()));
                Assert.That(loaded.IsValid, Is.True);
                Package = loaded.Value;
            }

            internal void Select(string game = "game-0001", bool testing = false)
            {
                FeatureSupportInput support = new FeatureSupportInput(1, true, new[]{new FeatureSupportInput.Registration("feature-0005", "Test.Resource"), new FeatureSupportInput.Registration("feature-0006", "Test.Tap")});
                Assert.That((testing ? Workspace.SelectForTesting(Package, game, "warm", support) : Workspace.Select(Package, game, "warm")).IsValid, Is.True);
            }

            internal PreparedPresentationComposition Prepare(ConfigurationRestoreContext context = null)
            {
                FeatureValidationResult<PreparedPresentationComposition> result = Workspace.Prepare(context ?? ConfigurationRestoreContext.NewGame());
                Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
                return result.Value;
            }

            internal AppliedPresentationComposition Apply(PreparedPresentationComposition candidate)
            {
                FeatureValidationResult<AppliedPresentationComposition> result = Workspace.Apply(candidate);
                Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
                return result.Value;
            }

            internal AppliedPresentationComposition Start()
            {
                Select();
                return Apply(Prepare());
            }

            internal void Run()
            {
                if (Workspace.Lifetime == ConfigurationLifetime.Editing)
                {
                    Assert.That(Workspace.Transition(ConfigurationLifetime.Initializing).IsValid, Is.True);
                }

                Assert.That(Workspace.Transition(ConfigurationLifetime.Running).IsValid, Is.True);
            }

            public void Dispose()
            {
                Workspace.Dispose();
            }
        }

        private sealed class Assets : IThemeAssetResolver
        {
            internal Lease Last;
            internal Lease Borrow;
            internal bool Fail;
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                if (Fail)
                {
                    return FeatureValidationResult<IPreparedThemeAssets>.Failure(new FeatureDiagnostic("FixtureAssetsFailed", "assets"));
                }

                Last = Borrow ?? new Lease(theme);
                return FeatureValidationResult<IPreparedThemeAssets>.Success(Last);
            }
        }

        private sealed class Lease : IPreparedThemeAssets
        {
            internal bool Valid = true;
            internal int Disposals;
            public string ThemeId
            {
                get;
                private set;
            }

            public int ThemeRevision
            {
                get;
                private set;
            }

            public bool IsValid
            {
                get
                {
                    return Valid && Disposals == 0;
                }
            }

            internal Lease(ThemeDefinitionSnapshot theme)
            {
                ThemeId = theme.ThemeId;
                ThemeRevision = theme.Revision;
            }

            public void Dispose()
            {
                Disposals++;
            }
        }

        private sealed class Views : IPresentationViewFactory
        {
            internal View Last;
            internal View Active;
            internal View Borrow;
            internal bool FailPrepare, ThrowPrepare, FailPublish, ThrowPublish;
            internal Action BeforePrepare, BeforePublish;
            public FeatureValidationResult<IPreparedPresentationView> Prepare(DerivedPresentationSnapshot plan, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability)
            {
                if (BeforePrepare != null)
                {
                    BeforePrepare();
                }

                if (ThrowPrepare)
                {
                    throw new InvalidOperationException("prepare fixture");
                }

                if (FailPrepare)
                {
                    return FeatureValidationResult<IPreparedPresentationView>.Failure(new FeatureDiagnostic("FixtureViewFailed", "view"));
                }

                Last = Borrow ?? new View(this, plan, assets, availability);
                return FeatureValidationResult<IPreparedPresentationView>.Success(Last);
            }
        }

        private sealed class View : IPreparedPresentationView
        {
            private readonly Views _owner;
            internal readonly DerivedPresentationSnapshot Plan;
            internal readonly IPreparedThemeAssets Assets;
            internal readonly FeatureAvailabilitySnapshot Availability;
            internal int Disposals;
            internal bool Valid = true, ThrowDispose;
            internal Action BeforeDispose;
            public bool IsValid
            {
                get
                {
                    return Valid && Disposals == 0;
                }
            }

            internal View(Views owner, DerivedPresentationSnapshot plan, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability)
            {
                _owner = owner;
                Plan = plan;
                Assets = assets;
                Availability = availability;
            }

            public FeatureValidationResult<IPreparedPresentationView> Publish()
            {
                if (_owner.BeforePublish != null)
                {
                    _owner.BeforePublish();
                }

                if (_owner.ThrowPublish)
                {
                    throw new InvalidOperationException("publish fixture");
                }

                if (_owner.FailPublish)
                {
                    return FeatureValidationResult<IPreparedPresentationView>.Failure(new FeatureDiagnostic("FixturePublishFailed", "view"));
                }

                _owner.Active = this;
                return FeatureValidationResult<IPreparedPresentationView>.Success(this);
            }

            public void Dispose()
            {
                Disposals++;
                if (BeforeDispose != null)
                {
                    BeforeDispose();
                }

                if (ReferenceEquals(_owner.Active, this))
                {
                    _owner.Active = null;
                }

                if (ThrowDispose)
                {
                    throw new InvalidOperationException("dispose fixture");
                }
            }
        }
    }
}
