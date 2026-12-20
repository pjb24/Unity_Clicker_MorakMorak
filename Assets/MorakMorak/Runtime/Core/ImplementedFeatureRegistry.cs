using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public static class ImplementedFeatureRegistry
    {
        public static FeatureSupportInput CreateProductSupport()
        {
            // PrototypeProductComposition wires these implementations through one GameSession.
            // Conditions and other unfinished consumers remain explicitly unsupported.
            return new FeatureSupportInput(3, false, new FeatureSupportInput.Registration[]
            {
                new FeatureSupportInput.Registration("feature-0001", "MorakMorak.Application.FeatureConfigurationWorkspace"),
                new FeatureSupportInput.Registration("feature-0003", "MorakMorak.Application.SessionProgressSave.PrepareOfflineSettlement"),
                new FeatureSupportInput.Registration("feature-0005", "MorakMorak.Application.GameSession.ReadGameplay"),
                new FeatureSupportInput.Registration("feature-0006", "MorakMorak.Application.GameSession.Tap"),
                new FeatureSupportInput.Registration("feature-0007", "MorakMorak.Application.GameSession.Tick"),
                new FeatureSupportInput.Registration("feature-0008", "MorakMorak.Application.GameSession.Purchase"),
                new FeatureSupportInput.Registration("feature-0030", "MorakMorak.Application.SessionSaveRequests")
            });
        }

        // Frozen editor-demo packages do not acquire live product handlers on upgrade.
        public static FeatureSupportInput CreatePreviewSupport()
        {
            return new FeatureSupportInput(1, false, new FeatureSupportInput.Registration[0]);
        }
    }
}
