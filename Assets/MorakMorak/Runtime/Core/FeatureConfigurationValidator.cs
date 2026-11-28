using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class FeatureConfigurationValidator
    {
        private readonly FeatureCatalog _catalog;

        public FeatureConfigurationValidator(FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _catalog = catalog;
        }

        public FeatureValidationResult<FeatureConfigurationSnapshot> Validate(object definitionValue,
            FeatureSupportInput support, IEnumerable<FeatureItemRequirement> items, object graphRevision, object policyRevision)
        {
            FeatureRevisionStamp revision = null;
            try
            {
                return FeatureValidationResult<FeatureConfigurationSnapshot>.Success(Read(definitionValue, support, items, graphRevision, policyRevision, out revision));
            }
            catch (FeatureInputReader.InputError error)
            {
                FeatureDiagnostic diagnostic = error.Diagnostic;
                return FeatureValidationResult<FeatureConfigurationSnapshot>.Failure(new FeatureDiagnostic(diagnostic.Code, diagnostic.Field,
                    diagnostic.TargetId, diagnostic.CauseId, diagnostic.DependencyPath, revision));
            }
        }

        private FeatureConfigurationSnapshot Read(object value, FeatureSupportInput support,
            IEnumerable<FeatureItemRequirement> items, object graphRevisionValue, object policyRevisionValue, out FeatureRevisionStamp revision)
        {
            revision = null;
            Dictionary<string, object> definition = FeatureInputReader.Object(value, "definition", false,
                "definitionSchema", "gameId", "contentRevision", "themeId", "featureFlags", "contents");
            int schema = FeatureInputReader.Version(definition["definitionSchema"], "definition.definitionSchema");
            if (schema != 1)
            {
                FeatureInputReader.Fail("UnsupportedDefinitionSchema", "definition.definitionSchema");
            }

            string gameId = Identifier(definition["gameId"], "game", "definition.gameId");
            int contentRevision = FeatureInputReader.Version(definition["contentRevision"], "definition.contentRevision");
            string themeId = Identifier(definition["themeId"], "theme", "definition.themeId");
            if (!_catalog.Identifiers.HasTheme(themeId))
            {
                FeatureInputReader.Fail("UnknownTheme", "definition.themeId", themeId);
            }

            int graphRevision = FeatureInputReader.Version(graphRevisionValue, "graphRevision");
            int policyRevision = FeatureInputReader.Version(policyRevisionValue, "policyRevision");
            if (support == null || support.Registrations == null)
            {
                FeatureInputReader.Fail("MissingFeatureSupport", "support");
            }

            int supportRevision = FeatureInputReader.Version(support.Revision, "support.revision");
            revision = new FeatureRevisionStamp(gameId, schema, contentRevision, graphRevision, supportRevision, policyRevision);
            HashSet<string> supported = ReadSupport(support);
            Dictionary<string, bool> explicitFlags = ReadFlags(definition["featureFlags"]);
            List<FeatureConfigurationSnapshot.Content> contents = ReadContents(definition["contents"]);
            List<FeatureItemRequirement> checkedItems = ReadItems(items, contents);
            Dictionary<string, FeatureSelection> selections = new Dictionary<string, FeatureSelection>(StringComparer.Ordinal);
            List<string> ids = new List<string>(_catalog.Definitions.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (string id in ids)
            {
                bool requested;
                bool isExplicit = explicitFlags.TryGetValue(id, out requested);
                if (!isExplicit)
                {
                    requested = _catalog.Definitions[id].IsRequiredFoundation;
                }

                selections.Add(id, new FeatureSelection(id, requested, isExplicit, supported.Contains(id)));
            }

            return new FeatureConfigurationSnapshot(revision, themeId, support.IsTestScope, selections, support.Registrations, checkedItems, contents);
        }

        private HashSet<string> ReadSupport(FeatureSupportInput support)
        {
            if (support.Registrations.Count > FeatureInputReader.MaximumFeatures)
            {
                FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "support.registrations");
            }

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < support.Registrations.Count; index++)
            {
                string path = "support.registrations[" + index + "]";
                FeatureSupportInput.Registration registration = support.Registrations[index];
                if (registration == null)
                {
                    FeatureInputReader.Fail("InvalidShape", path);
                }

                string id = RegisteredFeature(registration.FeatureId, path + ".featureId");
                if (string.IsNullOrWhiteSpace(registration.ImplementationKey) || registration.ImplementationKey != registration.ImplementationKey.Trim())
                {
                    FeatureInputReader.Fail("MissingImplementationKey", path + ".implementationKey", id);
                }

                if (!ids.Add(id))
                {
                    FeatureInputReader.Fail("DuplicateFeatureSupport", path + ".featureId", id);
                }
            }

            return ids;
        }

        private Dictionary<string, bool> ReadFlags(object value)
        {
            object[] rows = FeatureInputReader.ArrayValue(value, "definition.featureFlags");
            if (rows.Length > FeatureInputReader.MaximumFeatures)
            {
                FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "definition.featureFlags");
            }

            Dictionary<string, bool> result = new Dictionary<string, bool>(StringComparer.Ordinal);
            for (int index = 0; index < rows.Length; index++)
            {
                string path = "definition.featureFlags[" + index + "]";
                Dictionary<string, object> row = FeatureInputReader.Object(rows[index], path, false, "id", "requested");
                string id = RegisteredFeature(row["id"], path + ".id");
                if (!(row["requested"] is bool))
                {
                    FeatureInputReader.Fail("InvalidShape", path + ".requested", id);
                }

                if (result.ContainsKey(id))
                {
                    FeatureInputReader.Fail("DuplicateFeature", path + ".id", id);
                }

                bool requested = (bool)row["requested"];
                if (_catalog.Definitions[id].IsRequiredFoundation && !requested)
                {
                    FeatureInputReader.Fail("RequiredFoundationDisabled", path + ".requested", id);
                }

                result.Add(id, requested);
            }

            return result;
        }

        private List<FeatureConfigurationSnapshot.Content> ReadContents(object value)
        {
            object[] rows = FeatureInputReader.ArrayValue(value, "definition.contents");
            List<FeatureConfigurationSnapshot.Content> contents = new List<FeatureConfigurationSnapshot.Content>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < rows.Length; index++)
            {
                string path = "definition.contents[" + index + "]";
                Dictionary<string, object> row = FeatureInputReader.Object(rows[index], path, false, "id", "references");
                string id = Identifier(row["id"], "content", path + ".id");
                if (!ids.Add(id))
                {
                    FeatureInputReader.Fail("DuplicateContent", path + ".id", id);
                }

                object[] references = FeatureInputReader.ArrayValue(row["references"], path + ".references");
                HashSet<string> referenceIds = new HashSet<string>(StringComparer.Ordinal);
                List<FeatureConfigurationSnapshot.Reference> copied = new List<FeatureConfigurationSnapshot.Reference>();
                for (int referenceIndex = 0; referenceIndex < references.Length; referenceIndex++)
                {
                    string referencePath = path + ".references[" + referenceIndex + "]";
                    Dictionary<string, object> reference = FeatureInputReader.Object(references[referenceIndex], referencePath, false, "id", "expectedKind");
                    string target = Identifier(reference["id"], "content", referencePath + ".id");
                    string kind = reference["expectedKind"] as string;
                    if (kind == null || !_catalog.Identifiers.HasContentKind(kind))
                    {
                        FeatureInputReader.Fail("InvalidReferenceKind", referencePath + ".expectedKind", id, target);
                    }

                    if (!referenceIds.Add(target))
                    {
                        FeatureInputReader.Fail("DuplicateContentReference", referencePath + ".id", id, target);
                    }

                    copied.Add(new FeatureConfigurationSnapshot.Reference(target, kind));
                }

                contents.Add(new FeatureConfigurationSnapshot.Content(id, copied));
            }

            for (int index = 0; index < contents.Count; index++)
            {
                FeatureConfigurationSnapshot.Content content = contents[index];
                for (int referenceIndex = 0; referenceIndex < content.References.Count; referenceIndex++)
                {
                    FeatureConfigurationSnapshot.Reference reference = content.References[referenceIndex];
                    string path = "definition.contents[" + index + "].references[" + referenceIndex + "]";
                    if (!ids.Contains(reference.Id))
                    {
                        FeatureInputReader.Fail("UnknownContentReference", path + ".id", content.Id, reference.Id);
                    }

                    if (_catalog.IdentifierRules.ContentKind(reference.Id) != reference.ExpectedKind)
                    {
                        FeatureInputReader.Fail("ReferenceKindMismatch", path + ".expectedKind", content.Id, reference.Id);
                    }
                }
            }

            return contents;
        }

        private List<FeatureItemRequirement> ReadItems(IEnumerable<FeatureItemRequirement> input, List<FeatureConfigurationSnapshot.Content> contents)
        {
            if (input == null)
            {
                FeatureInputReader.Fail("MissingItemRequirements", "items");
            }

            HashSet<string> contentIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (FeatureConfigurationSnapshot.Content content in contents)
            {
                contentIds.Add(content.Id);
            }

            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            List<FeatureItemRequirement> result = new List<FeatureItemRequirement>();
            FeatureItemRequirementBuilder roles = new FeatureItemRequirementBuilder(_catalog);
            foreach (FeatureItemRequirement item in input)
            {
                string path = "items[" + result.Count + "]";
                if (result.Count >= FeatureInputReader.MaximumItems)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "items");
                }

                if (item == null || item.AdditionalFeatureIds == null)
                {
                    FeatureInputReader.Fail("InvalidShape", path);
                }

                string owner = RegisteredFeature(item.OwnerFeatureId, path + ".ownerFeatureId");
                if ((item.ContentId == null) == (item.AreaKey == null))
                {
                    FeatureInputReader.Fail("InvalidItemKey", path, owner);
                }

                if (item.ContentId != null)
                {
                    string contentId = Identifier(item.ContentId, "content", path + ".contentId");
                    if (!contentIds.Contains(contentId))
                    {
                        FeatureInputReader.Fail("UnknownContentReference", path + ".contentId", owner, contentId);
                    }
                }
                else if (_catalog.Definitions[owner].DocumentName != "GrowthStatistics" || Array.IndexOf(new[] { "overall", "tap", "automation" }, item.AreaKey) < 0)
                {
                    FeatureInputReader.Fail("InvalidItemKey", path + ".areaKey", owner);
                }

                string key = owner + "|" + item.ContentId + "|" + item.AreaKey;
                if (!keys.Add(key))
                {
                    FeatureInputReader.Fail("DuplicateItemRequirement", path, owner, item.ContentId);
                }

                if (item.AdditionalFeatureIds.Count > FeatureInputReader.MaximumItemRequirements)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", path + ".additionalFeatureIds", owner);
                }

                HashSet<string> requirements = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < item.AdditionalFeatureIds.Count; index++)
                {
                    string requirementPath = path + ".additionalFeatureIds[" + index + "]";
                    string id = RegisteredFeature(item.AdditionalFeatureIds[index], requirementPath);
                    if (!requirements.Add(id))
                    {
                        FeatureInputReader.Fail("DuplicateItemFeatureRequirement", requirementPath, owner, id);
                    }
                }

                roles.AssertRoleRequirements(item, path);
                result.Add(item);
            }

            return result;
        }

        private string Identifier(object value, string kind, string field)
        {
            return FeatureInputReader.Identifier(value, kind, field, _catalog.IdentifierRules);
        }

        private string RegisteredFeature(object value, string field)
        {
            string id = Identifier(value, "feature", field);
            if (!_catalog.Definitions.ContainsKey(id))
            {
                FeatureInputReader.Fail("UnknownFeature", field, id);
            }

            return id;
        }
    }
}
