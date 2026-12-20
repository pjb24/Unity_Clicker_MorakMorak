using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    public sealed class ProgressSaveSource
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        private ProgressSaveSource(PrototypeGameDefinition definition, ProgressSaveProvenance provenance,
            FeatureAvailabilitySnapshot availability, FeatureCatalog catalog, ProductGameRegistry registry)
        {
            Definition = definition;
            Provenance = provenance;
            Availability = availability;
            Catalog = catalog;
            Registry = registry;
        }

        public PrototypeGameDefinition Definition { get; }
        public ProgressSaveProvenance Provenance { get; }
        public FeatureAvailabilitySnapshot Availability { get; }
        internal FeatureCatalog Catalog { get; }
        internal ProductGameRegistry Registry { get; }

        public static FeatureValidationResult<ProgressSaveSource> PrepareProduct(string configurationText, IConfigurationCodec configurationCodec,
            IPrototypePolicySource policySource, FeatureCatalog catalog, FeatureDependencyGraph graph, ProductGameRegistry registry)
        {
            var validator = new PrototypeGameDefinitionValidator(catalog, graph, registry, 3);
            var loader = new PrototypeGameDefinitionLoader(configurationCodec, validator);
            var bound = loader.Load(configurationText, policySource, ImplementedFeatureRegistry.CreateProductSupport(),
                ConfigurationLifetime.Initializing, out var document);
            return bound.IsValid ? FromBound(bound.Value, document, catalog, graph, registry)
                : FeatureValidationResult<ProgressSaveSource>.Failure(bound.Error);
        }

        // The caller supplies the actual authored inputs. The hash is computed from the same bytes used for binding.
        public static FeatureValidationResult<ProgressSaveSource> Prepare(object configuration, byte[] policyBytes, string policyKey,
            IPrototypePolicyCodec codec, FeatureCatalog catalog, FeatureDependencyGraph graph, ProductGameRegistry registry, FeatureSupportInput support)
        {
            if (codec == null)
            {
                throw new ArgumentNullException(nameof(codec));
            }

            if (policyBytes == null || configuration == null || catalog == null || graph == null || registry == null || support == null)
            {
                return Fail("CompatibilityReviewRequired", "#/payload/provenance");
            }

            if (policyBytes.Length > PrototypePolicyLimits.MaximumCharacters * 4)
            {
                return Fail("PrototypePolicyJsonBudgetExceeded", "#/payload/provenance/policySourceVersion");
            }

            byte[] inputBytes = (byte[])policyBytes.Clone();
            int start = inputBytes.Length >= 3 && inputBytes[0] == 0xEF && inputBytes[1] == 0xBB && inputBytes[2] == 0xBF ? 3 : 0;
            string text;
            try
            {
                text = Utf8.GetString(inputBytes, start, inputBytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                return Fail("InvalidEncoding", "#/payload/provenance/policySourceVersion");
            }

            var parsed = codec.Parse(text);
            if (!parsed.IsValid)
            {
                return FeatureValidationResult<ProgressSaveSource>.Failure(parsed.Error);
            }

            string version;
            using (SHA256 hash = SHA256.Create())
            {
                version = Convert.ToBase64String(hash.ComputeHash(inputBytes));
            }

            var document = new PrototypePolicyDocument(policyKey, version, text, parsed.Value);
            var bound = new PrototypeGameDefinitionValidator(catalog, graph, registry, 3).Bind(configuration, document, support);
            if (!bound.IsValid)
            {
                return FeatureValidationResult<ProgressSaveSource>.Failure(bound.Error);
            }

            return FromBound(bound.Value, document, catalog, graph, registry);
        }

        private static FeatureValidationResult<ProgressSaveSource> FromBound(PrototypeGameDefinition definition, PrototypePolicyDocument document,
            FeatureCatalog catalog, FeatureDependencyGraph graph, ProductGameRegistry registry)
        {
            var evaluated = new FeatureAvailabilityEvaluator().Evaluate(definition.Configuration, graph, new FeatureEvaluationStamp.Scope(), 1);
            if (!evaluated.IsValid)
            {
                return FeatureValidationResult<ProgressSaveSource>.Failure(evaluated.Error);
            }

            var identity = new ConfigurationBundleIdentity(definition.Configuration, graph, catalog);
            var revision = definition.Configuration.Revision;
            var provenance = ProgressSaveProvenance.Read(new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["definitionSchema"] = revision.DefinitionSchema,
                ["graphRevision"] = revision.GraphRevision,
                ["supportRevision"] = revision.SupportRevision,
                ["identifierPolicyRevision"] = revision.PolicyRevision,
                ["registryRevision"] = definition.RegistryRevision,
                ["configurationIdentity"] = identity.Definition,
                ["graphIdentity"] = identity.Graph,
                ["supportIdentity"] = identity.Support,
                ["featurePolicyIdentity"] = identity.Policy,
                ["isTestSupport"] = definition.Configuration.IsTestSupport,
                ["prototypePolicySchema"] = ((IDictionary<string, object>)document.Input)["prototypePolicySchema"],
                ["prototypePolicyRevision"] = definition.Policy.Revision,
                ["policySourceVersion"] = definition.PolicySourceVersion,
                ["policyIdentity"] = definition.PolicyIdentity,
                ["definitionIdentity"] = definition.DefinitionIdentity,
                ["policySourceKey"] = definition.PolicySourceKey
            });
            if (!provenance.IsValid)
            {
                return FeatureValidationResult<ProgressSaveSource>.Failure(provenance.Error);
            }

            return FeatureValidationResult<ProgressSaveSource>.Success(new ProgressSaveSource(definition, provenance.Value, evaluated.Value, catalog, registry));
        }

        internal FeatureAvailabilityState FindFeature(string role)
        {
            foreach (FeatureDefinition definition in Catalog.Definitions.Values)
            {
                if (definition.DocumentName == role && Availability.Features.TryGetValue(definition.Id, out var state))
                {
                    return state;
                }
            }

            return null;
        }

        private static FeatureValidationResult<ProgressSaveSource> Fail(string code, string field)
        {
            return FeatureValidationResult<ProgressSaveSource>.Failure(new FeatureDiagnostic(code, field));
        }
    }
}
