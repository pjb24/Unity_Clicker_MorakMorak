using System;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;

namespace MorakMorak.Bootstrap
{
    public sealed class PrototypeProductComposition : IGameplayQuerySource, IDisposable
    {
        private readonly GameSession _session;
        public PrototypeGameDefinition Definition { get; }
        public FeatureCatalog Catalog { get; }
        public SessionLifecycleBinding Binding { get; }

        private PrototypeProductComposition(PrototypeGameDefinition definition, GameSession session, FeatureCatalog catalog)
        {
            Definition = definition; _session = session; Catalog = catalog; Binding = new SessionLifecycleBinding(session);
        }

        // Production support is fixed here. Tests replace source/clock/host ports, never the support registry.
        public static FeatureValidationResult<PrototypeProductComposition> Prepare(string profileText, string graphText, string registryText,
            string configurationText, IPrototypePolicySource policySource, IClockSource clock)
        {
            GameSession session = null;
            try
            {
                if (policySource == null || clock == null) { return Fail("MissingProductService", "product.services"); }
                var codec = new ConfigurationJsonCodec();
                var profile = codec.Parse(profileText);
                if (!profile.IsValid) { return Failure(profile.Error); }
                var catalog = FeatureCatalog.FromIdentifierProfile(profile.Value);
                if (!catalog.IsValid) { return Failure(catalog.Error); }
                var graphInput = codec.Parse(graphText);
                if (!graphInput.IsValid) { return Failure(graphInput.Error); }
                var graph = FeatureDependencyGraph.FromDefinition(graphInput.Value, catalog.Value);
                if (!graph.IsValid) { return Failure(graph.Error); }
                var registryInput = codec.Parse(registryText);
                if (!registryInput.IsValid) { return Failure(registryInput.Error); }
                var registry = ProductGameRegistry.Validate(registryInput.Value, catalog.Value);
                if (!registry.IsValid) { return Failure(registry.Error); }
                var validator = new PrototypeGameDefinitionValidator(catalog.Value, graph.Value, registry.Value, 3);
                var loader = new PrototypeGameDefinitionLoader(codec, validator);
                var definition = loader.Load(configurationText, policySource, ImplementedFeatureRegistry.CreateProductSupport(), ConfigurationLifetime.Initializing);
                if (!definition.IsValid) { return Failure(definition.Error); }
                var created = GameSession.Create(definition.Value, catalog.Value, graph.Value, codec, clock);
                if (!created.IsValid) { return Failure(created.Error); }
                session = created.Value;
                var anchored = session.Observe();
                if (!anchored.IsSuccessful) { session.Dispose(); return Failure(anchored.Error); }
                return FeatureValidationResult<PrototypeProductComposition>.Success(new PrototypeProductComposition(definition.Value, session, catalog.Value));
            }
            catch (Exception error)
            {
                if (session != null) { session.Dispose(); }
                return Failure(new FeatureDiagnostic("ProductInitializationFailed", "product.prepare", details: error.GetType().Name));
            }
        }

        public FeatureValidationResult<GameplayQuerySnapshot> ReadGameplay() { return _session.ReadGameplay(); }
        public void Dispose() { Binding.Dispose(); }
        private static FeatureValidationResult<PrototypeProductComposition> Fail(string code, string field) { return Failure(new FeatureDiagnostic(code, field)); }
        private static FeatureValidationResult<PrototypeProductComposition> Failure(FeatureDiagnostic error) { return FeatureValidationResult<PrototypeProductComposition>.Failure(error); }
    }
}
