using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class PresentationPackageTestData : IPresentationPackageSource
    {
        internal readonly Dictionary<string, byte[]> Payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        internal readonly List<PresentationPackageEntry> Entries = new List<PresentationPackageEntry>();
        internal string OverrideManifest;
        internal string FailPath;
        internal string Scope = "editor-demo";
        internal int Schema = 1;
        internal static string ActualRoot()
        {
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string name = File.ReadAllText(Path.Combine(root, "Assets/MorakMorak/Generated/Presentation/current-package.txt"));
            return Path.Combine(root, "Assets/MorakMorak/Generated/Presentation", name);
        }

        internal PresentationPackageTestData(bool actualPackage = false)
        {
            string root = ActualRoot();
            if (actualPackage)
            {
                PresentationPackageFileSource source = new PresentationPackageFileSource(root);
                object value = new PresentationDataCodec().Decode(PresentationDocumentKind.Manifest, source.ReadManifest().Value.CopyBytes()).Value;
                PresentationPackageManifest manifest = new MorakMorak.Core.PresentationPackageValidator().Validate(value).Value;
                Scope = manifest.Scope;
                foreach (PresentationPackageEntry entry in manifest.Entries)
                {
                    Entries.Add(entry);
                    Payloads.Add(entry.PayloadPath, source.Read(entry.PayloadPath).Value.CopyBytes());
                }

                return;
            }

            byte[] profileBytes = File.ReadAllBytes(Path.Combine(root, "profile.json"));
            var profile = (Dictionary<string, object>)new PresentationDataCodec().Decode(PresentationDocumentKind.IdentifierProfile, profileBytes).Value;
            int profileSchema = Convert.ToInt32(profile["identifierPolicySchema"], System.Globalization.CultureInfo.InvariantCulture);
            Add("identifier-profile", "identifiers", profileBytes, profileSchema);
            Add("feature-graph", "dependencies", File.ReadAllBytes(Path.Combine(root, "graph.json")));
            string configuration = "{\"definitionSchema\":1,\"gameId\":\"game-0001\",\"contentRevision\":1,\"themeId\":\"theme-0001\",\"featureFlags\":[{\"id\":\"feature-0005\",\"requested\":true},{\"id\":\"feature-0006\",\"requested\":true}],\"contents\":[]}";
            Add("configuration", "game-0001", Encoding.UTF8.GetBytes(configuration));
        }

        internal void AddTheme(string id = "theme-0001", bool asset = false)
        {
            Dictionary<string, object> input = ThemeTestData.Definition(id);
            if (asset)
            {
                ThemeTestData.AddRoles(input, ThemeTestData.Role("action-icon", "sprite", "request-icon"));
            }

            MorakMorak.Core.FeatureCatalog catalog = ThemeTestData.Catalog();
            string text = new PresentationDataCodec().EncodeTheme(new MorakMorak.Core.ThemeDefinitionValidator(catalog).Validate(input).Value).Value;
            Add("theme", id, Encoding.UTF8.GetBytes(text));
        }

        internal void Add(string kind, string key, byte[] bytes, int documentSchema = 1)
        {
            PresentationDocumentKind type;
            switch (kind)
            {
                case "identifier-profile":
                    type = PresentationDocumentKind.IdentifierProfile;
                    break;
                case "feature-graph":
                    type = PresentationDocumentKind.FeatureGraph;
                    break;
                case "configuration":
                    type = PresentationDocumentKind.Configuration;
                    break;
                case "theme":
                    type = PresentationDocumentKind.Theme;
                    break;
                case "selection":
                    type = PresentationDocumentKind.Selection;
                    break;
                default:
                    type = PresentationDocumentKind.ThemeAssets;
                    break;
            }

            string path = kind + "/" + key + ".json";
            string hash = new PresentationDataCodec().Hash(bytes);
            Payloads[path] = (byte[])bytes.Clone();
            Entries.Add(new PresentationPackageEntry(type, key, "authoring/" + path, hash, path, hash, documentSchema));
        }

        internal string Manifest()
        {
            if (OverrideManifest != null)
            {
                return OverrideManifest;
            }

            List<string> rows = new List<string>();
            foreach (PresentationPackageEntry entry in Entries)
            {
                string kind;
                switch (entry.Kind)
                {
                    case PresentationDocumentKind.IdentifierProfile:
                        kind = "identifier-profile";
                        break;
                    case PresentationDocumentKind.FeatureGraph:
                        kind = "feature-graph";
                        break;
                    case PresentationDocumentKind.Configuration:
                        kind = "configuration";
                        break;
                    case PresentationDocumentKind.Theme:
                        kind = "theme";
                        break;
                    case PresentationDocumentKind.Selection:
                        kind = "selection";
                        break;
                    default:
                        kind = "theme-assets";
                        break;
                }

                rows.Add("{\"kind\":" + Quote(kind) + ",\"key\":" + Quote(entry.Key) + ",\"sourcePath\":" + Quote(entry.SourcePath) + ",\"sourceSha256\":" + Quote(entry.SourceSha256) + ",\"payloadPath\":" + Quote(entry.PayloadPath) + ",\"payloadSha256\":" + Quote(entry.PayloadSha256) + (Schema == 2 ? ",\"documentSchema\":" + entry.DocumentSchema : "") + "}");
            }

            return "{\"packageSchema\":" + Schema + ",\"scope\":" + Quote(Scope) + ",\"entries\":[" + string.Join(",", rows) + "]}";
        }

        public FeatureValidationResult<PresentationPackageFile> ReadManifest()
        {
            return FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(Encoding.UTF8.GetBytes(Manifest())));
        }

        public FeatureValidationResult<PresentationPackageFile> Read(string path)
        {
            byte[] bytes;
            return path == FailPath || !Payloads.TryGetValue(path, out bytes) ? FeatureValidationResult<PresentationPackageFile>.Failure(new FeatureDiagnostic("FixtureReadFailed", path)) : FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(bytes));
        }

        private static string Quote(string text)
        {
            return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
