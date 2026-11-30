using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace MorakMorak.Tests.EditMode
{
    public sealed class UnityThemeAssetResolverTests
    {
        [Test]
        public void Prepare_NoOptionalReferences_DoesNotRequireUnityCatalog()
        {
            FeatureValidationResult<IPreparedThemeAssets> result = new UnityThemeAssetResolver(new ThemeAssetCatalog[0]).Prepare(Theme(false));
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.IsValid, Is.True);
            result.Value.Dispose();
            result.Value.Dispose();
            Assert.That(result.Value.IsValid, Is.False);
            ThemeTestData.Error(new UnityThemeAssetResolver(new ThemeAssetCatalog[0]).Prepare(Theme(true)), "MissingUnityThemeCatalog");
        }

        [Test]
        public void Prepare_SpriteLease_ObservesDestroyedNullAndDoesNotDestroySharedAssets()
        {
            ThemeAssetCatalog catalog = ScriptableObject.CreateInstance<ThemeAssetCatalog>();
            Texture2D texture = new Texture2D(2, 2);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
            try
            {
                catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("request-icon", ThemeRoleKind.Sprite, sprite)});
                IPreparedThemeAssets lease = new UnityThemeAssetResolver(new[]{catalog}).Prepare(Theme(true)).Value;
                Assert.That(((PreparedUnityThemeAssets)lease).GetSprite("action-icon"), Is.SameAs(sprite));
                catalog.Configure("theme-0001", new ThemeAssetCatalog.Entry[0]);
                Assert.That(lease.IsValid, Is.True);
                Object.DestroyImmediate(sprite);
                Assert.That(lease.IsValid, Is.False);
                Assert.That(((PreparedUnityThemeAssets)lease).GetSprite("action-icon"), Is.Null);
                catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("request-icon", ThemeRoleKind.Sprite, sprite)});
                ThemeTestData.Error(new UnityThemeAssetResolver(new[]{catalog}).Prepare(Theme(true)), "UnityThemeAssetTypeMismatch");
                lease.Dispose();
                lease.Dispose();
                Assert.That(texture != null, Is.True);
                Assert.That(catalog != null, Is.True);
            }
            finally
            {
                if (sprite != null)
                {
                    Object.DestroyImmediate(sprite);
                }

                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Prepare_ActualAudioClipTypeMismatchAndDuplicateEntries_AreStructuredFailures()
        {
            ThemeAssetCatalog catalog = ScriptableObject.CreateInstance<ThemeAssetCatalog>();
            AudioClip clip = AudioClip.Create("test", 4, 1, 44100, false);
            try
            {
                catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("request-icon", ThemeRoleKind.Sprite, clip)});
                UnityThemeAssetResolver resolver = new UnityThemeAssetResolver(new[]{catalog});
                ThemeTestData.Error(resolver.Prepare(Theme(true)), "UnityThemeAssetTypeMismatch");
                Dictionary<string, object> audioInput = ThemeTestData.Definition();
                ThemeTestData.AddRoles(audioInput, ThemeTestData.Role("action-sound", "audio", "tone"));
                ThemeDefinitionSnapshot audioTheme = new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(audioInput).Value;
                catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("tone", ThemeRoleKind.Audio, clip)});
                IPreparedThemeAssets audioLease = resolver.Prepare(audioTheme).Value;
                Assert.That(((PreparedUnityThemeAssets)audioLease).GetAudio("action-sound"), Is.SameAs(clip));
                audioLease.Dispose();
                Assert.That(clip != null, Is.True);
                catalog.Configure("theme-0001", new[]{new ThemeAssetCatalog.Entry("tone", ThemeRoleKind.Audio, clip), new ThemeAssetCatalog.Entry("tone", ThemeRoleKind.Audio, clip)});
                ThemeTestData.Error(resolver.Prepare(Theme(true)), "InvalidUnityThemeCatalog");
                catalog.Configure("theme-0001", new ThemeAssetCatalog.Entry[0]);
                ThemeTestData.Error(resolver.Prepare(Theme(true)), "MissingUnityThemeAsset");
                ThemeTestData.Error(new UnityThemeAssetResolver(new[]{catalog, catalog}).Prepare(Theme(false)), "DuplicateUnityThemeCatalog");
                Object.DestroyImmediate(catalog);
                ThemeTestData.Error(resolver.Prepare(Theme(false)), "InvalidUnityThemeCatalog");
            }
            finally
            {
                if (catalog != null)
                {
                    Object.DestroyImmediate(catalog);
                }

                Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void TextAssetSource_CopiesMappingAndChecksDestroyedObjectsBeforeAccess()
        {
            TextAsset manifest = new TextAsset("{}");
            TextAsset payload = new TextAsset("{}");
            try
            {
                List<KeyValuePair<string, TextAsset>> values = new List<KeyValuePair<string, TextAsset>>{new KeyValuePair<string, TextAsset>("one.json", payload)};
                TextAssetPackageSource source = new TextAssetPackageSource(manifest, values);
                values.Clear();
                Assert.That(source.ReadManifest().Value.CopyBytes(), Is.EqualTo(new byte[]{123, 125}));
                Assert.That(source.Read("one.json").Value.CopyBytes(), Is.EqualTo(new byte[]{123, 125}));
                ThemeTestData.Error(source.Read("missing.json"), "MissingPresentationPayload");
                TextAssetPackageSource duplicate = new TextAssetPackageSource(manifest, new[]{new KeyValuePair<string, TextAsset>("same", payload), new KeyValuePair<string, TextAsset>("same", payload)});
                ThemeTestData.Error(duplicate.ReadManifest(), "InvalidTextAssetPackage");
                Object.DestroyImmediate(payload);
                ThemeTestData.Error(source.Read("one.json"), "InvalidTextAssetPackage");
                Object.DestroyImmediate(manifest);
                ThemeTestData.Error(source.ReadManifest(), "InvalidTextAssetPackage");
            }
            finally
            {
                if (manifest != null)
                {
                    Object.DestroyImmediate(manifest);
                }

                if (payload != null)
                {
                    Object.DestroyImmediate(payload);
                }
            }
        }

        private static ThemeDefinitionSnapshot Theme(bool icon)
        {
            Dictionary<string, object> input = ThemeTestData.Definition();
            if (icon)
            {
                ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "request-icon"));
            }

            return new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(input).Value;
        }
    }
}
