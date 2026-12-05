using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Core;

namespace MorakMorak.Application
{
    // One published view generation. No game command, rendering, pool growth or engine callback port.
    public sealed class ThemeEffectLifetime : IDisposable
    {
        private readonly GameplayStamp _execution;
        private readonly IMonotonicClockSource _clock;
        private readonly Dictionary<string, ThemeAssetCatalogSnapshot.Effect> _settings;
        private readonly List<ThemeEffectLease> _active = new List<ThemeEffectLease>();
        private TimePolicy.ClockSample _lastSample;
        private long _lastRevision, _lastSequence = -1;
        public long Generation { get; }
        public int ActiveCount { get { return _active.Count; } }
        public bool IsClosed { get; private set; }

        // Settings map the two success-effect roles to already validated catalog settings.
        // This boundary checks lifetime/capacity bounds; it does not replace Core/Unity asset validation.
        public ThemeEffectLifetime(GameplayStamp execution, long generation,
            IDictionary<string, ThemeAssetCatalogSnapshot.Effect> settings, IMonotonicClockSource clock)
        {
            if (execution == null || settings == null || clock == null) { throw new ArgumentNullException("effect lifetime ports"); }
            if (generation < 0) { throw new ArgumentOutOfRangeException(nameof(generation)); }
            _settings = new Dictionary<string, ThemeAssetCatalogSnapshot.Effect>(StringComparer.Ordinal);
            foreach (var pair in settings)
            {
                var value = pair.Value;
                if (_settings.Count >= 2 || pair.Key != "tap-success-effect" && pair.Key != "purchase-success-effect" || value == null
                    || string.IsNullOrWhiteSpace(value.Key) || value.DurationMs < 1 || value.DurationMs > ThemeV2Limits.EffectDurationMs
                    || value.MaxConcurrent < 1 || value.MaxConcurrent > ThemeV2Limits.ConcurrentPerRole
                    || value.Space != "panel-local" && value.Space != "anchor-local") { throw new ArgumentException("InvalidThemeEffectSettings", nameof(settings)); }
                foreach (var existing in _settings.Values)
                {
                    if (existing.Key == value.Key && (existing.DurationMs != value.DurationMs || existing.MaxConcurrent != value.MaxConcurrent || existing.Space != value.Space))
                    { throw new ArgumentException("ConflictingThemeEffectSettings", nameof(settings)); }
                }
                _settings.Add(pair.Key, value);
            }
            _execution = execution; _lastRevision = execution.Revision; Generation = generation; _clock = clock;
        }

        // Caller supplies a successful published input, never pointer-down, rejected input or a refresh.
        // Tokens are consumed before clock/output work, even when optional feedback cannot be admitted.
        public FeatureValidationResult<ThemeEffectLease> TryAcquirePublished(ThemeEffectRequest request)
        {
            if (IsClosed) { return Fail<ThemeEffectLease>("ThemeEffectLifetimeClosed"); }
            if (request == null || request.Generation != Generation || !_execution.SameExecution(request.Stamp)) { return Fail<ThemeEffectLease>("StaleThemeEffectRequest"); }
            if (request.Stamp.Revision <= _lastRevision || request.Sequence <= _lastSequence) { return Fail<ThemeEffectLease>("DuplicateThemeEffectRequest"); }
            _lastRevision = request.Stamp.Revision; _lastSequence = request.Sequence;
            string role = request.Action == "tap" ? "tap-success-effect" : "purchase-success-effect";
            ThemeAssetCatalogSnapshot.Effect settings;
            if (!_settings.TryGetValue(role, out settings)) { return Fail<ThemeEffectLease>("ThemeEffectNotConfigured"); }
            var sample = Advance();
            if (!sample.IsValid) { return FeatureValidationResult<ThemeEffectLease>.Failure(sample.Error); }
            int sameKey = 0;
            foreach (var lease in _active) { if (lease.EffectKey == settings.Key) { sameKey++; } }
            // Aliased roles share the same key's capacity rather than duplicating its pool allowance.
            if (_active.Count >= ThemeV2Limits.ConcurrentPerView || sameKey >= settings.MaxConcurrent)
            { return Fail<ThemeEffectLease>("PresentationEffectCapacityExceeded"); }
            var result = new ThemeEffectLease(this, request, settings, sample.Value);
            _active.Add(result);
            return FeatureValidationResult<ThemeEffectLease>.Success(result);
        }

        // The host must poll independently of game input, and CancelAll on focus/pause/disable.
        public FeatureValidationResult<MonotonicClockSample> Advance()
        {
            if (IsClosed) { return Fail<MonotonicClockSample>("ThemeEffectLifetimeClosed"); }
            FeatureValidationResult<MonotonicClockSample> read;
            try { read = _clock.ReadMonotonic(); }
            catch (Exception error)
            {
                CancelAll();
                return FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic("TimeSourceUnavailable", "theme.effect.clock", details: error.GetType().Name));
            }
            if (read == null || !read.IsValid)
            {
                CancelAll();
                return read ?? Fail<MonotonicClockSample>("MissingTimeSourceResult");
            }
            try
            {
                // One budget for this whole presentation observation, never one budget per lease.
                var numbers = new NumericPolicy(new NumericBudget()); var time = new TimePolicy(numbers);
                var now = Sample(read.Value);
                time.MonotonicDelta(_lastSample ?? now, now);
                var expired = new List<ThemeEffectLease>();
                foreach (var lease in _active)
                {
                    var elapsed = time.MonotonicDelta(Sample(lease.StartedAt), now);
                    if (numbers.Compare(elapsed, lease.Duration) >= 0) { expired.Add(lease); }
                }
                _lastSample = now;
                foreach (var lease in expired) { End(lease, ThemeEffectLeaseState.Expired); }
                return read;
            }
            catch (PolicyException error)
            {
                // Optional presentation must not run indefinitely when its clock becomes invalid.
                CancelAll();
                return Fail<MonotonicClockSample>(error.Code);
            }
        }

        public bool TryComplete(ThemeEffectLease lease) { return End(lease, ThemeEffectLeaseState.Completed); }

        internal bool End(ThemeEffectLease lease, ThemeEffectLeaseState state)
        {
            if (IsClosed || state == ThemeEffectLeaseState.Active || lease == null || !ReferenceEquals(lease.Owner, this) || !lease.IsActive || !_active.Remove(lease)) { return false; }
            lease.State = state;
            return true;
        }

        public void CancelAll()
        {
            foreach (var lease in _active) { lease.State = ThemeEffectLeaseState.Cancelled; }
            _active.Clear(); _lastSample = null;
        }

        public void Dispose()
        {
            if (IsClosed) { return; }
            CancelAll(); IsClosed = true;
        }

        private static TimePolicy.ClockSample Sample(MonotonicClockSample value)
        { return new TimePolicy.ClockSample(value.Epoch, value.Counter, value.Frequency); }
        private static FeatureValidationResult<T> Fail<T>(string code) where T : class
        { return FeatureValidationResult<T>.Failure(new FeatureDiagnostic(code, "theme.effect")); }
    }
}
