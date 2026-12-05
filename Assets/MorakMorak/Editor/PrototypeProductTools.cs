using System;
using System.IO;
using System.Text;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using UnityEditor;
using UnityEngine;

namespace MorakMorak.Editor
{
    public static class PrototypeProductTools
    {
        [MenuItem("MorakMorak/Configuration/Refresh Runtime Identifier Profile")]
        public static void RefreshIdentifierProfile()
        {
            string project = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string source = File.ReadAllText(Path.Combine(project, "AI/00_Project/IDENTIFIER_POLICY.json")).Replace("\r\n", "\n");
            var parsed = new ConfigurationJsonCodec().Parse(source);
            if (!parsed.IsValid) { throw new InvalidOperationException(parsed.Error.Code); }
            var catalog = FeatureCatalog.FromIdentifierProfile(parsed.Value);
            if (!catalog.IsValid) { throw new InvalidOperationException(catalog.Error.Code); }
            const string asset = "Assets/MorakMorak/Policies/IdentifierProfile.json";
            string target = Path.Combine(project, asset);
            if (!File.Exists(target) || File.ReadAllText(target) != source) { File.WriteAllText(target, source, new UTF8Encoding(false)); }
            AssetDatabase.ImportAsset(asset);
            Debug.Log("[PrototypeProductTools] Runtime identifier profile refreshed from the canonical profile.");
        }
    }
}
