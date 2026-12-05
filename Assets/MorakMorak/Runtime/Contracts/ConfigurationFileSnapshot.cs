namespace MorakMorak.Contracts
{
    public sealed class ConfigurationFileSnapshot
    {
        private readonly byte[] _originalBytes;
        public byte[] CopyOriginalBytes() { return _originalBytes == null ? null : (byte[])_originalBytes.Clone(); }
        public string Text
        {
            get;
        }

        public string Version
        {
            get;
        }

        public ConfigurationFileSnapshot(string text, string version, byte[] originalBytes = null)
        {
            Text = text;
            Version = version;
            _originalBytes = originalBytes == null ? null : (byte[])originalBytes.Clone();
        }
    }
}
