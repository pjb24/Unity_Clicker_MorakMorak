using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class IdentifierCatalog
    {
        private readonly Dictionary<string, string> _contentCategories;
        private readonly HashSet<string> _features;
        private readonly HashSet<string> _themes;
        public IdentifierCatalog(IDictionary<string, string> contentCategories, IEnumerable<string> features, IEnumerable<string> themes)
        {
            if (contentCategories == null || features == null || themes == null)
            {
                throw new ArgumentNullException("catalog input");
            }

            _contentCategories = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> category in contentCategories)
            {
                if (category.Key.Length > 91 || !Regex.IsMatch(category.Key, @"\A[a-z]+(?:-[a-z]+)*\z") || category.Key == "game" || category.Key == "feature" || category.Key == "theme" || category.Key == "slot" || System.Array.IndexOf(new[]{"resource", "automation", "upgrade", "item", "achievement", "condition", "milestone", "reward", "effect"}, category.Value) < 0)
                {
                    throw new PolicyException("InvalidCategoryRegistry");
                }

                _contentCategories.Add(category.Key, category.Value);
            }

            _features = ReadRegistry(features, "feature", "DuplicateFeatureRegistryEntry");
            _themes = ReadRegistry(themes, "theme", "DuplicateThemeRegistryEntry");
        }

        public bool TryGetContentKind(string prefix, out string kind)
        {
            return _contentCategories.TryGetValue(prefix, out kind);
        }

        public bool HasFeature(string id)
        {
            return _features.Contains(id);
        }

        public bool HasTheme(string id)
        {
            return _themes.Contains(id);
        }

        public bool HasContentKind(string kind)
        {
            return _contentCategories.ContainsValue(kind);
        }

        internal bool Matches(IdentifierCatalog other, ProgressSaveValidationWork work)
        {
            work.Visit("migration.target.catalog", 3 + _contentCategories.Count * 2 + _features.Count + _themes.Count
                + other._features.Count + other._themes.Count);
            if (_contentCategories.Count != other._contentCategories.Count || !_features.SetEquals(other._features) || !_themes.SetEquals(other._themes))
            {
                return false;
            }

            foreach (var category in _contentCategories)
            {
                if (!other._contentCategories.TryGetValue(category.Key, out string kind) || kind != category.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private static HashSet<string> ReadRegistry(IEnumerable<string> values, string prefix, string duplicateError)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in values)
            {
                if (value == null || !Regex.IsMatch(value, @"\A" + prefix + @"-[0-9]{4}\z") || value.EndsWith("-0000", StringComparison.Ordinal))
                {
                    throw new PolicyException("InvalidIdentifier");
                }

                if (!result.Add(value))
                {
                    throw new PolicyException(duplicateError);
                }
            }

            return result;
        }
    }
}
