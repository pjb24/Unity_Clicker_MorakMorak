using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // No public resource ownership or constructor: only the coordinator may consume/discard this.
    public sealed class PreparedPresentationComposition
    {
        internal object Owner
        {
            get;
        }

        internal FeatureConfigurationWorkspace Workspace
        {
            get;
        }

        internal PreparedPresentationResources Resources
        {
            get;
        }

        internal IPreparedPresentationView View
        {
            get;
        }

        internal string ThemeIdentity
        {
            get;
        }

        internal bool HasProgress
        {
            get;
        }

        internal bool Consumed
        {
            get;
            set;
        }

        internal bool Released
        {
            get;
            private set;
        }

        public PresentationCompositionDraft Draft
        {
            get;
        }

        public DerivedPresentationSnapshot Plan
        {
            get
            {
                return Resources.Plan;
            }
        }

        public FeatureAvailabilitySnapshot Availability
        {
            get
            {
                return Workspace.Applied.Availability;
            }
        }

        public bool IsValid
        {
            get
            {
                return !Consumed && !Released && Resources.IsValid && View.IsValid;
            }
        }

        internal PreparedPresentationComposition(object owner, PresentationCompositionDraft draft, FeatureConfigurationWorkspace workspace, PreparedPresentationResources resources, IPreparedPresentationView view, string themeIdentity, bool hasProgress)
        {
            Owner = owner;
            Draft = draft;
            Workspace = workspace;
            Resources = resources;
            View = view;
            ThemeIdentity = themeIdentity;
            HasProgress = hasProgress;
        }

        internal void Release()
        {
            if (Released || Consumed)
            {
                return;
            }

            Released = true;
            try
            {
                View.Dispose();
            }
            finally
            {
                Resources.Dispose();
            }
        }
    }
}
