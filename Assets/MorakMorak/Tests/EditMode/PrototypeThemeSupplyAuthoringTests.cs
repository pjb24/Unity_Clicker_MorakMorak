using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using MorakMorak.Editor;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeThemeSupplyAuthoringTests
    {
        private static Dictionary<string, string> PersistentSupply()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in new[] { "theme-0001.json", "theme-0002.json", "warm-catalog-v2.json", "cool-catalog-v2.json", "warm-catalog-v2.asset", "cool-catalog-v2.asset" })
            {
                string path = PrototypeThemeSupplyAuthoring.SupplyRoot + name;
                using (var file = File.OpenRead(ThemeCatalogV2Validation.PhysicalPath(path))) using (var sha = SHA256.Create())
                { result.Add(path, BitConverter.ToString(sha.ComputeHash(file))); }
            }
            return result;
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void Prepare_SealsActualImportedFiveEntrySupplyWithoutWritingPersistentFiles(string theme)
        {
            var before = PersistentSupply();
            using (var plan = PrototypeThemeSupplyAuthoring.Prepare(theme))
            {
                Assert.That(plan.Theme.Schema, Is.EqualTo(2)); Assert.That(plan.Theme.Revision, Is.GreaterThanOrEqualTo(4));
                Assert.That(plan.Theme.Roles.Count, Is.EqualTo(11)); Assert.That(plan.Descriptor.Entries.Count, Is.EqualTo(5));
                Assert.That(plan.Catalog.IsValidatedFor(plan.Descriptor), Is.True); Assert.That(plan.Shaders.Length, Is.EqualTo(2));
                Assert.That(plan.Theme.Roles["tap-success-effect"].Value, Is.EqualTo("success-effect"));
                Assert.That(plan.Theme.Roles["purchase-success-effect"].Value, Is.EqualTo("success-effect"));
                Assert.That(plan.Descriptor.Effects.Count, Is.EqualTo(1)); var setting = plan.Descriptor.Effects[0];
                Assert.That(setting.DurationMs, Is.EqualTo(700)); Assert.That(setting.MaxConcurrent, Is.EqualTo(4)); Assert.That(setting.Space, Is.EqualTo("anchor-local"));
                var resolver = new VersionedUnityThemeAssetResolver(null, new[] { plan.Catalog },
                    new Dictionary<string, MorakMorak.Contracts.ThemeAssetCatalogSnapshot> { { plan.Theme.ThemeId, plan.Descriptor } }, plan.Shaders);
                var assets = GameplayModelTestData.Valid(resolver.Prepare(plan.Theme)) as PreparedUnityThemeAssets;
                Assert.That(assets, Is.Not.Null);
                using (assets)
                {
                    Assert.That(assets.GetSprite("action-icon") != null && assets.GetAudio("action-sound") != null, Is.True);
                    Assert.That(assets.GetAsset("tap-surface"), Is.SameAs(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/Themes/" + theme + "TapDecoration.uxml")));
                    Assert.That(assets.GetAsset("scene-decoration"), Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MorakMorak/Art/ThemePresentation/" + theme + "Decoration.prefab")));
                    Assert.That(assets.GetAsset("tap-success-effect"), Is.SameAs(assets.GetAsset("purchase-success-effect")));
                }
                foreach (var binding in plan.Catalog.CopyBindings())
                {
                    string guid; long fileId; Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(binding.Asset, out guid, out fileId), Is.True);
                    Assert.That(binding.Guid, Is.EqualTo(guid)); Assert.That(binding.FileId, Is.EqualTo(fileId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                }
            }
            Assert.That(PersistentSupply(), Is.EquivalentTo(before), "Prepare and transient sealing must not apply production supply.");
        }
        [TestCase("Warm")]
        [TestCase("Cool")]
        public void ActualUi_PassesExistingStrictScopedStyleAndAttributeRules(string theme)
        {
            string source = "Assets/MorakMorak/UI/Themes/" + theme + "TapDecoration.uxml";
            var declared = new HashSet<string>(StringComparer.Ordinal) { source, "Assets/MorakMorak/UI/Themes/ThemeDecoration.uss" };
            Assert.That(ThemeCatalogV2Validation.CheckUi(source, declared), Is.Null);
        }
        [Test]
        public void MissingExplicitHostShaderProof_CannotResealNativeSupplyOrReplaceExistingProof()
        {
            using (var plan = PrototypeThemeSupplyAuthoring.Prepare("Warm"))
            {
                var text = new TextAsset(plan.ThemeJson);
                try
                {
                    var result = ThemeCatalogV2Validation.ValidateAndSeal(plan.Catalog, text, new Shader[0]);
                    Assert.That(result.IsValid, Is.False); Assert.That(plan.Catalog.IsValidatedFor(plan.Descriptor), Is.True);
                }
                finally { UnityEngine.Object.DestroyImmediate(text); }
            }
        }
        [Test]
        public void RepeatedPreparation_UsesStableImportedIdentitiesAndFreshValidationOwners()
        {
            using (var first = PrototypeThemeSupplyAuthoring.Prepare("Warm"))
            using (var second = PrototypeThemeSupplyAuthoring.Prepare("Warm"))
            {
                Assert.That(first.ThemeJson, Is.EqualTo(second.ThemeJson)); Assert.That(first.CatalogJson, Is.EqualTo(second.CatalogJson));
                Assert.That(first.Descriptor.Fingerprint, Is.EqualTo(second.Descriptor.Fingerprint)); Assert.That(first.Catalog, Is.Not.SameAs(second.Catalog));
                first.Dispose(); Assert.That(second.Catalog.IsValidatedFor(second.Descriptor), Is.True);
            }
        }
    }
}