using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class PresentationDataCodec : IPresentationDataCodec
    {
        private readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
        public FeatureValidationResult<object> Parse(PresentationDocumentKind kind, string text)
        {
            int characters, bytes, depth;
            if (!Limits(kind, out characters, out bytes, out depth))
            {
                return Fail<object>("UnsupportedPresentationDocumentKind", "kind");
            }

            if (text == null || text.Length > characters)
            {
                return Fail<object>(text == null ? "InvalidJson" : "PresentationJsonBudgetExceeded", "text");
            }

            try
            {
                if (_utf8.GetByteCount(text) > bytes)
                {
                    return Fail<object>("PresentationJsonBudgetExceeded", "text");
                }
            }
            catch (EncoderFallbackException)
            {
                return Fail<object>("InvalidPresentationEncoding", "text");
            }

            FeatureValidationResult<object> parsed = StrictJson.Parse(text, characters, depth, "PresentationJsonBudgetExceeded", "document", true);
            if (parsed.IsValid && !(parsed.Value is IDictionary<string, object>))
            {
                return Fail<object>("InvalidShape", "document");
            }

            return parsed;
        }

        public FeatureValidationResult<object> Decode(PresentationDocumentKind kind, byte[] bytes)
        {
            int characters, maximumBytes, depth;
            if (!Limits(kind, out characters, out maximumBytes, out depth))
            {
                return Fail<object>("UnsupportedPresentationDocumentKind", "kind");
            }

            if (bytes == null || bytes.Length > maximumBytes)
            {
                return Fail<object>(bytes == null ? "MissingPresentationBytes" : "PresentationJsonBudgetExceeded", "bytes");
            }

            try
            {
                int start = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
                return Parse(kind, _utf8.GetString(bytes, start, bytes.Length - start));
            }
            catch (DecoderFallbackException)
            {
                return Fail<object>("InvalidPresentationEncoding", "bytes");
            }
        }

        public FeatureValidationResult<string> EncodeTheme(ThemeDefinitionSnapshot theme, bool readable = false)
        {
            if (theme == null || theme.Schema != 1 && theme.Schema != 2)
            {
                return Fail<string>("UnsupportedThemeSchema", "theme.themeSchema");
            }

            StringBuilder text = new StringBuilder(readable ? "{\n  \"themeSchema\": " : "{\"themeSchema\":").Append(theme.Schema).Append(readable ? ",\n  \"themeId\": " : ",\"themeId\":");
            StrictJson.Quote(text, theme.ThemeId);
            text.Append(readable ? ",\n  \"themeRevision\": " : ",\"themeRevision\":").Append(theme.Revision.ToString(CultureInfo.InvariantCulture)).Append(readable ? ",\n  \"roles\": [" : ",\"roles\":[");
            bool first = true;
            foreach (ThemeRoleValue role in theme.Roles.Values)
            {
                if (theme.Schema == 1 && role.Kind != ThemeRoleKind.Text && role.Kind != ThemeRoleKind.Color && role.Kind != ThemeRoleKind.Sprite && role.Kind != ThemeRoleKind.Audio)
                { return Fail<string>("ThemeRoleKindMismatch", "theme.roles"); }
                if (!first)
                {
                    text.Append(',');
                }

                first = false;
                string kind;
                switch (role.Kind)
                {
                    case ThemeRoleKind.Text:
                        kind = "text";
                        break;
                    case ThemeRoleKind.Color:
                        kind = "color";
                        break;
                    case ThemeRoleKind.Sprite:
                        kind = "sprite";
                        break;
                    case ThemeRoleKind.Audio:
                        kind = "audio";
                        break;
                    case ThemeRoleKind.UiTemplate: kind = "ui-template"; break;
                    case ThemeRoleKind.ObjectPrefab: kind = "object-prefab"; break;
                    case ThemeRoleKind.EffectPrefab: kind = "effect-prefab"; break;
                    default:
                        return Fail<string>("ThemeRoleKindMismatch", "theme.roles");
                }

                text.Append(readable ? "\n    {\n      \"key\": " : "{\"key\":");
                StrictJson.Quote(text, role.Key);
                text.Append(readable ? ",\n      \"kind\": " : ",\"kind\":");
                StrictJson.Quote(text, kind);
                text.Append(readable ? ",\n      \"value\": " : ",\"value\":");
                StrictJson.Quote(text, role.Value);
                text.Append(readable ? "\n    }" : "}");
            }

            text.Append(readable ? (first ? "]\n}\n" : "\n  ]\n}\n") : "]}");
            return CheckedEncoding(PresentationDocumentKind.Theme, text.ToString());
        }

        public FeatureValidationResult<string> EncodeSelection(ThemeSelectionSnapshot selection)
        {
            if (selection == null || selection.Schema != 1)
            {
                return Fail<string>("UnsupportedThemeSelectionSchema", "selection.selectionSchema");
            }

            string mode;
            switch (selection.Mode)
            {
                case ThemeSelectionMode.Configured:
                    mode = "Configured";
                    break;
                case ThemeSelectionMode.Off:
                    mode = "Off";
                    break;
                case ThemeSelectionMode.Explicit:
                    mode = "Explicit";
                    break;
                default:
                    return Fail<string>("UnknownThemeSelectionMode", "selection.mode");
            }

            if (selection.Mode == ThemeSelectionMode.Explicit ? selection.ThemeId == null : selection.ThemeId != null)
            {
                return Fail<string>("InvalidThemeSelection", "selection.themeId");
            }

            StringBuilder text = new StringBuilder("{\"selectionSchema\":1,\"mode\":");
            StrictJson.Quote(text, mode);
            if (selection.Mode == ThemeSelectionMode.Explicit)
            {
                text.Append(",\"themeId\":");
                StrictJson.Quote(text, selection.ThemeId);
            }

            text.Append('}');
            return CheckedEncoding(PresentationDocumentKind.Selection, text.ToString());
        }

        public string Hash(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            using (SHA256 algorithm = SHA256.Create())
            {
                return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "");
            }
        }

        private FeatureValidationResult<string> CheckedEncoding(PresentationDocumentKind kind, string text)
        {
            FeatureValidationResult<object> parsed = Parse(kind, text);
            return parsed.IsValid ? FeatureValidationResult<string>.Success(text) : FeatureValidationResult<string>.Failure(parsed.Error);
        }

        private static bool Limits(PresentationDocumentKind kind, out int characters, out int bytes, out int depth)
        {
            characters = ConfigurationJsonCodec.MaximumCharacters;
            bytes = characters * 4;
            depth = ConfigurationJsonCodec.MaximumDepth;
            switch (kind)
            {
                case PresentationDocumentKind.Theme:
                    characters = PresentationDataLimits.ThemeCharacters;
                    bytes = PresentationDataLimits.ThemeBytes;
                    depth = PresentationDataLimits.ThemeDepth;
                    return true;
                case PresentationDocumentKind.Selection:
                    characters = PresentationDataLimits.SelectionCharacters;
                    bytes = PresentationDataLimits.SelectionBytes;
                    depth = PresentationDataLimits.SelectionDepth;
                    return true;
                case PresentationDocumentKind.ThemeAssets:
                    characters = ThemeV2Limits.CatalogCharacters;
                    bytes = ThemeV2Limits.CatalogBytes;
                    depth = ThemeV2Limits.CatalogDepth;
                    return true;
                case PresentationDocumentKind.Manifest:
                    characters = PresentationDataLimits.ManifestCharacters;
                    bytes = PresentationDataLimits.ManifestBytes;
                    depth = PresentationDataLimits.ManifestDepth;
                    return true;
                case PresentationDocumentKind.IdentifierProfile:
                case PresentationDocumentKind.FeatureGraph:
                case PresentationDocumentKind.Configuration:
                    return true;
                default:
                    return false;
            }
        }

        private static FeatureValidationResult<T> Fail<T>(string code, string field)
            where T : class
        {
            return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, field));
        }
    }
}
