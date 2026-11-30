using System;
using System.Collections.Generic;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    // In-memory authoring preview only. Does not overwrite source/generated files or issue IDs.
    public sealed class PresentationPackageOverlaySource : IPresentationPackageSource
    {
        private readonly IPresentationPackageSource _original;
        private readonly Dictionary<string, byte[]> _replacements = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly byte[] _manifest;
        public PresentationPackageOverlaySource(IPresentationPackageSource original, PresentationPackageManifest manifest, IDictionary<string, string> replacements)
        {
            if (original == null || manifest == null || replacements == null)
            {
                throw new ArgumentNullException("overlay input");
            }

            if (manifest.Schema != 1)
            {
                throw new ArgumentException("Unsupported overlay manifest schema.");
            }

            _original = original;
            UTF8Encoding utf8 = new UTF8Encoding(false, true);
            HashSet<string> remaining = new HashSet<string>(replacements.Keys, StringComparer.Ordinal);
            StringBuilder text = new StringBuilder("{\"packageSchema\":1,\"scope\":");
            StrictJson.Quote(text, manifest.Scope);
            text.Append(",\"entries\":[");
            bool first = true;
            foreach (PresentationPackageEntry entry in manifest.Entries)
            {
                string replacement;
                string payloadHash = entry.PayloadSha256, sourceHash = entry.SourceSha256;
                if (replacements.TryGetValue(entry.PayloadPath, out replacement))
                {
                    if (entry.Kind != PresentationDocumentKind.Configuration && entry.Kind != PresentationDocumentKind.Theme && entry.Kind != PresentationDocumentKind.Selection)
                    {
                        throw new ArgumentException("Only registered authoring documents may be overlaid.");
                    }

                    byte[] bytes = utf8.GetBytes(replacement);
                    _replacements.Add(entry.PayloadPath, bytes);
                    remaining.Remove(entry.PayloadPath);
                    payloadHash = sourceHash = new PresentationDataCodec().Hash(bytes);
                }

                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                text.Append("{\"kind\":");
                StrictJson.Quote(text, Kind(entry.Kind));
                text.Append(",\"key\":");
                StrictJson.Quote(text, entry.Key);
                text.Append(",\"sourcePath\":");
                StrictJson.Quote(text, entry.SourcePath);
                text.Append(",\"sourceSha256\":");
                StrictJson.Quote(text, sourceHash);
                text.Append(",\"payloadPath\":");
                StrictJson.Quote(text, entry.PayloadPath);
                text.Append(",\"payloadSha256\":");
                StrictJson.Quote(text, payloadHash);
                text.Append('}');
            }

            if (remaining.Count != 0)
            {
                throw new ArgumentException("Unknown overlay payload path.");
            }

            text.Append("]}");
            _manifest = utf8.GetBytes(text.ToString());
        }

        public FeatureValidationResult<PresentationPackageFile> ReadManifest()
        {
            return FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(_manifest));
        }

        public FeatureValidationResult<PresentationPackageFile> Read(string path)
        {
            byte[] bytes;
            return path != null && _replacements.TryGetValue(path, out bytes) ? FeatureValidationResult<PresentationPackageFile>.Success(new PresentationPackageFile(bytes)) : _original.Read(path);
        }

        private static string Kind(PresentationDocumentKind kind)
        {
            switch (kind)
            {
                case PresentationDocumentKind.IdentifierProfile:
                    return "identifier-profile";
                case PresentationDocumentKind.FeatureGraph:
                    return "feature-graph";
                case PresentationDocumentKind.Configuration:
                    return "configuration";
                case PresentationDocumentKind.Theme:
                    return "theme";
                case PresentationDocumentKind.Selection:
                    return "selection";
                case PresentationDocumentKind.ThemeAssets:
                    return "theme-assets";
                default:
                    throw new ArgumentException("Unsupported manifest entry kind.");
            }
        }
    }
}
