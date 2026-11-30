namespace MorakMorak.Contracts
{
    public sealed class PresentationPackageEntry
    {
        public PresentationDocumentKind Kind
        {
            get;
        }

        public string Key
        {
            get;
        }

        public string SourcePath
        {
            get;
        }

        public string SourceSha256
        {
            get;
        }

        public string PayloadPath
        {
            get;
        }

        public string PayloadSha256
        {
            get;
        }

        public PresentationPackageEntry(PresentationDocumentKind kind, string key, string sourcePath, string sourceSha256, string payloadPath, string payloadSha256)
        {
            Kind = kind;
            Key = key;
            SourcePath = sourcePath;
            SourceSha256 = sourceSha256;
            PayloadPath = payloadPath;
            PayloadSha256 = payloadSha256;
        }
    }
}
