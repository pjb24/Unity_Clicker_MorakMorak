using System;

namespace MorakMorak.Contracts
{
    // A pure selection plan; it does not resolve Unity assets or apply a configuration.
    public sealed class DerivedPresentationSnapshot
    {
        public FeatureConfigurationSnapshot Configuration { get; }
        public ThemeSelectionSnapshot Selection { get; }
        public ThemePresentationState State { get; }
        public ThemeDefinitionSnapshot Theme { get; }
        public string RequestedThemeId { get; }
        public FeatureDiagnostic Notice { get; }

        public DerivedPresentationSnapshot(FeatureConfigurationSnapshot configuration, ThemeSelectionSnapshot selection,
            ThemePresentationState state, ThemeDefinitionSnapshot theme, string requestedThemeId, FeatureDiagnostic notice)
        {
            if (configuration == null || selection == null)
            {
                throw new ArgumentNullException("presentation snapshot input");
            }

            Configuration = configuration;
            Selection = selection;
            State = state;
            Theme = theme;
            RequestedThemeId = requestedThemeId;
            Notice = notice;
        }
    }
}
