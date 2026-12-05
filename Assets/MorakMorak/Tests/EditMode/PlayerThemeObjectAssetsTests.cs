using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerThemeObjectAssetsTests
    {
        private const string Root = "Assets/MorakMorak/Art/ThemePresentation/";
        private const string ShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader";
        private static GameObject Source(string theme)
        {
            var value = AssetDatabase.LoadAssetAtPath<GameObject>(Root + theme + "Decoration.prefab");
            Assert.That(value != null, Is.True, "Import the authored Prefab before running this suite."); return value;
        }
        private static Shader ObjectShader()
        {
            var value = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Assert.That(value != null, Is.True); return value;
        }
        [TestCase("Warm", "warm-star")]
        [TestCase("Cool", "cool-medal")]
        public void AuthoredObject_IsAnInactiveSpriteOnlyPrefabWithExplicitBorrowedMaterialAndShader(string theme, string image)
        {
            var source = Source(theme); var shader = ObjectShader();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/MorakMorak/Art/ThemeMedia/" + image + ".png");
            var material = AssetDatabase.LoadAssetAtPath<Material>(Root + theme + "Decoration.mat");
            Assert.That(PrefabUtility.GetPrefabAssetType(source), Is.EqualTo(PrefabAssetType.Regular));
            Assert.That(source.activeSelf, Is.False); Assert.That(source.transform.parent, Is.Null); Assert.That(source.transform.childCount, Is.EqualTo(0));
            Assert.That(source.GetComponents<Component>().Length, Is.EqualTo(2));
            Assert.That(source.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
            Assert.That(source.transform.localPosition, Is.EqualTo(Vector3.zero)); Assert.That(source.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(source.transform.localRotation, Is.EqualTo(Quaternion.identity));
            var renderer = source.GetComponent<SpriteRenderer>(); Assert.That(renderer, Is.Not.Null);
            Assert.That(sprite != null && material != null, Is.True); Assert.That(renderer.sprite, Is.SameAs(sprite));
            Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(1)); Assert.That(renderer.sharedMaterial, Is.SameAs(material));
            Assert.That(material.shader, Is.SameAs(shader)); Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            Assert.That(material.GetTexture("_MainTex"), Is.SameAs(sprite.texture)); Assert.That(material.GetFloat("_ZWrite"), Is.EqualTo(0));
            Assert.That(renderer.color, Is.EqualTo(Color.white)); Assert.That(renderer.enabled, Is.True); Assert.That(renderer.sortingOrder, Is.EqualTo(0));
            Assert.That(ThemePrefabRules.Check(source, new[] { shader }), Is.Null);
            Assert.That(ThemePrefabRules.Check(source, new Shader[0]).Code, Is.EqualTo("UnsupportedThemeShader"));
            Assert.That(source.activeSelf, Is.False); Assert.That(renderer.sharedMaterial, Is.SameAs(material));
        }
        private static ThemeDefinitionSnapshot Theme(string id)
        {
            var raw = ThemeTestData.Definition(id); raw["themeSchema"] = 2;
            ThemeTestData.AddRoles(raw, ThemeTestData.Role("scene-decoration", "object-prefab", "scene-object"));
            return GameplayModelTestData.Valid(new ThemeDefinitionValidator(ThemeTestData.Catalog()).Validate(raw));
        }
        private static ThemeAssetCatalogV2 Catalog(ThemeDefinitionSnapshot theme, GameObject source, List<Object> owned,
            Dictionary<string, ThemeAssetCatalogSnapshot> descriptors)
        {
            // Real product Prefab/material/sprite; isolated descriptor until the production catalog is extended in15-5.
            string guid = theme.ThemeId == "theme-0001" ? new string('1', 32) : new string('2', 32);
            var descriptor = new ThemeAssetCatalogSnapshot(theme.ThemeId, theme.Revision,
                new[] { new ThemeAssetCatalogSnapshot.Entry("scene-object", ThemeRoleKind.ObjectPrefab,
                    new ThemeAssetCatalogSnapshot.Reference(guid, "1", typeof(GameObject).FullName, new string('A', 64)), new ThemeAssetCatalogSnapshot.Reference[0]) },
                new ThemeAssetCatalogSnapshot.Effect[0], "product-object-" + theme.ThemeId);
            descriptors.Add(theme.ThemeId, descriptor);
            var text = new TextAsset("{}"); var catalog = ScriptableObject.CreateInstance<ThemeAssetCatalogV2>(); owned.Add(text); owned.Add(catalog);
            catalog.Configure(text, new[] { new ThemeAssetCatalogV2.Binding(guid, "1", source) }); catalog.RecordEditorValidation(descriptor.Fingerprint); return catalog;
        }
        [Test]
        public void RealPrefabInstances_WarmCoolWarmOffPreserveOriginalsAndAuthoredTransformsAfterStaleCancel()
        {
            var owned = new List<Object>();
            try
            {
                var warm = Source("Warm"); var cool = Source("Cool"); var shader = ObjectShader();
                var warmSprite = warm.GetComponent<SpriteRenderer>().sprite; var coolSprite = cool.GetComponent<SpriteRenderer>().sprite;
                var warmMaterial = warm.GetComponent<SpriteRenderer>().sharedMaterial; var coolMaterial = cool.GetComponent<SpriteRenderer>().sharedMaterial;
                var warmTexture = warmMaterial.GetTexture("_MainTex"); var coolTexture = coolMaterial.GetTexture("_MainTex");
                var anchor = new GameObject("test-product-object-anchor"); owned.Add(anchor);
                // Test-only copies model preplaced slots. Product runtime never instantiates Prefabs.
                var warmInstance = Object.Instantiate(warm); owned.Add(warmInstance); warmInstance.transform.SetParent(anchor.transform, false);
                var coolInstance = Object.Instantiate(cool); owned.Add(coolInstance); coolInstance.transform.SetParent(anchor.transform, false);
                var position = new Vector3(-0.75f, 0.15f, 0); var scale = new Vector3(0.75f, 0.75f, 1); var rotation = Quaternion.Euler(0, 0, 10);
                foreach (var instance in new[] { warmInstance, coolInstance })
                { instance.transform.localPosition = position; instance.transform.localScale = scale; instance.transform.localRotation = rotation; Assert.That(instance.activeSelf, Is.False); }
                var warmTheme = Theme("theme-0001"); var coolTheme = Theme("theme-0002"); var descriptors = new Dictionary<string, ThemeAssetCatalogSnapshot>();
                var resolver = new VersionedUnityThemeAssetResolver(null,
                    new[] { Catalog(warmTheme, warm, owned, descriptors), Catalog(coolTheme, cool, owned, descriptors) }, descriptors, new[] { shader });
                using (var host = new UnityThemeObjectDecorationHost(anchor.transform,
                    new[] { new UnityThemeObjectDecorationHost.Variant(warmTheme.ThemeId, warm, warmInstance),
                        new UnityThemeObjectDecorationHost.Variant(coolTheme.ThemeId, cool, coolInstance) }, new[] { shader }))
                using (var coordinator = new ThemeDecorationCoordinator(new GameplayModelTestData().Stamp, resolver, host))
                {
                    var retired = new List<PreparedThemeDecoration>();
                    foreach (var selection in new[] { warmTheme, coolTheme, warmTheme, null })
                    {
                        var candidate = GameplayModelTestData.Valid(coordinator.Prepare(selection, new[] { "scene-decoration" }, selection == null ? null : descriptors[selection.ThemeId]));
                        GameplayModelTestData.Valid(coordinator.Publish(candidate));
                        foreach (var old in retired) { Assert.That(old.IsValid, Is.False); Assert.That(coordinator.Cancel(old), Is.False); }
                        retired.Add(candidate);
                        Assert.That(warmInstance.activeSelf, Is.EqualTo(ReferenceEquals(selection, warmTheme)));
                        Assert.That(coolInstance.activeSelf, Is.EqualTo(ReferenceEquals(selection, coolTheme)));
                        foreach (var instance in new[] { warmInstance, coolInstance })
                        {
                            Assert.That(instance.transform.parent, Is.SameAs(anchor.transform)); Assert.That(instance.transform.localPosition, Is.EqualTo(position));
                            Assert.That(instance.transform.localScale, Is.EqualTo(scale)); Assert.That(instance.transform.localRotation, Is.EqualTo(rotation));
                        }
                        Assert.That(warm.activeSelf || cool.activeSelf, Is.False);
                        Assert.That(warm.transform.parent, Is.Null); Assert.That(cool.transform.parent, Is.Null);
                        Assert.That(warm.transform.localPosition, Is.EqualTo(Vector3.zero)); Assert.That(cool.transform.localPosition, Is.EqualTo(Vector3.zero));
                        Assert.That(warm.GetComponent<SpriteRenderer>().sprite, Is.SameAs(warmSprite)); Assert.That(cool.GetComponent<SpriteRenderer>().sprite, Is.SameAs(coolSprite));
                        Assert.That(warm.GetComponent<SpriteRenderer>().sharedMaterial, Is.SameAs(warmMaterial)); Assert.That(cool.GetComponent<SpriteRenderer>().sharedMaterial, Is.SameAs(coolMaterial));
                        Assert.That(warmMaterial.GetTexture("_MainTex"), Is.SameAs(warmTexture)); Assert.That(coolMaterial.GetTexture("_MainTex"), Is.SameAs(coolTexture));
                        Assert.That(warmMaterial.shader, Is.SameAs(shader)); Assert.That(coolMaterial.shader, Is.SameAs(shader));
                    }
                }
                Assert.That(warmInstance.activeSelf || coolInstance.activeSelf, Is.False);
                Assert.That(warm != null && cool != null && warmMaterial != null && coolMaterial != null && warmSprite != null && coolSprite != null, Is.True);
            }
            finally { for (int i = owned.Count - 1; i >= 0; i--) { if (owned[i] != null) { Object.DestroyImmediate(owned[i]); } } }
        }
    }
}
