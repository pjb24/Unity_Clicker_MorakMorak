using System;
namespace MorakMorak.Contracts
{
    public interface IPreparedThemeDecoration : IDisposable
    {
        bool IsValid { get; }
        bool IsPublished { get; }
        string ThemeId { get; }
        int ThemeRevision { get; }
        long Generation { get; }
        // Dispose releases only this decoration/subscriptions, never borrowed assets or a replacement.
    }
}
