using System;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    public sealed class PreparedPresentationResources : IDisposable
    {
        private bool _disposed;
        public DerivedPresentationSnapshot Plan
        {
            get;
        }

        public IPreparedThemeAssets Assets
        {
            get;
        }

        public bool IsValid
        {
            get
            {
                return !_disposed && Assets.IsValid;
            }
        }

        internal PreparedPresentationResources(DerivedPresentationSnapshot plan, IPreparedThemeAssets assets)
        {
            Plan = plan;
            Assets = assets;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                Assets.Dispose();
            }
        }
    }
}
