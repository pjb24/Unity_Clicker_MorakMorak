using System;
using System.Collections.Generic;
using System.IO;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Editor;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ThemeV2AssetSupplyTests
    {
        private const string Samples = "Assets/MorakMorak/Art/ThemeMediaV2/";
        [TestCase("warm", "theme-0001")] [TestCase("cool", "theme-0002")]
        public void ActualV2Assets_ValidateSealSupplyAndDisposeWithoutDestroyingSharedSources(string name, string id)
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(Samples + id + ".json");
            var descriptorFile = AssetDatabase.LoadAssetAtPath<TextAsset>(Samples + name + "-catalog-v2.json");
            Assert.That(source != null && descriptorFile != null, Is.True);
            var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>();
            try
            {
                catalog.Configure(descriptorFile, new ThemeAssetCatalogV2.Binding[0]);
                var sealedCatalog = ThemeCatalogV2Validation.ValidateAndSeal(catalog, source, PrototypeThemeSupplyAuthoring.HostShaders());
                Assert.That(sealedCatalog.IsValid, Is.True, sealedCatalog.Error == null ? "" : sealedCatalog.Error.Code + ":" + sealedCatalog.Error.Details);
                var data = new PresentationDataCodec(); var theme = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(data.Parse(PresentationDocumentKind.Theme, source.text).Value).Value;
                var descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot> { { id, sealedCatalog.Value } };
                var resolver = new VersionedUnityThemeAssetResolver(null, new[] { catalog }, descriptors, PrototypeThemeSupplyAuthoring.HostShaders()); descriptors.Clear();
                var prepared = resolver.Prepare(theme); Assert.That(prepared.IsValid, Is.True, prepared.Error == null ? "" : prepared.Error.Code);
                var lease = (PreparedUnityThemeAssets)prepared.Value; Sprite sprite = lease.GetSprite("action-icon"); AudioClip audio = lease.GetAudio("action-sound");
                Assert.That(sprite != null && audio != null, Is.True); Assert.That(audio.samples, Is.GreaterThan(0));
                lease.Dispose(); lease.Dispose(); Assert.That(lease.IsValid, Is.False); Assert.That(sprite != null && audio != null && catalog != null, Is.True);
                var second = resolver.Prepare(theme).Value; catalog.ClearValidation(); Assert.That(second.IsValid, Is.False); second.Dispose();
                ThemeTestData.Error(resolver.Prepare(theme), "UnvalidatedUnityThemeCatalog");
            }
            finally { Object.DestroyImmediate(catalog); }
        }
        [Test]
        public void Catalog_BindingChangesInvalidateProofAndMissingDescriptorDoesNotUseLegacyFallback()
        {
            var theme = ThemeV2TestData.Theme();
            ThemeTestData.Error(new VersionedUnityThemeAssetResolver(null, null, null).Prepare(theme), "MissingUnityThemeCatalog");
            var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); var text = new TextAsset("{}"); var texture = new Texture2D(1, 1);
            try
            {
                var descriptor = new ThemeAssetCatalogSnapshot("theme-0001", 1, new ThemeAssetCatalogSnapshot.Entry[0], new ThemeAssetCatalogSnapshot.Effect[0], "test");
                catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding("guid", "1", texture) }); catalog.RecordEditorValidation("test");
                Assert.That(catalog.IsValidatedFor(descriptor), Is.True);
                catalog.Configure(text, new ThemeAssetCatalogV2.Binding[0]); Assert.That(catalog.IsValidatedFor(descriptor), Is.False);
            }
            finally { Object.DestroyImmediate(texture); Object.DestroyImmediate(text); Object.DestroyImmediate(catalog); }
        }
        [Test]
        public void V2Package_ExportsToNewDirectoryAndReloadsWithAssetProvenance()
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(Samples + "theme-0001.json"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>();
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string output = Path.Combine(project, "Temp", "MorakMorak-ThemeV2-" + Guid.NewGuid().ToString("N"));
            string pointer = Path.Combine(project, "Assets/MorakMorak/Generated/Presentation/current-package.txt"); byte[] pointerBefore = File.ReadAllBytes(pointer);
            try
            {
                catalog.Configure(AssetDatabase.LoadAssetAtPath<TextAsset>(Samples + "warm-catalog-v2.json"), new ThemeAssetCatalogV2.Binding[0]);
                var data = new PresentationDataCodec();
                var theme = GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(
                    GameplayModelTestData.Valid(data.Parse(PresentationDocumentKind.Theme, source.text))));
                var expected = GameplayModelTestData.Valid(new ThemeAssetCatalogValidator().Validate(
                    GameplayModelTestData.Valid(data.Parse(PresentationDocumentKind.ThemeAssets, catalog.Descriptor.text)), theme));
                var result = PresentationPackageV2Exporter.Export(PresentationPackageTestData.ActualRoot(), output, source, catalog, PrototypeThemeSupplyAuthoring.HostShaders());
                Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code + " " + result.Error.Field);
                var loaded = new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(output));
                Assert.That(loaded.IsValid, Is.True); Assert.That(loaded.Value.Manifest.Schema, Is.EqualTo(2));
                var reopened = loaded.Value.AssetCatalogs["theme-0001"];
                Assert.That(reopened.Entries.Count, Is.EqualTo(expected.Entries.Count));
                Assert.That(reopened.Fingerprint, Is.EqualTo(expected.Fingerprint), "Export/reload must preserve all source entries, references, dependencies and effect settings.");
                var resolver = new VersionedUnityThemeAssetResolver(null, new[] { catalog }, loaded.Value.AssetCatalogs, PrototypeThemeSupplyAuthoring.HostShaders());
                var prepared = loaded.Value.PreparePresentation("game-0001", null, resolver); Assert.That(prepared.IsValid, Is.True, prepared.Error == null ? "" : prepared.Error.Code); prepared.Value.Dispose();
                string native = null; foreach (var entry in loaded.Value.Manifest.Entries) { if (entry.Key.StartsWith("theme-0001/source-", StringComparison.Ordinal)) { native = entry.PayloadPath; break; } }
                Assert.That(native, Is.Not.Null); File.WriteAllBytes(Path.Combine(output, native), new byte[] { 1 });
                ThemeTestData.Error(new PresentationPackageLoader(new PresentationDataCodec()).Load(new PresentationPackageFileSource(output)), "PresentationPayloadHashMismatch");
                ThemeTestData.Error(PresentationPackageV2Exporter.Export(PresentationPackageTestData.ActualRoot(), output, source, catalog, PrototypeThemeSupplyAuthoring.HostShaders()), "ThemeExportTargetExists");
                Assert.That(File.ReadAllBytes(pointer), Is.EqualTo(pointerBefore));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                string full = Path.GetFullPath(output); string parent = Path.GetFullPath(Path.Combine(project, "Temp")) + Path.DirectorySeparatorChar;
                Assert.That(full.StartsWith(parent, StringComparison.OrdinalIgnoreCase), Is.True);
                if (Directory.Exists(full)) { Directory.Delete(full, true); }
            }
        }
        [TestCase("Button", "UnsupportedThemeUiElement")]
        [TestCase("VisualElement name=\"player-action\"", "ThemeBindingTypeMismatch")]
        [TestCase("Label name=\"theme-action-icon\"", "ThemeBindingTypeMismatch")]
        public void AuthoredUi_RejectsInteractiveNodesReservedNamesAndWrongBindingTypes(string element, string diagnostic)
        {
            string name = "theme-v2-test-" + Guid.NewGuid().ToString("N") + ".uxml";
            string assetPath = Samples + name; string full = Path.Combine(Path.GetDirectoryName(UnityEngine.Application.dataPath), assetPath);
            try
            {
                File.WriteAllText(full, "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><ui:VisualElement name=\"theme-decoration-root\" class=\"theme-decoration\"><ui:" + element + " /></ui:VisualElement></ui:UXML>");
                var error = ThemeCatalogV2Validation.CheckUi(assetPath, new HashSet<string>(StringComparer.Ordinal) { assetPath });
                Assert.That(error, Is.Not.Null); Assert.That(error.Code, Is.EqualTo(diagnostic));
            }
            finally { if (File.Exists(full)) { File.Delete(full); } }
        }
        [Test]
        public void AuthoredUi_AcceptsScopedStyleAndPlainLabelThenRejectsSiblingSelector()
        {
            string name = "theme-v2-test-" + Guid.NewGuid().ToString("N");
            string assetPath = Samples + name + ".uxml", stylePath = Samples + name + ".uss";
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string full = Path.Combine(project, assetPath), style = Path.Combine(project, stylePath);
            try
            {
                File.WriteAllText(full, "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><ui:Style src=\"" + name + ".uss\"/><ui:VisualElement name=\"theme-decoration-root\" class=\"theme-decoration\"><ui:Label name=\"theme-action-label\" text=\"Ready\" enable-rich-text=\"false\"/></ui:VisualElement></ui:UXML>");
                File.WriteAllText(style, ".theme-decoration { width: 64px; color: #ffffff; }");
                var declared = new HashSet<string>(StringComparer.Ordinal) { assetPath, stylePath };
                Assert.That(ThemeCatalogV2Validation.CheckUi(assetPath, declared), Is.Null);
                File.WriteAllText(style, ".theme-decoration + Label { color: #ffffff; }");
                Assert.That(ThemeCatalogV2Validation.CheckUi(assetPath, declared).Code, Is.EqualTo("UnscopedThemeStyle"));
            }
            finally { if (File.Exists(full)) { File.Delete(full); } if (File.Exists(style)) { File.Delete(style); } }
        }
        [Test]
        public void PrefabRules_RejectAudioAndUnsafeParticleLifetimeWithoutInstantiatingPrefab()
        {
            var go = new GameObject("test-only-theme-structure");
            try
            {
                Assert.That(ThemePrefabRules.Check(go, new Shader[0]), Is.Null);
                var source = go.AddComponent<AudioSource>(); Assert.That(ThemePrefabRules.Check(go, new Shader[0]).Code, Is.EqualTo("UnsupportedThemeComponent")); Object.DestroyImmediate(source);
                var particles = go.AddComponent<ParticleSystem>(); var main = particles.main; main.maxParticles = 1; main.loop = true;
                Assert.That(ThemePrefabRules.Check(go, new Shader[0]).Code, Is.EqualTo("UnsafeThemeParticleSettings"));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
