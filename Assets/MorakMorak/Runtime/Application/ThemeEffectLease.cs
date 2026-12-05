using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Logical lease only. The future adapter owns the preplaced instance and observes termination.
    public sealed class ThemeEffectLease : IThemeEffectLease
    {
        internal ThemeEffectLifetime Owner { get; }
        internal ExactValue Duration { get; }
        public ThemeEffectRequest Request { get; }
        public string EffectKey { get; }
        public int DurationMs { get; }
        public MonotonicClockSample StartedAt { get; }
        public ThemeEffectLeaseState State { get; internal set; }
        public bool IsActive { get { return State == ThemeEffectLeaseState.Active; } }
        public long Generation { get { return Request.Generation; } }

        internal ThemeEffectLease(ThemeEffectLifetime owner, ThemeEffectRequest request,
            ThemeAssetCatalogSnapshot.Effect settings, MonotonicClockSample startedAt)
        {
            Owner = owner; Request = request; EffectKey = settings.Key; DurationMs = settings.DurationMs;
            Duration = ExactValue.Create(settings.DurationMs, 1000); StartedAt = startedAt;
            State = ThemeEffectLeaseState.Active;
        }

        public void Cancel() { Owner.End(this, ThemeEffectLeaseState.Cancelled); }
        public void Dispose() { Cancel(); }
    }
}
