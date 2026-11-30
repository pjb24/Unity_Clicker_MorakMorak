using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public sealed class PreparedUnityThemeAssets : IPreparedThemeAssets
    {
        private readonly ThemeAssetCatalog _catalog;
        private readonly bool _hasCatalog;
        private readonly Dictionary<string, UnityEngine.Object> _assets;
        private bool _disposed;
        public string ThemeId
        {
            get;
        }

        public int ThemeRevision
        {
            get;
        }

        public bool IsValid
        {
            get
            {
                if (_disposed || _hasCatalog && _catalog == null)
                {
                    return false;
                }

                foreach (UnityEngine.Object asset in _assets.Values)
                {
                    if (asset == null)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        internal PreparedUnityThemeAssets(ThemeDefinitionSnapshot theme, ThemeAssetCatalog catalog, Dictionary<string, UnityEngine.Object> assets)
        {
            ThemeId = theme.ThemeId;
            ThemeRevision = theme.Revision;
            _catalog = catalog;
            _hasCatalog = catalog != null;
            _assets = new Dictionary<string, UnityEngine.Object>(assets, System.StringComparer.Ordinal);
        }

        public Sprite GetSprite(string role)
        {
            UnityEngine.Object asset;
            return IsValid && role != null && _assets.TryGetValue(role, out asset) ? asset as Sprite : null;
        }

        public AudioClip GetAudio(string role)
        {
            UnityEngine.Object asset;
            return IsValid && role != null && _assets.TryGetValue(role, out asset) ? asset as AudioClip : null;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _assets.Clear();
            }
        }
    }
}
