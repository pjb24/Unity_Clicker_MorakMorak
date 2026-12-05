using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public static class ThemePrefabRules
    {
        public static FeatureDiagnostic Check(GameObject root, Shader[] hostShaders)
        {
            if (root == null) { return Error("MissingThemeAsset"); }
            var nodes = new Stack<KeyValuePair<Transform, int>>(); nodes.Push(new KeyValuePair<Transform, int>(root.transform, 1));
            int objects = 0, components = 0, renderers = 0, materials = 0, systems = 0, particles = 0;
            while (nodes.Count > 0)
            {
                var next = nodes.Pop();
                if (++objects > ThemeV2Limits.PrefabObjects || next.Value > ThemeV2Limits.PrefabDepth) { return Error("ThemePrefabBudgetExceeded"); }
                foreach (Component component in next.Key.GetComponents<Component>())
                {
                    if (++components > ThemeV2Limits.Components) { return Error("ThemePrefabBudgetExceeded"); }
                    if (component == null) { return Error("UnsupportedThemeComponent"); }
                    Type type = component.GetType();
                    if (type != typeof(Transform) && type != typeof(SpriteRenderer) && type != typeof(MeshFilter) && type != typeof(MeshRenderer)
                        && type != typeof(ParticleSystem) && type != typeof(ParticleSystemRenderer)) { return Error("UnsupportedThemeComponent"); }
                    var renderer = component as Renderer;
                    if (renderer != null)
                    {
                        if (++renderers > ThemeV2Limits.Renderers) { return Error("ThemePrefabBudgetExceeded"); }
                        foreach (Material material in renderer.sharedMaterials)
                        {
                            if (++materials > ThemeV2Limits.MaterialSlots) { return Error("ThemePrefabBudgetExceeded"); }
                            if (material == null || hostShaders == null || Array.IndexOf(hostShaders, material.shader) < 0) { return Error("UnsupportedThemeShader"); }
                        }
                    }
                    var system = component as ParticleSystem;
                    if (system != null)
                    {
                        var main = system.main;
                        if (++systems > ThemeV2Limits.ParticleSystems || main.maxParticles > ThemeV2Limits.Particles - particles) { return Error("ThemeEffectBudgetExceeded"); }
                        particles += main.maxParticles;
                        if (main.loop || main.playOnAwake || main.stopAction != ParticleSystemStopAction.None || system.collision.enabled || system.trigger.enabled || system.subEmitters.subEmittersCount != 0) { return Error("UnsafeThemeParticleSettings"); }
                    }
                }
                for (int index = 0; index < next.Key.childCount; index++)
                {
                    if (nodes.Count >= ThemeV2Limits.PrefabObjects) { return Error("ThemePrefabBudgetExceeded"); }
                    nodes.Push(new KeyValuePair<Transform, int>(next.Key.GetChild(index), next.Value + 1));
                }
            }
            return null;
        }
        private static FeatureDiagnostic Error(string code) { return new FeatureDiagnostic(code, "theme.prefab"); }
    }
}
