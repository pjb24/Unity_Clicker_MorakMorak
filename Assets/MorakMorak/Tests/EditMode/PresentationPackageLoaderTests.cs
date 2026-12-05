using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationPackageLoaderTests
    {
        [Test]
        public void ActualGeneratedPackage_LoadsWithoutOpeningOriginalProfileAndKeepsProductUnsupported()
        {
            PresentationPackageLoader loader = new PresentationPackageLoader(new PresentationDataCodec());
            FeatureValidationResult<PreparedPresentationPackage> result = loader.Load(new PresentationPackageFileSource(PresentationPackageTestData.ActualRoot()));
            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            Assert.That(result.Value.Catalog.Definitions.Count, Is.EqualTo(30));
            Assert.That(result.Value.Configurations["game-0001"].Features["feature-0006"].Requested, Is.True);
            Assert.That(result.Value.Configurations["game-0001"].Support, Is.Empty);
            Assert.That(result.Value.Resolve("game-0001").Value.State, Is.EqualTo(ThemePresentationState.Themed));
            Assert.That(result.Value.Resolve("game-0001").Value.Theme.Roles["title"].Value, Is.EqualTo("Warm"));
            PreparedPresentationResources neutral = result.Value.PreparePresentation("game-0001", "off", null).Value;
            Assert.That(neutral.IsValid, Is.True);
            neutral.Dispose();
            Assert.That(neutral.IsValid, Is.False);
        }

        [Test]
        public void Package_ThemeAndOffSelection_KeepExactConfigurationAndDetachedByteOwnership()
        {
            PresentationPackageTestData source = new PresentationPackageTestData();
            source.AddTheme();
            source.Add("selection", "off", Encoding.UTF8.GetBytes("{\"selectionSchema\":1,\"mode\":\"Off\"}"));
            PresentationPackageLoader loader = new PresentationPackageLoader(new PresentationDataCodec());
            PreparedPresentationPackage loaded = loader.Load(source).Value;
            DerivedPresentationSnapshot themed = loaded.Resolve("game-0001").Value;
            DerivedPresentationSnapshot off = loaded.Resolve("game-0001", "off").Value;
            Assert.That(themed.State, Is.EqualTo(ThemePresentationState.Themed));
            Assert.That(off.State, Is.EqualTo(ThemePresentationState.NeutralOff));
            Assert.That(off.Configuration, Is.SameAs(themed.Configuration));
            Assert.That(off.Configuration.Revision.ContentRevision, Is.EqualTo(1));
            Assert.That(off.Configuration.Features["feature-0005"].Requested, Is.True);
            source.Payloads["theme/theme-0001.json"][0] = 0;
            Assert.That(themed.Theme.Roles["title"].Value, Is.EqualTo("Title"));
            byte[] bytes = {1, 2};
            PresentationPackageFile file = new PresentationPackageFile(bytes);
            bytes[0] = 9;
            byte[] exposed = file.CopyBytes();
            exposed[1] = 9;
            Assert.That(file.CopyBytes(), Is.EqualTo(new byte[]{1, 2}));
        }

        [TestCase("hash")]
        [TestCase("io")]
        [TestCase("missing")]
        [TestCase("broken-json")]
        [TestCase("future-schema")]
        [TestCase("explicit-missing")]
        [TestCase("null-selection")]
        [TestCase("unsupported-product")]
        public void Load_FailedReplacement_PreservesPreviouslyLoadedPackage(string mode)
        {
            PresentationPackageLoader loader = new PresentationPackageLoader(new PresentationDataCodec());
            PreparedPresentationPackage before = loader.Load(new PresentationPackageTestData()).Value;
            PresentationPackageTestData source = new PresentationPackageTestData();
            string expected;
            switch (mode)
            {
                case "hash":
                    source.Payloads["configuration/game-0001.json"][0] = 0;
                    expected = "PresentationPayloadHashMismatch";
                    break;
                case "io":
                    source.FailPath = "feature-graph/dependencies.json";
                    expected = "FixtureReadFailed";
                    break;
                case "missing":
                    source.Payloads.Remove("feature-graph/dependencies.json");
                    expected = "FixtureReadFailed";
                    break;
                case "broken-json":
                    source.Add("theme", "theme-0001", Encoding.UTF8.GetBytes("{"));
                    expected = "InvalidJson";
                    break;
                case "future-schema":
                    source.OverrideManifest = source.Manifest().Replace("\"packageSchema\":1", "\"packageSchema\":3");
                    expected = "UnsupportedPresentationPackageSchema";
                    break;
                case "explicit-missing":
                    source.Add("selection", "pick", Encoding.UTF8.GetBytes("{\"selectionSchema\":1,\"mode\":\"Explicit\",\"themeId\":\"theme-0002\"}"));
                    expected = "MissingExplicitTheme";
                    break;
                case "null-selection":
                    source.Add("selection", "pick", Encoding.UTF8.GetBytes("null"));
                    expected = "InvalidShape";
                    break;
                default:
                    source.Scope = "product";
                    expected = "ProductPresentationCatalogNotIssued";
                    break;
            }

            ThemeTestData.Error(loader.Load(source), expected);
            Assert.That(loader.Current, Is.SameAs(before));
            Assert.That(before.Configurations["game-0001"].Features["feature-0006"].Requested, Is.True);
        }

        [TestCase("../outside.json")]
        [TestCase("/absolute.json")]
        [TestCase("folder//file.json")]
        [TestCase("folder/./file.json")]
        [TestCase("C:/file.json")]
        [TestCase("folder\\file.json")]
        public void Manifest_UnsafeRelativePayload_IsRejectedBeforeReading(string path)
        {
            PresentationPackageTestData source = new PresentationPackageTestData();
            PresentationPackageEntry entry = source.Entries[0];
            source.Entries[0] = new PresentationPackageEntry(entry.Kind, entry.Key, entry.SourcePath, entry.SourceSha256, path, entry.PayloadSha256);
            ThemeTestData.Error(new PresentationPackageLoader(new PresentationDataCodec()).Load(source), "InvalidPresentationPath");
        }

        [Test]
        public void Manifest_DuplicateIdentityPathUnknownFieldsAndSourceHash_AreRejected()
        {
            PresentationDataCodec codec = new PresentationDataCodec();
            PresentationPackageValidator validator = new PresentationPackageValidator();
            PresentationPackageTestData source = new PresentationPackageTestData();
            source.Entries.Add(source.Entries[0]);
            ThemeTestData.Error(validator.Validate(codec.Parse(PresentationDocumentKind.Manifest, source.Manifest()).Value), "DuplicatePresentationPayloadPath");
            source.Entries.RemoveAt(source.Entries.Count - 1);
            string text = source.Manifest().Replace("\"scope\":\"editor-demo\"", "\"scope\":\"editor-demo\",\"featureFlags\":[]");
            ThemeTestData.Error(validator.Validate(codec.Parse(PresentationDocumentKind.Manifest, text).Value), "UnknownThemeField");
            PresentationPackageEntry first = source.Entries[0];
            source.Entries[0] = new PresentationPackageEntry(first.Kind, first.Key, first.SourcePath, first.SourceSha256, first.PayloadPath, new string ('A', 64));
            ThemeTestData.Error(validator.Validate(codec.Parse(PresentationDocumentKind.Manifest, source.Manifest()).Value), "PresentationSourceHashMismatch");
        }

        [Test]
        public void Package_DeclaredAssetReferences_RequireCatalogAndDependencyProvenance()
        {
            PresentationPackageTestData source = new PresentationPackageTestData();
            source.AddTheme(asset: true);
            PresentationPackageLoader loader = new PresentationPackageLoader(new PresentationDataCodec());
            ThemeTestData.Error(loader.Load(source), "MissingThemeAssetProvenance");
            source.Add("theme-assets", "theme-0001", new byte[]{1});
            ThemeTestData.Error(loader.Load(source), "MissingThemeAssetProvenance");
            source.Add("theme-assets", "theme-0001/request-icon", new byte[]{2});
            Assert.That(loader.Load(source).IsValid, Is.True);
        }

        [Test]
        public void Resources_ValidatedPortLease_IsOwnedOnceAndInvalidIdentityIsDisposed()
        {
            PresentationPackageTestData source = new PresentationPackageTestData();
            source.AddTheme();
            PreparedPresentationPackage package = new PresentationPackageLoader(new PresentationDataCodec()).Load(source).Value;
            Resolver resolver = new Resolver();
            PreparedPresentationResources resources = package.PreparePresentation("game-0001", null, resolver).Value;
            Assert.That(resources.IsValid, Is.True);
            resources.Dispose();
            resources.Dispose();
            Assert.That(resolver.Last.Disposals, Is.EqualTo(1));
            resolver.WrongId = true;
            ThemeTestData.Error(package.PreparePresentation("game-0001", null, resolver), "ThemeAssetIdentityMismatch");
            Assert.That(resolver.Last.Disposals, Is.EqualTo(1));
            ThemeTestData.Error(package.Resolve("game-9999"), "UnknownPackageConfiguration");
            ThemeTestData.Error(package.Resolve("game-0001", "missing"), "UnknownPackageSelection");
        }

        [Test]
        public void FileSource_IsolatedRoot_RejectsTraversalAndReportsIoFailureWithoutChangingFile()
        {
            string parent = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), ".utmp")) + Path.DirectorySeparatorChar;
            string root = Path.Combine(parent, "PresentationSourceTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                File.WriteAllBytes(Path.Combine(root, "one.json"), new byte[]{123, 125});
                PresentationPackageFileSource source = new PresentationPackageFileSource(root);
                Assert.That(source.Read("one.json").Value.CopyBytes(), Is.EqualTo(new byte[]{123, 125}));
                ThemeTestData.Error(source.Read("../outside.json"), "InvalidPresentationPath");
                ThemeTestData.Error(source.Read("con.txt"), "InvalidPresentationPath");
                ThemeTestData.Error(source.Read("missing.json"), "PresentationReadFailed");
                using (FileStream lease = new FileStream(Path.Combine(root, "one.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    ThemeTestData.Error(source.Read("one.json"), "PresentationReadFailed");
                }

                Assert.That(File.ReadAllBytes(Path.Combine(root, "one.json")), Is.EqualTo(new byte[]{123, 125}));
            }
            finally
            {
                Assert.That(Path.GetFullPath(root).StartsWith(parent, StringComparison.OrdinalIgnoreCase), Is.True);
                Assert.That(Path.GetFileName(root), Does.StartWith("PresentationSourceTests-"));
                Directory.Delete(root, true);
            }
        }

        private sealed class Resolver : IThemeAssetResolver
        {
            internal Lease Last;
            internal bool WrongId;
            public FeatureValidationResult<IPreparedThemeAssets> Prepare(ThemeDefinitionSnapshot theme)
            {
                Last = new Lease(WrongId ? "theme-0002" : theme.ThemeId, theme.Revision);
                return FeatureValidationResult<IPreparedThemeAssets>.Success(Last);
            }
        }

        private sealed class Lease : IPreparedThemeAssets
        {
            internal int Disposals;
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
                    return Disposals == 0;
                }
            }

            internal Lease(string id, int revision)
            {
                ThemeId = id;
                ThemeRevision = revision;
            }

            public void Dispose()
            {
                Disposals++;
            }
        }
    }
}
