using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class PresentationCompositionDraft
    {
        internal object Owner
        {
            get;
        }

        internal FeatureSupportInput Support
        {
            get;
        }

        public int Generation
        {
            get;
        }

        public PreparedPresentationPackage Package
        {
            get;
        }

        public string GameId
        {
            get;
        }

        public string SelectionKey
        {
            get;
        }

        public string ConfigurationText
        {
            get;
        }

        public bool IsEditedConfiguration
        {
            get;
        }

        public bool IsTestSupport
        {
            get
            {
                return Support.IsTestScope;
            }
        }

        internal PresentationCompositionDraft(object owner, int generation, PreparedPresentationPackage package, string gameId, string selectionKey, string text, FeatureSupportInput support, bool edited)
        {
            Owner = owner;
            Generation = generation;
            Package = package;
            GameId = gameId;
            SelectionKey = selectionKey;
            ConfigurationText = text;
            Support = new FeatureSupportInput(support.Revision, support.IsTestScope, support.Registrations);
            IsEditedConfiguration = edited;
        }
    }
}
