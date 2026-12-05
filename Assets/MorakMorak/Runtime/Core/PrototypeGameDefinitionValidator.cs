using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class PrototypeGameDefinitionValidator
    {
        private readonly FeatureCatalog _catalog;
        private readonly FeatureDependencyGraph _graph;
        private readonly ProductGameRegistry _registry;
        private readonly int _identifierRevision;

        public PrototypeGameDefinitionValidator(FeatureCatalog catalog, FeatureDependencyGraph graph, ProductGameRegistry registry, int identifierRevision)
        {
            if (catalog == null || graph == null || registry == null || identifierRevision < 1)
            {
                throw new ArgumentException("Missing prototype binding environment.");
            }
            _catalog = catalog; _graph = graph; _registry = registry; _identifierRevision = identifierRevision;
        }

        public FeatureValidationResult<PrototypeGameDefinition> Bind(object configurationInput, PrototypePolicyDocument document,
            FeatureSupportInput support, PrototypeGameDefinition previous = null, bool hasProgress = false)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(document != null && !string.IsNullOrWhiteSpace(document.Key) && document.Text != null
                    && IsHash(document.Version), "InvalidPrototypeSource", "policy.source");
                FeatureValidationResult<PrototypePolicySnapshot> parsed = new PrototypePolicyValidator(_catalog).Validate(document.Input);
                if (!parsed.IsValid)
                {
                    FeatureInputReader.Fail(parsed.Error.Code, parsed.Error.Field, parsed.Error.TargetId, parsed.Error.CauseId);
                }
                PrototypePolicySnapshot policy = parsed.Value;
                List<FeatureItemRequirement> items = Requirements(policy);
                FeatureValidationResult<FeatureConfigurationSnapshot> checkedConfiguration = new FeatureConfigurationValidator(_catalog).Validate(
                    configurationInput, support, items, _graph.Revision, _identifierRevision);
                if (!checkedConfiguration.IsValid)
                {
                    FeatureInputReader.Fail(checkedConfiguration.Error.Code, checkedConfiguration.Error.Field, checkedConfiguration.Error.TargetId);
                }
                FeatureConfigurationSnapshot configuration = checkedConfiguration.Value;
                GameplayModelRules.Require(!configuration.IsTestSupport, "TestFeatureSupportNotAllowed", "support");
                GameplayModelRules.Require(_registry.Contains(configuration.Revision.GameId), "UnregisteredProductGame", "configuration.gameId", configuration.Revision.GameId);
                CheckContents(configuration, policy);
                string policyIdentity = PrototypePolicyIdentity.Compute(policy);
                string definitionIdentity = PrototypePolicyIdentity.Binding(configuration, policyIdentity);
                PrototypeGameDefinition candidate = new PrototypeGameDefinition(configuration, policy, _registry.Revision, document.Key,
                    document.Version, policyIdentity, definitionIdentity, new ThemeSelectionSnapshot(1, ThemeSelectionMode.Off, null, true));
                GameplayModelRules.Require(!hasProgress || previous != null, "CompatibilityReviewRequired", "restore");
                if (previous != null)
                {
                    Compare(previous, candidate, hasProgress);
                }
                return candidate;
            });
        }

        public IReadOnlyList<FeatureItemRequirement> RequirementsFor(PrototypePolicySnapshot policy)
        {
            return Requirements(policy).AsReadOnly();
        }

        // Recheck detached bound values at the session boundary; registry/source IO belongs to the loader.
        public static FeatureValidationResult<PrototypeGameDefinition> CheckSessionDefinition(PrototypeGameDefinition definition, bool allowTestSupport = false)
        {
            return GameplayModelRules.Result(() =>
            {
                GameplayModelRules.Require(definition != null && definition.Configuration != null && definition.Policy != null
                    && definition.RegistryRevision > 0, "InvalidGameplayDefinition", "session.definition");
                GameplayModelRules.Require(allowTestSupport || !definition.Configuration.IsTestSupport, "TestFeatureSupportNotAllowed", "support");
                CheckContents(definition.Configuration, definition.Policy);
                GameplayModelRules.Require(definition.PolicyIdentity == PrototypePolicyIdentity.Compute(definition.Policy)
                    && definition.DefinitionIdentity == PrototypePolicyIdentity.Binding(definition.Configuration, definition.PolicyIdentity),
                    "StaleGameplayDefinition", "session.definitionIdentity");
                return definition;
            });
        }

        private List<FeatureItemRequirement> Requirements(PrototypePolicySnapshot policy)
        {
            List<FeatureItemRequirement> result = new List<FeatureItemRequirement> {
                new FeatureItemRequirement(Role("Resource"), policy.ResourceId, null, new string[0]),
                new FeatureItemRequirement(Role("TapResource"), policy.ResourceId, null, new string[0]) };
            foreach (PrototypePolicySnapshot.Automation row in policy.Automations.Values)
            {
                result.Add(new FeatureItemRequirement(Role("AutomaticProduction"), row.Id, null, new string[0]));
                result.Add(new FeatureItemRequirement(Role("AutomationPurchase"), row.Id, null, new string[0]));
            }
            return result;
        }

        private static void CheckContents(FeatureConfigurationSnapshot configuration, PrototypePolicySnapshot policy)
        {
            GameplayModelRules.Require(configuration.Contents.Count == policy.Automations.Count + 1, "PrototypeContentMismatch", "configuration.contents");
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (FeatureConfigurationSnapshot.Content row in configuration.Contents)
            {
                seen.Add(row.Id);
                if (row.Id == policy.ResourceId)
                {
                    GameplayModelRules.Require(row.References.Count == 0, "PrototypeContentMismatch", "configuration.contents.references", row.Id);
                }
                else
                {
                    GameplayModelRules.Require(policy.Automations.ContainsKey(row.Id) && row.References.Count == 1
                        && row.References[0].Id == policy.ResourceId && row.References[0].ExpectedKind == "resource",
                        "PrototypeContentMismatch", "configuration.contents.references", row.Id);
                }
            }
            GameplayModelRules.Require(seen.Contains(policy.ResourceId), "PrototypeContentMismatch", "configuration.contents");
        }

        private static void Compare(PrototypeGameDefinition before, PrototypeGameDefinition after, bool progress)
        {
            GameplayModelRules.Require(before.Configuration.Revision.GameId == after.Configuration.Revision.GameId, "ConfigurationOwnerMismatch", "configuration.gameId");
            GameplayModelRules.Require(after.Policy.Revision >= before.Policy.Revision, "StalePrototypePolicyRevision", "policyRevision");
            GameplayModelRules.Require(after.Policy.Revision != before.Policy.Revision || after.PolicyIdentity == before.PolicyIdentity,
                "PrototypePolicyRevisionConflict", "policyRevision");
            GameplayModelRules.Require(after.Configuration.Revision.ContentRevision >= before.Configuration.Revision.ContentRevision,
                "StaleConfigurationRevision", "contentRevision");
            GameplayModelRules.Require(after.DefinitionIdentity == before.DefinitionIdentity
                || after.Configuration.Revision.ContentRevision > before.Configuration.Revision.ContentRevision, "ConfigurationRevisionConflict", "contentRevision");
            GameplayModelRules.Require(after.Configuration.Revision.GraphRevision >= before.Configuration.Revision.GraphRevision
                && after.Configuration.Revision.SupportRevision >= before.Configuration.Revision.SupportRevision
                && after.Configuration.Revision.PolicyRevision >= before.Configuration.Revision.PolicyRevision && after.RegistryRevision >= before.RegistryRevision,
                "StaleConfigurationRevision", "environment");
            if (after.Configuration.Revision.SupportRevision == before.Configuration.Revision.SupportRevision)
            {
                SortedDictionary<string, string> oldSupport = new SortedDictionary<string, string>(StringComparer.Ordinal);
                foreach (FeatureSupportInput.Registration row in before.Configuration.Support)
                {
                    oldSupport.Add(row.FeatureId, row.ImplementationKey);
                }
                GameplayModelRules.Require(oldSupport.Count == after.Configuration.Support.Count, "ConfigurationRevisionConflict", "supportRevision");
                foreach (FeatureSupportInput.Registration row in after.Configuration.Support)
                {
                    string key;
                    GameplayModelRules.Require(oldSupport.TryGetValue(row.FeatureId, out key) && key == row.ImplementationKey, "ConfigurationRevisionConflict", "supportRevision");
                }
            }
            GameplayModelRules.Require(!progress || after.DefinitionIdentity == before.DefinitionIdentity
                && after.Policy.Revision == before.Policy.Revision && after.Configuration.Revision.ContentRevision == before.Configuration.Revision.ContentRevision
                && after.Configuration.Revision.GraphRevision == before.Configuration.Revision.GraphRevision
                && after.Configuration.Revision.SupportRevision == before.Configuration.Revision.SupportRevision
                && after.Configuration.Revision.PolicyRevision == before.Configuration.Revision.PolicyRevision && after.RegistryRevision == before.RegistryRevision,
                "CompatibilityReviewRequired", "restore");
        }

        private string Role(string name)
        {
            foreach (FeatureDefinition feature in _catalog.Definitions.Values) { if (feature.DocumentName == name) { return feature.Id; } }
            FeatureInputReader.Fail("MissingFeatureRole", "catalog." + name); return null;
        }

        private static bool IsHash(string version)
        {
            if (version == null)
            {
                return false;
            }
            try { return Convert.FromBase64String(version).Length == 32; }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
