using System;
namespace MorakMorak.Contracts
{
    // Read-only presentation values after successful publication; never a game command or callback.
    public sealed class ThemeEffectRequest
    {
        public GameplayStamp Stamp { get; }
        public long Generation { get; }
        public long Sequence { get; }
        public string Action { get; }
        public string ContentId { get; }
        public ExactValue Amount { get; }
        public ExactValue LocalX { get; }
        public ExactValue LocalY { get; }
        public ThemeEffectRequest(GameplayStamp stamp, long generation, long sequence, string action, string contentId, ExactValue amount, ExactValue x, ExactValue y)
        {
            if (stamp == null || generation < 0 || sequence < 0 || action != "tap" && action != "purchase" || amount == null || amount.Numerator.Sign < 0
                || action == "purchase" && string.IsNullOrEmpty(contentId) || x == null || y == null || x.Numerator.Sign < 0 || x.Numerator >= x.Denominator || y.Numerator.Sign < 0 || y.Numerator >= y.Denominator)
            { throw new ArgumentException("InvalidThemeEffectRequest"); }
            Stamp = stamp; Generation = generation; Sequence = sequence; Action = action; ContentId = contentId; Amount = amount; LocalX = x; LocalY = y;
        }
    }
}
