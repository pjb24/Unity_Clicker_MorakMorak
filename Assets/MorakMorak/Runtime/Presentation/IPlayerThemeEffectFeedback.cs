using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // Borrowed published-view port. The final host supplies it; the controller never owns output leases.
    public interface IPlayerThemeEffectFeedback
    {
        // Current published generation, or a negative value while no view is published.
        long Generation { get; }
        // "tap" or "purchase" -> configured space, or null when that effect role is undeclared.
        string GetSpace(string action);
        // Must reject stale execution/generation/duplicate tokens before forwarding to its owned coordinator.
        void PublishedSuccess(ThemeEffectRequest request);
    }
}
