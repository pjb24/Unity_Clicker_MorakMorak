using System;
using System.Collections.Generic;
using MorakMorak.Presentation;
using UnityEditor;

namespace MorakMorak.Editor
{
    // Changes to a descriptor/source/dependency invalidate proof, rather than silently trusting old metadata.
    public sealed class ThemeCatalogV2SourceChanges : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var changes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in imported) { changes.Add(path); }
            foreach (string path in deleted) { changes.Add(path); }
            foreach (string path in moved) { changes.Add(path); }
            foreach (string path in movedFrom) { changes.Add(path); }
            foreach (string guid in AssetDatabase.FindAssets("t:ThemeAssetCatalogV2"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var catalog = AssetDatabase.LoadAssetAtPath<ThemeAssetCatalogV2>(path);
                if (catalog == null) { continue; }
                bool invalid = false;
                foreach (string dependency in AssetDatabase.GetDependencies(path, true)) { if (dependency != path && changes.Contains(dependency)) { invalid = true; break; } }
                if (invalid) { catalog.ClearValidation(); EditorUtility.SetDirty(catalog); }
            }
        }
    }
}
