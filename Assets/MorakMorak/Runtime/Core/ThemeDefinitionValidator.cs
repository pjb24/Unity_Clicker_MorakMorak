using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class ThemeDefinitionValidator
    {
        private readonly FeatureCatalog _catalog;

        public ThemeDefinitionValidator(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        public FeatureValidationResult<ThemeDefinitionSnapshot> Validate(object value)
        {
            return ValidateAt(value, "theme");
        }

        internal FeatureValidationResult<ThemeDefinitionSnapshot> ValidateAt(object value, string field)
        {
            string themeId = null;
            try
            {
                ThemeValueReader.CheckBudget(value, field, ThemeValidationLimits.MaximumCharacters, ThemeValidationLimits.MaximumDepth);
                Dictionary<string, object> root = ThemeValueReader.Object(value, field, "themeSchema", "themeId", "themeRevision", "roles");
                int schema = FeatureInputReader.Version(root["themeSchema"], field + ".themeSchema");
                if (schema != 1 && schema != 2)
                {
                    FeatureInputReader.Fail("UnsupportedThemeSchema", field + ".themeSchema");
                }

                themeId = ThemeValueReader.RegisteredId(root["themeId"], field + ".themeId", _catalog);
                int revision = FeatureInputReader.Version(root["themeRevision"], field + ".themeRevision");
                object[] rows = FeatureInputReader.ArrayValue(root["roles"], field + ".roles");
                if (rows.Length > (schema == 1 ? ThemeValidationLimits.MaximumRoles : ThemeV2Limits.MaximumRoles))
                {
                    FeatureInputReader.Fail("ThemeRoleBudgetExceeded", field + ".roles");
                }

                List<ThemeRoleValue> roles = new List<ThemeRoleValue>();
                HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
                Dictionary<string, ThemeRoleKind> assets = new Dictionary<string, ThemeRoleKind>(StringComparer.Ordinal);
                for (int index = 0; index < rows.Length; index++)
                {
                    string path = ThemeValueReader.Index(field + ".roles", index);
                    Dictionary<string, object> row = ThemeValueReader.Object(rows[index], path, "key", "kind", "value");
                    string key = FeatureInputReader.Text(row["key"], path + ".key");
                    ThemeRoleKind expected = RoleKind(key, path + ".key", schema);
                    if (!keys.Add(key))
                    {
                        FeatureInputReader.Fail("DuplicateThemeRole", path + ".key", themeId, key);
                    }

                    string kind = FeatureInputReader.Text(row["kind"], path + ".kind");
                    if (!MatchesKind(expected, kind))
                    {
                        FeatureInputReader.Fail("ThemeRoleKindMismatch", path + ".kind", themeId, key);
                    }

                    string text = FeatureInputReader.Text(row["value"], path + ".value");
                    ThemeRgba color = null;
                    if (expected == ThemeRoleKind.Text)
                    {
                        if (text.Length > ThemeValidationLimits.MaximumTextCharacters
                            || text.IndexOfAny(new[] { '\0', '\r', '\v', '\f', '\u0085', '\u2028', '\u2029' }) >= 0)
                        {
                            FeatureInputReader.Fail("InvalidThemeText", path + ".value", themeId, key);
                        }
                    }
                    else if (expected == ThemeRoleKind.Color)
                    {
                        color = ReadColor(text, path + ".value");
                    }
                    else
                    {
                        ReadAssetKey(text, path + ".value");
                        ThemeRoleKind previous;
                        if (assets.TryGetValue(text, out previous) && previous != expected)
                        {
                            FeatureInputReader.Fail("ConflictingThemeAssetReference", path + ".value", themeId, text);
                        }

                        assets[text] = expected;
                    }

                    roles.Add(new ThemeRoleValue(key, expected, text, color));
                }

                foreach (string required in new[] { "accent", "action-label", "background", "foreground", "title" })
                {
                    if (!keys.Contains(required))
                    {
                        FeatureInputReader.Fail("MissingThemeRole", field + ".roles", themeId, required);
                    }
                }

                return FeatureValidationResult<ThemeDefinitionSnapshot>.Success(new ThemeDefinitionSnapshot(schema, themeId, revision, roles));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<ThemeDefinitionSnapshot>.Failure(ThemeValueReader.WithTarget(error.Diagnostic, themeId));
            }
        }

        private static ThemeRoleKind RoleKind(string key, string field, int schema)
        {
            if (schema == 2)
            {
                switch (key)
                {
                    case "purchase-icon": return ThemeRoleKind.Sprite;
                    case "purchase-sound": return ThemeRoleKind.Audio;
                    case "tap-surface":
                    case "automation-row": return ThemeRoleKind.UiTemplate;
                    case "scene-decoration": return ThemeRoleKind.ObjectPrefab;
                    case "tap-success-effect":
                    case "purchase-success-effect": return ThemeRoleKind.EffectPrefab;
                }
            }
            switch (key)
            {
                case "title":
                case "action-label":
                    return ThemeRoleKind.Text;
                case "background":
                case "foreground":
                case "accent":
                    return ThemeRoleKind.Color;
                case "action-icon":
                    return ThemeRoleKind.Sprite;
                case "action-sound":
                    return ThemeRoleKind.Audio;
                default:
                    FeatureInputReader.Fail("UnknownThemeRole", field, null, key);
                    return ThemeRoleKind.Text;
            }
        }

        private static bool MatchesKind(ThemeRoleKind expected, string value)
        {
            return expected == ThemeRoleKind.Text && value == "text" || expected == ThemeRoleKind.Color && value == "color"
                || expected == ThemeRoleKind.Sprite && value == "sprite" || expected == ThemeRoleKind.Audio && value == "audio"
                || expected == ThemeRoleKind.UiTemplate && value == "ui-template" || expected == ThemeRoleKind.ObjectPrefab && value == "object-prefab"
                || expected == ThemeRoleKind.EffectPrefab && value == "effect-prefab";
        }

        private static ThemeRgba ReadColor(string text, string field)
        {
            if (text.Length != 9 || text[0] != '#' || text[7] != 'F' || text[8] != 'F')
            {
                FeatureInputReader.Fail("InvalidThemeColor", field);
            }

            byte[] channels = new byte[4];
            for (int index = 0; index < 4; index++)
            {
                channels[index] = (byte)(Hex(text[1 + index * 2], field) * 16 + Hex(text[2 + index * 2], field));
            }

            return new ThemeRgba(channels[0], channels[1], channels[2], channels[3]);
        }

        private static int Hex(char value, string field)
        {
            if (value >= '0' && value <= '9')
            {
                return value - '0';
            }

            if (value >= 'A' && value <= 'F')
            {
                return value - 'A' + 10;
            }

            FeatureInputReader.Fail("InvalidThemeColor", field);
            return 0;
        }

        private static void ReadAssetKey(string text, string field)
        {
            if (text.Length > ThemeValidationLimits.MaximumAssetKeyCharacters)
            {
                FeatureInputReader.Fail("InvalidThemeAssetKey", field);
            }

            bool needsLetter = true;
            foreach (char value in text)
            {
                if (value >= 'a' && value <= 'z')
                {
                    needsLetter = false;
                }
                else if (value == '-' && !needsLetter)
                {
                    needsLetter = true;
                }
                else
                {
                    FeatureInputReader.Fail("InvalidThemeAssetKey", field);
                }
            }

            if (needsLetter)
            {
                FeatureInputReader.Fail("InvalidThemeAssetKey", field);
            }
        }
    }
}
