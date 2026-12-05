using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    public sealed class PreparedUnityThemeAssets : IPreparedThemeAssetsV2
    {
        private readonly UnityEngine.Object _catalog;
        private readonly System.Func<bool> _validity;
        public ThemeAssetCatalogSnapshot Catalog { get; }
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
                if (_disposed || _hasCatalog && _catalog == null || _validity != null && !_validity())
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

        internal PreparedUnityThemeAssets(ThemeDefinitionSnapshot theme, UnityEngine.Object catalog, Dictionary<string, UnityEngine.Object> assets, ThemeAssetCatalogSnapshot descriptor = null, System.Func<bool> validity = null)
        {
            ThemeId = theme.ThemeId;
            ThemeRevision = theme.Revision;
            _catalog = catalog;
            _hasCatalog = catalog != null;
            _assets = new Dictionary<string, UnityEngine.Object>(assets, System.StringComparer.Ordinal);
            Catalog = descriptor; _validity = validity;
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
        public UnityEngine.Object GetAsset(string role)
        { UnityEngine.Object asset; return IsValid && role != null && _assets.TryGetValue(role, out asset) ? asset : null; }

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
