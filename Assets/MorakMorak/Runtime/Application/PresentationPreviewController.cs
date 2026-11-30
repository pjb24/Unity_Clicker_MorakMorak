using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // One preview run; no production implementation registration or mutable game state.
    public sealed class PresentationPreviewController : IDisposable
    {
        private readonly Action _action;
        public PresentationCompositionWorkspace Workspace
        {
            get;
        }

        public FeatureDiagnostic LastError
        {
            get;
            private set;
        }

        public const string ActionFeatureId = "feature-0006";
        public PresentationPreviewController(IConfigurationCodec codec, IPresentationDataCodec dataCodec, IThemeAssetResolver assets, IPresentationViewFactory views, Action action = null, bool allowTestSupport = false)
        {
            _action = action;
            Workspace = new PresentationCompositionWorkspace(codec, dataCodec, assets, views, allowTestSupport);
        }

        public FeatureValidationResult<AppliedPresentationComposition> ApplyDraft()
        {
            FeatureValidationResult<PreparedPresentationComposition> prepared = Workspace.Prepare(ConfigurationRestoreContext.NewGame());
            FeatureValidationResult<AppliedPresentationComposition> result = prepared.IsValid ? Workspace.Apply(prepared.Value) : FeatureValidationResult<AppliedPresentationComposition>.Failure(prepared.Error);
            LastError = result.Error;
            return result;
        }

        public FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> Start()
        {
            if (Workspace.Lifetime == ConfigurationLifetime.Editing)
            {
                FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> initial = Workspace.Transition(ConfigurationLifetime.Initializing);
                if (!initial.IsValid)
                {
                    LastError = initial.Error;
                    return initial;
                }
            }

            FeatureValidationResult<FeatureConfigurationWorkspace.ConfigurationLifetimeValue> result = Workspace.Transition(ConfigurationLifetime.Running);
            LastError = result.Error;
            return result;
        }

        public bool CanRequest(DerivedPresentationSnapshot plan, FeatureAvailabilitySnapshot availability)
        {
            AppliedPresentationComposition current = Workspace.Current;
            FeatureAvailabilityState feature;
            return current != null && current.IsValid && ReferenceEquals(current.Plan, plan) && ReferenceEquals(current.Configuration.Availability, availability) && _action != null && Workspace.Lifetime == ConfigurationLifetime.Running && availability.Features.TryGetValue(ActionFeatureId, out feature) && feature.IsAvailable;
        }

        public FeatureValidationResult<FeatureExecutionReceipt> Request(DerivedPresentationSnapshot plan, FeatureAvailabilitySnapshot availability)
        {
            AppliedPresentationComposition current = Workspace.Current;
            if (current == null || !ReferenceEquals(current.Plan, plan) || !ReferenceEquals(current.Configuration.Availability, availability))
            {
                LastError = new FeatureDiagnostic("StalePresentationEvaluation", "execution");
                return FeatureValidationResult<FeatureExecutionReceipt>.Failure(LastError);
            }

            FeatureValidationResult<FeatureExecutionReceipt> result = Workspace.ExecuteFeature(current, ActionFeatureId, _action);
            LastError = result.Error;
            return result;
        }

        public void Dispose()
        {
            Workspace.Dispose();
        }
    }
}
