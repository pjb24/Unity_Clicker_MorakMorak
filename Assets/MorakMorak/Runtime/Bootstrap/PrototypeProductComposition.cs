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
        public PrototypeProductPolicies ProgressPolicies { get; }
        public ProgressSaveKey ProgressOwner { get; }
        public IStoragePort ProgressStorage { get; }
        public PrototypeProductProgress Progress { get; }
        public SessionProgressRestore.Applied StartupProgress { get; internal set; }
        public StorageGuarantees ProgressStorageCapabilities => ProgressStorage == null
            ? StorageGuarantees.None : ProgressStorage.GetCapabilities(ProgressOwner);

        private PrototypeProductComposition(PrototypeGameDefinition definition, GameSession session, FeatureCatalog catalog,
            PrototypeProductPolicies progressPolicies, ProgressSaveKey progressOwner, IStoragePort progressStorage, PrototypeProductProgress progress)
        {
            Definition = definition; _session = session; Catalog = catalog;
            Binding = new SessionLifecycleBinding(session, saveRequests: progress == null ? null : progress.Requests);
            ProgressPolicies = progressPolicies;
            ProgressOwner = progressOwner;
            ProgressStorage = progressStorage;
            Progress = progress;
        }

        internal static FeatureValidationResult<PrototypeProductComposition> Prepare(string profileText, string graphText, string registryText,
            string configurationText, IPrototypePolicySource policySource, IClockSource clock, PrototypeProductPolicies.Inputs progressPolicies,
            string slotId, IStoragePort progressStorage, ProgressSaveAdmission progressAdmission)
        {
            GameSession session = null;
            PrototypeProductProgress progress = null;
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
                var verifiedPolicies = PrototypeProductPolicies.Prepare(progressPolicies, profile.Value, graphInput.Value);
                if (!verifiedPolicies.IsValid) { return Failure(verifiedPolicies.Error); }
                var registryInput = codec.Parse(registryText);
                if (!registryInput.IsValid) { return Failure(registryInput.Error); }
                var registry = ProductGameRegistry.Validate(registryInput.Value, catalog.Value);
                if (!registry.IsValid) { return Failure(registry.Error); }
                var source = ProgressSaveSource.PrepareProduct(configurationText, codec, policySource, catalog.Value, graph.Value, registry.Value);
                if (!source.IsValid) { return Failure(source.Error); }
                var definition = source.Value.Definition;
                var owner = ProgressSaveKey.Create(definition.Configuration.Revision.GameId, slotId);
                if (!owner.IsValid) { return Failure(owner.Error); }
                var created = GameSession.Create(definition, catalog.Value, graph.Value, codec, clock);
                if (!created.IsValid) { return Failure(created.Error); }
                session = created.Value;
                var anchored = session.Observe();
                if (!anchored.IsSuccessful) { session.Dispose(); return Failure(anchored.Error); }
                if (progressStorage != null)
                {
                    var services = PrototypeProductProgress.Prepare(progressAdmission, owner.Value, session, source.Value, clock,
                        progressStorage, verifiedPolicies.Value);
                    if (!services.IsValid) { session.Dispose(); return Failure(services.Error); }
                    progress = services.Value;
                }
                return FeatureValidationResult<PrototypeProductComposition>.Success(
                    new PrototypeProductComposition(definition, session, catalog.Value, verifiedPolicies.Value, owner.Value, progressStorage, progress));
            }
            catch (Exception error)
            {
                if (progress != null) { progressAdmission.Detach(progress.Binding); }
                if (session != null) { session.Dispose(); }
                return Failure(new FeatureDiagnostic("ProductInitializationFailed", "product.prepare", details: error.GetType().Name));
            }
        }

        public FeatureValidationResult<GameplayQuerySnapshot> ReadGameplay() { return _session.ReadGameplay(); }
        public FeatureValidationResult<OfflineProductionAvailability> EvaluateOfflineProduction(GameplayStamp expected) =>
            Progress == null
                ? FeatureValidationResult<OfflineProductionAvailability>.Failure(new FeatureDiagnostic("MissingFeatureHandler", "restore.localSave"))
                : Progress.Save.EvaluateOfflineProduction(Progress.Binding, expected);
        public FeatureDiagnostic CheckProgressPublication(StorageGuarantees publication) =>
            ProgressSaveWritePreparation.CheckPublicationCapabilities(ProgressStorage, ProgressOwner, publication);
        internal bool ConfirmProgressBinding() => Progress == null || Progress.ConfirmBinding();
        public void Dispose() { Binding.Dispose(); }
        private static FeatureValidationResult<PrototypeProductComposition> Fail(string code, string field) { return Failure(new FeatureDiagnostic(code, field)); }
        private static FeatureValidationResult<PrototypeProductComposition> Failure(FeatureDiagnostic error) { return FeatureValidationResult<PrototypeProductComposition>.Failure(error); }
    }
}
