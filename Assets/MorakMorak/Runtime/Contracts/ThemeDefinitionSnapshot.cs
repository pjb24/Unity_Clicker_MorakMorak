using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace MorakMorak.Contracts
{
    // Detached values, not evidence of validation, asset resolution or permission to publish.
    public sealed class ThemeDefinitionSnapshot
    {
        public int Schema { get; }
        public string ThemeId { get; }
        public int Revision { get; }
        public IReadOnlyDictionary<string, ThemeRoleValue> Roles { get; }
        public IReadOnlyList<ThemeRoleValue> AssetReferences { get; }

        public ThemeDefinitionSnapshot(int schema, string themeId, int revision, IEnumerable<ThemeRoleValue> roles)
        {
            if (themeId == null || roles == null)
            {
                throw new ArgumentNullException("theme snapshot input");
            }

            Schema = schema;
            ThemeId = themeId;
            Revision = revision;
            SortedDictionary<string, ThemeRoleValue> copy = new SortedDictionary<string, ThemeRoleValue>(StringComparer.Ordinal);
            foreach (ThemeRoleValue role in roles)
            {
                if (role == null)
                {
                    throw new ArgumentException("A theme role cannot be null.", nameof(roles));
                }

                copy.Add(role.Key, role);
            }

            Roles = new ReadOnlyDictionary<string, ThemeRoleValue>(copy);
            List<ThemeRoleValue> references = new List<ThemeRoleValue>();
            foreach (ThemeRoleValue role in copy.Values)
            {
                if (role.Kind == ThemeRoleKind.Sprite || role.Kind == ThemeRoleKind.Audio)
                {
                    references.Add(role);
                }
            }

            AssetReferences = references.AsReadOnly();
        }
    }
}
