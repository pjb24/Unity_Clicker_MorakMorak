namespace MorakMorak.Contracts
{
    public sealed class ConfigurationFileSnapshot
    {
        public string Text
        {
            get;
        }

        public string Version
        {
            get;
        }

        public ConfigurationFileSnapshot(string text, string version)
        {
            Text = text;
            Version = version;
        }
    }
}
