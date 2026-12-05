namespace MorakMorak.Contracts
{
    public sealed class PrototypePolicyDocument
    {
        public string Key { get; }
        public string Version { get; }
        public string Text { get; }
        public object Input { get; }

        public PrototypePolicyDocument(string key, string version, string text, object input)
        {
            Key = key;
            Version = version;
            Text = text;
            Input = input;
        }
    }
}
