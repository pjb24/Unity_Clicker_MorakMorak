using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class FeatureCatalog
    {
        public IReadOnlyDictionary<string, FeatureDefinition> Definitions { get; }
        internal IdentifierCatalog Identifiers { get; }
        internal IdentifierPolicy IdentifierRules { get; }

        private FeatureCatalog(Dictionary<string, FeatureDefinition> definitions, IdentifierCatalog identifiers)
        {
            Definitions = new ReadOnlyDictionary<string, FeatureDefinition>(definitions);
            Identifiers = identifiers;
            IdentifierRules = new IdentifierPolicy(identifiers);
        }

        // The existing identifier profile is the only ID/document mapping source.
        public static FeatureValidationResult<FeatureCatalog> FromIdentifierProfile(object profileValue)
        {
            try
            {
                return FeatureValidationResult<FeatureCatalog>.Success(Read(profileValue));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<FeatureCatalog>.Failure(error.Diagnostic);
            }
        }

        public bool HasSameIdentifierRules(FeatureCatalog other, ProgressSaveValidationWork work)
        {
            return other != null && Identifiers.Matches(other.Identifiers, work);
        }

        public void ValidateContentRename(object plan, FeatureConfigurationSnapshot source, FeatureConfigurationSnapshot target)
        {
            if (source == null || target == null)
            {
                throw new ArgumentNullException("content rename definition");
            }

            var oldIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var content in source.Contents)
            {
                oldIds.Add(content.Id);
            }

            var newIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var content in target.Contents)
            {
                newIds.Add(content.Id);
            }

            IdentifierRules.ValidateRename(plan, source.Revision.GameId, source.Revision.ContentRevision, oldIds,
                target.Revision.GameId, target.Revision.ContentRevision, newIds);
        }

        private static FeatureCatalog Read(object value)
        {
            Dictionary<string, object> profile = FeatureInputReader.Object(value, "profile", true, "identifierPolicySchema", "definitionSchema", "featureRegistry", "categories", "themeIds");
            if (FeatureInputReader.Version(profile["identifierPolicySchema"], "profile.identifierPolicySchema") != 3)
            {
                FeatureInputReader.Fail("UnsupportedIdentifierPolicySchema", "profile.identifierPolicySchema");
            }

            if (FeatureInputReader.Version(profile["definitionSchema"], "profile.definitionSchema") != 1)
            {
                FeatureInputReader.Fail("UnsupportedDefinitionSchema", "profile.definitionSchema");
            }

            Dictionary<string, string> categories = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> categoryPrefixes = new HashSet<string>(StringComparer.Ordinal);
            object[] categoryRows = FeatureInputReader.ArrayValue(profile["categories"], "profile.categories");
            for (int index = 0; index < categoryRows.Length; index++)
            {
                string path = "profile.categories[" + index + "]";
                Dictionary<string, object> row = FeatureInputReader.Object(categoryRows[index], path, true, "prefix", "identifierKind");
                string prefix = FeatureInputReader.Text(row["prefix"], path + ".prefix");
                string kind = FeatureInputReader.Text(row["identifierKind"], path + ".identifierKind");
                if (!categoryPrefixes.Add(prefix))
                {
                    FeatureInputReader.Fail("InvalidCategoryRegistry", path + ".prefix", prefix);
                }

                if (kind != "content")
                {
                    if (prefix != kind || Array.IndexOf(new[] { "game", "feature", "theme", "slot" }, kind) < 0)
                    {
                        FeatureInputReader.Fail("InvalidCategoryRegistry", path, prefix);
                    }

                    continue;
                }

                if (!row.ContainsKey("contentKind"))
                {
                    FeatureInputReader.Fail("MissingField", path + ".contentKind", prefix);
                }

                string contentKind = FeatureInputReader.Text(row["contentKind"], path + ".contentKind");
                if (categories.ContainsKey(prefix))
                {
                    FeatureInputReader.Fail("InvalidCategoryRegistry", path + ".prefix", prefix);
                }

                categories.Add(prefix, contentKind);
            }

            object[] themeRows = FeatureInputReader.ArrayValue(profile["themeIds"], "profile.themeIds");
            List<string> themes = new List<string>();
            for (int index = 0; index < themeRows.Length; index++)
            {
                themes.Add(FeatureInputReader.Text(themeRows[index], "profile.themeIds[" + index + "]"));
            }

            IdentifierPolicy syntax;
            try
            {
                syntax = new IdentifierPolicy(new IdentifierCatalog(categories, new string[0], themes));
            }
            catch (PolicyException error)
            {
                FeatureInputReader.Fail(error.Code, error.Code.Contains("Theme") || error.Code == "InvalidIdentifier" ? "profile.themeIds" : "profile.categories");
                throw;
            }

            object[] featureRows = FeatureInputReader.ArrayValue(profile["featureRegistry"], "profile.featureRegistry");
            if (featureRows.Length > FeatureInputReader.MaximumFeatures)
            {
                FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "profile.featureRegistry");
            }

            Dictionary<string, FeatureDefinition> definitions = new Dictionary<string, FeatureDefinition>(StringComparer.Ordinal);
            HashSet<string> documents = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < featureRows.Length; index++)
            {
                string path = "profile.featureRegistry[" + index + "]";
                Dictionary<string, object> row = FeatureInputReader.Object(featureRows[index], path, false, "id", "documentName");
                string id = FeatureInputReader.Identifier(row["id"], "feature", path + ".id", syntax);
                string document = FeatureInputReader.Text(row["documentName"], path + ".documentName");
                if (!Regex.IsMatch(document, @"\A[A-Z][A-Za-z0-9]*\z"))
                {
                    FeatureInputReader.Fail("InvalidFeatureDocumentName", path + ".documentName", id);
                }

                if (definitions.ContainsKey(id))
                {
                    FeatureInputReader.Fail("DuplicateFeatureRegistryEntry", path + ".id", id);
                }

                if (!documents.Add(document))
                {
                    FeatureInputReader.Fail("DuplicateFeatureDocument", path + ".documentName", id);
                }

                bool foundation = document == "FeatureConfiguration" || document == "Conditions";
                definitions.Add(id, new FeatureDefinition(id, document, foundation));
            }

            if (!documents.Contains("FeatureConfiguration") || !documents.Contains("Conditions"))
            {
                FeatureInputReader.Fail("MissingRequiredFoundation", "profile.featureRegistry");
            }

            return new FeatureCatalog(definitions, new IdentifierCatalog(categories, definitions.Keys, themes));
        }
    }
}
