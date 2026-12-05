using System;
namespace MorakMorak.Contracts
{
    public interface IThemeEffectLease : IDisposable
    {
        // Serialized host polling, without a game command callback. Cancel stops; Dispose releases owned output.
        // Both must be idempotent and must never affect a replacement generation or shared original assets.
        bool IsActive { get; }
        long Generation { get; }
        void Cancel();
    }
}
