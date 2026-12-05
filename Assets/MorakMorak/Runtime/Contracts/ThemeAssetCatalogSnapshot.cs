using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MorakMorak.Contracts
{
    // Detached immutable values. Only a successful Core validator establishes their validity.
    public sealed class ThemeAssetCatalogSnapshot
    {
        public sealed class Reference
        {
            public string Guid { get; }
            public string FileId { get; }
            public string TypeName { get; }
            public string Sha256 { get; }
            public string Identity { get { return Guid + ":" + FileId; } }
            public Reference(string guid, string fileId, string typeName, string sha256)
            { Guid = guid; FileId = fileId; TypeName = typeName; Sha256 = sha256; }
        }
        public sealed class Entry
        {
            public string Key { get; }
            public ThemeRoleKind Kind { get; }
            public Reference Asset { get; }
            public IReadOnlyList<Reference> Dependencies { get; }
            public Entry(string key, ThemeRoleKind kind, Reference asset, IEnumerable<Reference> dependencies)
            { Key = key; Kind = kind; Asset = asset; Dependencies = Copy(dependencies, ThemeV2Limits.EntryDependencies); }
        }
        public sealed class Effect
        {
            public string Key { get; }
            public int DurationMs { get; }
            public int MaxConcurrent { get; }
            public string Space { get; }
            public Effect(string key, int durationMs, int maxConcurrent, string space)
            { Key = key; DurationMs = durationMs; MaxConcurrent = maxConcurrent; Space = space; }
        }
        public int Schema { get { return 2; } }
        public string ThemeId { get; }
        public int ThemeRevision { get; }
        public string Fingerprint { get; }
        public IReadOnlyList<Entry> Entries { get; }
        public IReadOnlyList<Effect> Effects { get; }
        public ThemeAssetCatalogSnapshot(string themeId, int revision, IEnumerable<Entry> entries, IEnumerable<Effect> effects, string fingerprint)
        {
            ThemeId = themeId; ThemeRevision = revision; Fingerprint = fingerprint;
            Entries = Copy(entries, ThemeV2Limits.Entries); Effects = Copy(effects, ThemeV2Limits.Entries);
        }
        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values, int maximum)
        {
            if (values == null) { throw new ArgumentNullException(nameof(values)); }
            var result = new List<T>();
            foreach (T value in values)
            {
                if (result.Count >= maximum) { throw new ArgumentException("ThemeCatalogBudgetExceeded"); }
                result.Add(value);
            }
            return new ReadOnlyCollection<T>(result);
        }
    }
}
