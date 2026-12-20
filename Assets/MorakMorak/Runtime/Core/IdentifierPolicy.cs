using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Validates detached definition/save-header/rename candidates; never mutates live state.
    public sealed class IdentifierPolicy
    {
        private readonly IdentifierCatalog _catalog;
        public IdentifierPolicy(IdentifierCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        public void Validate(object value, string kind)
        {
            if (kind != "game" && kind != "feature" && kind != "theme" && kind != "slot" && kind != "content")
            {
                throw new PolicyException("UnknownIdentifierKind");
            }

            string prefix = IdentifierSyntax.ReadPrefix(value);
            if (prefix == null)
            {
                throw new PolicyException("InvalidIdentifier");
            }

            string contentKind;
            if (kind == "content" ? !_catalog.TryGetContentKind(prefix, out contentKind) : prefix != kind)
            {
                throw new PolicyException("InvalidIdentifier");
            }
        }

        public string ContentKind(object value)
        {
            Validate(value, "content");
            string text = (string)value;
            string kind;
            _catalog.TryGetContentKind(text.Substring(0, text.Length - 5), out kind);
            return kind;
        }

        public string SaveKey(object gameId, object slotId)
        {
            var result = ProgressSaveKey.Create(gameId, slotId);
            if (!result.IsValid)
            {
                throw new PolicyException(result.Error.Code);
            }

            return result.Value.LogicalPath;
        }

        public void ValidateGames(object values)
        {
            HashSet<string> registered = new HashSet<string>(StringComparer.Ordinal);
            foreach (object game in Array(values))
            {
                Validate(game, "game");
                if (!registered.Add((string)game))
                {
                    throw new PolicyException("DuplicateGame");
                }
            }
        }

        public void ValidateDefinition(object value)
        {
            IDictionary<string, object> definition = Fields(value, "definitionSchema", "gameId", "contentRevision", "themeId", "featureFlags", "contents");
            if (Version(definition["definitionSchema"]) != 1)
            {
                throw new PolicyException("UnsupportedDefinitionSchema");
            }

            Version(definition["contentRevision"]);
            Validate(definition["gameId"], "game");
            Validate(definition["themeId"], "theme");
            if (!_catalog.HasTheme((string)definition["themeId"]))
            {
                throw new PolicyException("UnknownTheme");
            }

            object[] flags = Array(definition["featureFlags"]);
            object[] contents = Array(definition["contents"]);
            HashSet<string> featureIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (object flagValue in flags)
            {
                IDictionary<string, object> flag = Fields(flagValue, "id", "requested");
                Validate(flag["id"], "feature");
                if (!(flag["requested"] is bool))
                {
                    throw new PolicyException("InvalidShape");
                }

                string id = (string)flag["id"];
                if (!_catalog.HasFeature(id))
                {
                    throw new PolicyException("UnknownFeature");
                }

                if (!featureIds.Add(id))
                {
                    throw new PolicyException("DuplicateFeature");
                }
            }

            HashSet<string> contentIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (object contentValue in contents)
            {
                IDictionary<string, object> content = Fields(contentValue, "id", "references");
                Validate(content["id"], "content");
                Array(content["references"]);
                if (!contentIds.Add((string)content["id"]))
                {
                    throw new PolicyException("DuplicateContent");
                }
            }

            foreach (object contentValue in contents)
            {
                foreach (object referenceValue in Array(Fields(contentValue, "references")["references"]))
                {
                    IDictionary<string, object> reference = Fields(referenceValue, "id", "expectedKind");
                    Validate(reference["id"], "content");
                    string expectedKind = reference["expectedKind"] as string;
                    if (expectedKind == null || !_catalog.HasContentKind(expectedKind))
                    {
                        throw new PolicyException("InvalidReferenceKind");
                    }

                    if (!contentIds.Contains((string)reference["id"]))
                    {
                        throw new PolicyException("UnknownContentReference");
                    }

                    if (ContentKind(reference["id"]) != expectedKind)
                    {
                        throw new PolicyException("ReferenceKindMismatch");
                    }
                }
            }
        }

        public void ValidateEnvelope(object value, object definitionValue, object slotId)
        {
            ValidateDefinition(definitionValue);
            IDictionary<string, object> definition = Fields(definitionValue, "gameId", "contentRevision");
            Validate(slotId, "slot");
            IDictionary<string, object> envelope = Fields(value, "saveSchema", "gameId", "slotId", "contentRevision", "numericSchema", "timeSchema", "payload");
            Validate(envelope["gameId"], "game");
            Validate(envelope["slotId"], "slot");
            if (!Equals(envelope["gameId"], definition["gameId"]) || !Equals(envelope["slotId"], slotId))
            {
                throw new PolicyException("SaveOwnerMismatch");
            }

            foreach (string field in new[]{"saveSchema", "contentRevision", "numericSchema", "timeSchema"})
            {
                Version(envelope[field]);
            }

            if (Version(envelope["saveSchema"]) != 1)
            {
                throw new PolicyException("UnsupportedSaveSchema");
            }

            if (Version(envelope["numericSchema"]) != 1)
            {
                throw new PolicyException("UnsupportedNumericSchema");
            }

            if (Version(envelope["timeSchema"]) != 1)
            {
                throw new PolicyException("UnsupportedTimeSchema");
            }

            Fields(envelope["payload"]);
            if (Version(envelope["contentRevision"]) != Version(definition["contentRevision"]))
            {
                throw new PolicyException("CompatibilityReviewRequired");
            }
        }

        public void ValidateRename(object planValue, object sourceValue, object targetValue)
        {
            ValidateDefinition(sourceValue);
            ValidateDefinition(targetValue);
            IDictionary<string, object> source = Fields(sourceValue, "gameId", "contentRevision", "contents");
            IDictionary<string, object> target = Fields(targetValue, "gameId", "contentRevision", "contents");
            ValidateRename(planValue, (string)source["gameId"], Version(source["contentRevision"]), ContentIds(source["contents"]),
                (string)target["gameId"], Version(target["contentRevision"]), ContentIds(target["contents"]));
        }

        internal void ValidateRename(object planValue, string sourceGameId, int sourceContentRevision, HashSet<string> oldIds,
            string targetGameId, int targetContentRevision, HashSet<string> newIds)
        {
            IDictionary<string, object> plan = Fields(planValue, "gameId", "sourceRevision", "targetRevision", "renames");
            Validate(plan["gameId"], "game");
            int sourceRevision = Version(plan["sourceRevision"]);
            int targetRevision = Version(plan["targetRevision"]);
            object[] renames = Array(plan["renames"]);
            if (!Equals(plan["gameId"], sourceGameId) || !Equals(plan["gameId"], targetGameId))
            {
                throw new PolicyException("MigrationOwnerMismatch");
            }

            if (sourceRevision != sourceContentRevision || targetRevision != targetContentRevision || targetRevision <= sourceRevision)
            {
                throw new PolicyException("MigrationRevisionMismatch");
            }

            HashSet<string> sources = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (object renameValue in renames)
            {
                IDictionary<string, object> rename = Fields(renameValue, "source", "target");
                Validate(rename["source"], "content");
                Validate(rename["target"], "content");
                string from = (string)rename["source"];
                string to = (string)rename["target"];
                if (from == to)
                {
                    throw new PolicyException("SelfRename");
                }

                if (ContentKind(from) != ContentKind(to))
                {
                    throw new PolicyException("RenameKindMismatch");
                }

                if (!sources.Add(from))
                {
                    throw new PolicyException("DuplicateRenameSource");
                }

                if (!targets.Add(to))
                {
                    throw new PolicyException("DuplicateRenameTarget");
                }
            }

            foreach (string from in sources)
            {
                if (targets.Contains(from))
                {
                    throw new PolicyException("ChainedRename");
                }
            }

            foreach (object renameValue in renames)
            {
                IDictionary<string, object> rename = Fields(renameValue, "source", "target");
                string from = (string)rename["source"];
                string to = (string)rename["target"];
                if (!oldIds.Contains(from) || !newIds.Contains(to))
                {
                    throw new PolicyException("UnknownRenameEndpoint");
                }

                if (newIds.Contains(from) || oldIds.Contains(to))
                {
                    throw new PolicyException("RenameEndpointCollision");
                }
            }
        }

        private static HashSet<string> ContentIds(object contents)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (object content in Array(contents))
            {
                ids.Add((string)Fields(content, "id")["id"]);
            }

            return ids;
        }

        private static IDictionary<string, object> Fields(object value, params string[] fields)
        {
            IDictionary<string, object> dictionary = value as IDictionary<string, object>;
            if (dictionary == null)
            {
                throw new PolicyException("InvalidShape");
            }

            foreach (string field in fields)
            {
                if (!dictionary.ContainsKey(field))
                {
                    throw new PolicyException("MissingField");
                }
            }

            return dictionary;
        }

        private static object[] Array(object value)
        {
            object[] array = value as object[];
            if (array == null)
            {
                throw new PolicyException("InvalidShape");
            }

            return array;
        }

        private static int Version(object value)
        {
            if (!(value is int || value is long))
            {
                throw new PolicyException("InvalidVersion");
            }

            long version = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            if (version < 1 || version > int.MaxValue)
            {
                throw new PolicyException("InvalidVersion");
            }

            return (int)version;
        }
    }
}
