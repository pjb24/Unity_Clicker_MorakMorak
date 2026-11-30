using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class AppliedPresentationComposition
    {
        private bool _released;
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

        internal bool HasProgress
        {
            get;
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

        public AppliedFeatureConfiguration Configuration
        {
            get
            {
                return Workspace.Applied;
            }
        }

        public bool IsValid
        {
            get
            {
                return !_released && Resources.IsValid && View.IsValid;
            }
        }

        internal AppliedPresentationComposition(PreparedPresentationComposition prepared)
        {
            Workspace = prepared.Workspace;
            Resources = prepared.Resources;
            View = prepared.View;
            Draft = prepared.Draft;
            HasProgress = prepared.HasProgress;
        }

        internal void Release()
        {
            if (_released)
            {
                return;
            }

            _released = true;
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
