using System;

namespace MorakMorak.Contracts
{
    // Opaque outside Presentation. Preparing a lease never activates a view or input.
    public interface IPreparedThemeAssets : IDisposable
    {
        string ThemeId
        {
            get;
        }

        int ThemeRevision
        {
            get;
        }

        bool IsValid
        {
            get;
        }
    }
}
