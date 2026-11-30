using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class Phase03RegressionTests
    {
        [Test]
        public void Off_PreservesReturnedRequestsAndIsolatedCallback()
        {
            PreparedPresentationPackage package = Package();
            DerivedPresentationSnapshot off = package.Resolve("game-0001", "off").Value;
            Assert.That(off.Configuration.Features["feature-0005"].Requested, Is.True);
            Assert.That(off.Configuration.Features["feature-0006"].Requested, Is.True);
            Assert.That(off.Configuration, Is.SameAs(package.Configurations["game-0001"]));
            FeatureSupportInput support = new FeatureSupportInput(1, true, new[]{new FeatureSupportInput.Registration("feature-0005", "Test.Resource"), new FeatureSupportInput.Registration("feature-0006", "Test.Tap")});
            using (PresentationCompositionWorkspace workspace = new PresentationCompositionWorkspace(new ConfigurationJsonCodec(), new PresentationDataCodec(), new Assets(), new Views(), true))
            {
                Assert.That(workspace.SelectForTesting(package, "game-0001", "off", support).IsValid, Is.True);
                PreparedPresentationComposition candidate = workspace.Prepare(ConfigurationRestoreContext.NewGame()).Value;
                Assert.That(candidate, Is.Not.Null);
                AppliedPresentationComposition applied = workspace.Apply(candidate).Value;
                Assert.That(workspace.Transition(ConfigurationLifetime.Initializing).IsValid, Is.True);
                Assert.That(workspace.Transition(ConfigurationLifetime.Running).IsValid, Is.True);
                int callbacks = 0, quantity = 7;
                Assert.That(workspace.ExecuteFeature(applied, "feature-0006", () =>
                {
                    callbacks++;
                    quantity++;
                }

                ).IsValid, Is.True);
                Assert.That(callbacks, Is.EqualTo(1));
                Assert.That(quantity, Is.EqualTo(8));
                Assert.That(package.Configurations["game-0001"].Support, Is.Empty);
            }
        }

        [Test]
        public void StaleRequest_CannotPublishNewerPreparedView()
        {
            using (PresentationCompositionWorkspace workspace = new PresentationCompositionWorkspace(new ConfigurationJsonCodec(), new PresentationDataCodec(), new Assets(), new Views()))
            {
                workspace.Select(Package(), "game-0001", "warm");
                AppliedPresentationComposition current = workspace.Apply(workspace.Prepare(ConfigurationRestoreContext.NewGame()).Value).Value;
                PreparedPresentationComposition a = workspace.Prepare(ConfigurationRestoreContext.NewGame()).Value;
                workspace.SelectTheme("cool");
                PreparedPresentationComposition b = workspace.Prepare(ConfigurationRestoreContext.NewGame()).Value;
                FeatureValidationResult<AppliedPresentationComposition> stale = workspace.Apply(a);
                Assert.That(stale.IsValid, Is.False);
                Assert.That(stale.Error.Code, Is.EqualTo("StalePresentationCandidate"));
                Assert.That(workspace.Current, Is.SameAs(current));
                Assert.That(workspace.Prepared, Is.SameAs(b));
                Assert.That(b.IsValid, Is.True);
                Assert.That(workspace.Apply(b).IsValid, Is.True);
                Assert.That(workspace.Current.Plan.Theme.ThemeId, Is.EqualTo("theme-0002"));
            }
        }

        private static PreparedPresentationPackage Package()
        {
            FeatureValidationResult<PreparedPresentationPackage> result = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot()));
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private sealed class Assets : IThemeAssetResolver
        {
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                return FeatureValidationResult<IPreparedThemeAssets>.Success(new Lease(theme));
            }
        }

        private sealed class Lease : IPreparedThemeAssets
        {
            private bool _disposed;
            public string ThemeId
            {
                get;
            }

            public int ThemeRevision
            {
                get;
            }

            public bool IsValid
            {
                get
                {
                    return !_disposed;
                }
            }

            internal Lease(ThemeDefinitionSnapshot theme)
            {
                ThemeId = theme.ThemeId;
                ThemeRevision = theme.Revision;
            }

            public void Dispose()
            {
                _disposed = true;
            }
        }

        private sealed class Views : IPresentationViewFactory
        {
            public FeatureValidationResult<IPreparedPresentationView> Prepare(DerivedPresentationSnapshot plan, IPreparedThemeAssets assets, FeatureAvailabilitySnapshot availability)
            {
                return FeatureValidationResult<IPreparedPresentationView>.Success(new View());
            }
        }

        private sealed class View : IPreparedPresentationView
        {
            private bool _disposed;
            public bool IsValid
            {
                get
                {
                    return !_disposed;
                }
            }

            public FeatureValidationResult<IPreparedPresentationView> Publish()
            {
                return FeatureValidationResult<IPreparedPresentationView>.Success(this);
            }

            public void Dispose()
            {
                _disposed = true;
            }
        }
    }
}
