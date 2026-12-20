using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class ProductGameRegistry
    {
        private readonly HashSet<string> _active;
        private readonly Dictionary<string, (string Scope, string Status)> _entries;
        public int Revision { get; }

        private ProductGameRegistry(int revision, HashSet<string> active, Dictionary<string, (string Scope, string Status)> entries)
        {
            Revision = revision;
            _active = active;
            _entries = entries;
        }
        public bool Contains(string gameId)
        {
            return gameId != null && _active.Contains(gameId);
        }

        public bool HasSameEntries(ProductGameRegistry other, ProgressSaveValidationWork work)
        {
            work.Visit("migration.target.registry", 3 + _entries.Count * 2);
            if (other == null || Revision != other.Revision || _entries.Count != other._entries.Count)
            {
                return false;
            }

            foreach (var entry in _entries)
            {
                if (!other._entries.TryGetValue(entry.Key, out var value) || value != entry.Value)
                {
                    return false;
                }
            }

            return true;
        }

        public static FeatureValidationResult<ProductGameRegistry> Validate(object value, FeatureCatalog catalog)
        {
            return GameplayModelRules.Result(() =>
            {
                DefinitionValueBudget.CheckBudget(value, "gameRegistry", 65536, 4, 4096, "ProductRegistryBudgetExceeded", "InvalidProductRegistry");
                Dictionary<string, object> root = FeatureInputReader.Object(value, "gameRegistry", false, "registrySchema", "revision", "reuseDeletedNumbers", "entries");
                GameplayModelRules.Require(FeatureInputReader.Version(root["registrySchema"], "gameRegistry.registrySchema") == 1,
                    "UnsupportedProductRegistrySchema", "gameRegistry.registrySchema");
                int revision = FeatureInputReader.Version(root["revision"], "gameRegistry.revision");
                GameplayModelRules.Require(root["reuseDeletedNumbers"] is bool && !(bool)root["reuseDeletedNumbers"], "InvalidProductRegistry", "gameRegistry.reuseDeletedNumbers");
                object[] entries = FeatureInputReader.ArrayValue(root["entries"], "gameRegistry.entries");
                var validated = new Dictionary<string, (string Scope, string Status)>(StringComparer.Ordinal);
                HashSet<string> active = new HashSet<string>(StringComparer.Ordinal);
                foreach (object entry in entries)
                {
                    Dictionary<string, object> row = FeatureInputReader.Object(entry, "gameRegistry.entry", false, "id", "scope", "status");
                    string id = FeatureInputReader.Identifier(row["id"], "game", "gameRegistry.entry.id", catalog.IdentifierRules);
                    string scope = FeatureInputReader.Text(row["scope"], "gameRegistry.entry.scope");
                    string status = FeatureInputReader.Text(row["status"], "gameRegistry.entry.status");
                    GameplayModelRules.Require(!validated.ContainsKey(id), "DuplicateProductGame", "gameRegistry.entry.id", id);
                    GameplayModelRules.Require((scope == "product" || scope == "editor-demo") && (status == "active" || status == "reserved" || status == "deleted"),
                        "InvalidProductRegistry", "gameRegistry.entry", id);
                    GameplayModelRules.Require(scope != "editor-demo" || status != "active", "InvalidProductRegistry", "gameRegistry.entry.status", id);
                    validated.Add(id, (scope, status));
                    if (scope == "product" && status == "active")
                    {
                        active.Add(id);
                    }
                }

                return new ProductGameRegistry(revision, active, validated);
            });
        }
    }
}
