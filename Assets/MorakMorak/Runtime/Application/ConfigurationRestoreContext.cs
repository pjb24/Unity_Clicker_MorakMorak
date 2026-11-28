namespace MorakMorak.Application
{
    public sealed class ConfigurationRestoreContext
    {
        internal readonly bool HasProgress;
        internal readonly bool IsKnown;
        internal readonly AppliedFeatureConfiguration Source;
        private ConfigurationRestoreContext(bool hasProgress, bool isKnown, AppliedFeatureConfiguration source)
        {
            HasProgress = hasProgress;
            IsKnown = isKnown;
            Source = source;
        }

        public static ConfigurationRestoreContext NewGame()
        {
            return new ConfigurationRestoreContext(false, true, null);
        }

        public static ConfigurationRestoreContext Unknown()
        {
            return new ConfigurationRestoreContext(true, false, null);
        }

        public static ConfigurationRestoreContext Existing(AppliedFeatureConfiguration source)
        {
            return new ConfigurationRestoreContext(true, source != null, source);
        }
    }
}
