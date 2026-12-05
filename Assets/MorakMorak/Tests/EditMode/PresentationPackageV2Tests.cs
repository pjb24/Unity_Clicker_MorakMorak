using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PresentationPackageV2Tests
    {
        [TestCase(1)] [TestCase(2)]
        public void VersionedPackage_ReadsCompatibleV1OrV2ThemePayloads(int documentSchema)
        {
            var source = new PresentationPackageTestData { Schema = 2 };
            source.Add("theme", "theme-0001", Encoding.UTF8.GetBytes(ThemeV2TestData.Text(documentSchema)), documentSchema);
            var loaded = new PresentationPackageLoader(new PresentationDataCodec()).Load(source);
            Assert.That(loaded.IsValid, Is.True, loaded.Error == null ? "" : loaded.Error.Code);
            Assert.That(loaded.Value.Resolve("game-0001").Value.Theme.Schema, Is.EqualTo(documentSchema));
        }
        [TestCase("v1-container", "PresentationPackageVersionMismatch")]
        [TestCase("payload-mismatch", "PresentationDocumentVersionMismatch")]
        [TestCase("future-theme", "UnsupportedThemeSchema")]
        [TestCase("future-catalog", "UnsupportedThemeCatalogSchema")]
        [TestCase("hash", "PresentationPayloadHashMismatch")]
        [TestCase("profile-mismatch", "PresentationDocumentVersionMismatch")]
        public void IncompatibleReplacement_PreservesCurrentPackage(string mode, string diagnostic)
        {
            var loader = new PresentationPackageLoader(new PresentationDataCodec()); var current = loader.Load(new PresentationPackageTestData()).Value;
            var source = new PresentationPackageTestData { Schema = mode == "v1-container" ? 1 : 2 };
            string text = ThemeV2TestData.Text();
            if (mode == "future-theme") { text = text.Replace("\"themeSchema\":2", "\"themeSchema\":3"); }
            source.Add("theme", "theme-0001", Encoding.UTF8.GetBytes(text), mode == "payload-mismatch" ? 1 : mode == "future-theme" ? 3 : 2);
            if (mode == "future-catalog") { source.Add("theme-assets", "theme-0001", Encoding.UTF8.GetBytes("{\"catalogSchema\":3}"), 3); }
            if (mode == "hash") { source.Payloads["theme/theme-0001.json"][0] = 0; }
            if (mode == "profile-mismatch")
            {
                var profile = source.Entries[0];
                source.Entries[0] = new PresentationPackageEntry(profile.Kind, profile.Key, profile.SourcePath, profile.SourceSha256, profile.PayloadPath, profile.PayloadSha256, profile.DocumentSchema + 1);
            }
            ThemeTestData.Error(loader.Load(source), diagnostic); Assert.That(loader.Current, Is.SameAs(current));
        }
    }
}
