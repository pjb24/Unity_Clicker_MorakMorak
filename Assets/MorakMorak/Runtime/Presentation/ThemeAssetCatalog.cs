using System;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    [CreateAssetMenu(menuName = "MorakMorak/Theme Asset Catalog")]
    public sealed class ThemeAssetCatalog : ScriptableObject
    {
        [SerializeField]
        private string _themeId;
        [SerializeField]
        private Entry[] _entries = new Entry[0];
        public string ThemeId
        {
            get
            {
                return _themeId;
            }
        }

        public Entry[] CopyEntries()
        {
            return _entries == null ? null : (Entry[])_entries.Clone();
        }

        // Authoring only: callers in Editor must own Undo/dirty/save. No live lease is edited.
        public void Configure(string themeId, Entry[] entries)
        {
            _themeId = themeId;
            _entries = entries == null ? null : (Entry[])entries.Clone();
        }

        [Serializable]
        public sealed class Entry
        {
            [SerializeField]
            private string _key;
            [SerializeField]
            private ThemeRoleKind _kind;
            [SerializeField]
            private UnityEngine.Object _asset;
            public string Key
            {
                get
                {
                    return _key;
                }
            }

            public ThemeRoleKind Kind
            {
                get
                {
                    return _kind;
                }
            }

            public UnityEngine.Object Asset
            {
                get
                {
                    return _asset;
                }
            }

            public Entry(string key, ThemeRoleKind kind, UnityEngine.Object asset)
            {
                _key = key;
                _kind = kind;
                _asset = asset;
            }
        }
    }
}
