using System.Collections.Generic;

namespace MorakMorak.Contracts
{
    public sealed class PresentationPackageManifest
    {
        public int Schema
        {
            get;
        }

        public string Scope
        {
            get;
        }

        public IReadOnlyList<PresentationPackageEntry> Entries
        {
            get;
        }

        public PresentationPackageManifest(int schema, string scope, IEnumerable<PresentationPackageEntry> entries)
        {
            Schema = schema;
            Scope = scope;
            Entries = new List<PresentationPackageEntry>(entries).AsReadOnly();
        }
    }
}
