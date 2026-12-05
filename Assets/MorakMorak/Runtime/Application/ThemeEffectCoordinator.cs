using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // One published generation. Joins logical deadlines to borrowed output-port leases; no game commands.
    public sealed class ThemeEffectCoordinator : IThemeEffectOutput, IDisposable
    {
        private sealed class Marker { }
        private sealed class Lease : IThemeEffectLease
        {
            internal ThemeEffectCoordinator Owner;
            internal ThemeEffectLease Logical;
            internal IThemeEffectLease Output;
            internal bool Ended, CancelRequested;
            public bool IsActive { get { return !Ended && !Owner.IsClosed && Logical.IsActive; } }
            public long Generation { get { return Logical.Generation; } }
            public void Cancel() { Owner.Release(this); }
            public void Dispose() { Cancel(); }
        }
        private readonly ThemeEffectLifetime _lifetime;
        private readonly IThemeEffectOutput _output;
        private readonly List<Lease> _active = new List<Lease>();
        private readonly ConditionalWeakTable<object, Marker> _seen = new ConditionalWeakTable<object, Marker>();
        private bool _busy, _cancelRequested, _closeRequested;
        public bool IsClosed { get; private set; }
        public long Generation { get { return _lifetime.Generation; } }
        public int ActiveCount { get { return _active.Count; } }
        public FeatureDiagnostic CleanupError { get; private set; }

        public ThemeEffectCoordinator(GameplayStamp execution, long generation,
            IDictionary<string, ThemeAssetCatalogSnapshot.Effect> settings, IMonotonicClockSource clock, IThemeEffectOutput output)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _lifetime = new ThemeEffectLifetime(execution, generation, settings, clock);
        }

        // Input must already have been successfully published. Lifetime consumes its token before output.
        public FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request)
        {
            var blocked = RequestError(); if (blocked != null) { return FeatureValidationResult<IThemeEffectLease>.Failure(blocked); }
            _busy = true; ThemeEffectLease logical = null; IThemeEffectLease physical = null;
            try
            {
                Sweep(); // Observe natural completion before checking logical capacity for a new input.
                if (_closeRequested || _cancelRequested) { return Fail("ThemeEffectOperationCancelled"); }
                var admission = _lifetime.TryAcquirePublished(request);
                if (admission.IsValid) { logical = admission.Value; }
                Sweep(); // Admission may have expired/cancelled older logical leases while reading the clock.
                if (!admission.IsValid) { return FeatureValidationResult<IThemeEffectLease>.Failure(admission.Error); }
                if (_closeRequested || _cancelRequested) { return Fail("ThemeEffectOperationCancelled"); }
                var result = _output.TryPlay(request);
                if (result == null) { return Fail("MissingThemeEffectOutputResult"); }
                if (!result.IsValid) { return FeatureValidationResult<IThemeEffectLease>.Failure(result.Error); }
                // Never dispose a lease already transferred to this owner or another coordinator wrapper.
                Marker marker;
                if (result.Value is Lease || _seen.TryGetValue(result.Value, out marker)) { return Fail("ThemeEffectOutputLeaseReuseNotAllowed"); }
                _seen.Add(result.Value, new Marker()); physical = result.Value;
                if (!physical.IsActive || physical.Generation != Generation) { return Fail("InvalidThemeEffectOutputLease"); }
                if (_closeRequested || _cancelRequested) { return Fail("ThemeEffectOperationCancelled"); }
                var lease = new Lease { Owner = this, Logical = logical, Output = physical };
                _active.Add(lease); logical = null; physical = null;
                return FeatureValidationResult<IThemeEffectLease>.Success(lease);
            }
            catch (Exception error) { return Fault<IThemeEffectLease>("ThemeEffectOutputFailed", error); }
            finally
            {
                if (logical != null) { logical.Cancel(); }
                if (physical != null) { StopAndRelease(physical); }
                Finish();
            }
        }

        // Called by the future host every frame, even without player input.
        public FeatureValidationResult<MonotonicClockSample> Advance()
        {
            var blocked = RequestError(); if (blocked != null) { return FeatureValidationResult<MonotonicClockSample>.Failure(blocked); }
            _busy = true;
            try { var result = _lifetime.Advance(); Sweep(); return result; }
            finally { Finish(); }
        }
        private void Sweep()
        {
            foreach (var lease in _active.ToArray())
            {
                if (lease.CancelRequested || !lease.Logical.IsActive) { End(lease); continue; }
                try
                {
                    if (!lease.Output.IsActive) { _lifetime.TryComplete(lease.Logical); End(lease); }
                }
                catch (Exception error) { CleanupError = Diagnostic("ThemeEffectOutputStateFailed", error); End(lease); }
            }
        }
        private void Release(Lease lease)
        {
            if (lease.Ended) { return; }
            if (_busy) { lease.CancelRequested = true; return; }
            _busy = true;
            try { End(lease); } finally { Finish(); }
        }
        private void End(Lease lease)
        {
            if (lease.Ended) { return; }
            lease.Ended = true; _active.Remove(lease); lease.Logical.Cancel(); StopAndRelease(lease.Output);
        }
        private void StopAndRelease(IThemeEffectLease output)
        {
            try { output.Cancel(); } catch (Exception error) { CleanupError = Diagnostic("ThemeEffectOutputCancellationFailed", error); }
            try { output.Dispose(); } catch (Exception error) { CleanupError = Diagnostic("ThemeEffectOutputReleaseFailed", error); }
        }
        public void CancelAll()
        {
            if (IsClosed) { return; }
            if (_busy) { _cancelRequested = true; return; }
            _busy = true;
            try { CancelCore(); } finally { Finish(); }
        }
        private void CancelCore()
        {
            _lifetime.CancelAll();
            foreach (var lease in _active.ToArray()) { End(lease); }
        }
        private void Finish()
        {
            // Cleanup callbacks may request cancellation/close; process those before allowing new work.
            while (true)
            {
                if (_closeRequested || _cancelRequested)
                {
                    bool close = _closeRequested; _closeRequested = false; _cancelRequested = false;
                    CancelCore();
                    if (close) { IsClosed = true; _lifetime.Dispose(); _closeRequested = false; _cancelRequested = false; }
                }
                foreach (var lease in _active.ToArray()) { if (lease.CancelRequested) { End(lease); } }
                bool pendingEnd = false;
                foreach (var lease in _active) { if (lease.CancelRequested) { pendingEnd = true; break; } }
                if (!_closeRequested && !_cancelRequested && !pendingEnd) { break; }
            }
            _busy = false;
        }
        public void Dispose()
        {
            if (IsClosed) { return; }
            _closeRequested = true;
            if (_busy) { return; }
            _busy = true; Finish();
        }
        private FeatureDiagnostic RequestError()
        { return IsClosed || _closeRequested ? new FeatureDiagnostic("ThemeEffectCoordinatorClosed", "theme.effect")
            : _busy ? new FeatureDiagnostic("ThemeEffectCoordinatorBusy", "theme.effect") : null; }
        private static FeatureDiagnostic Diagnostic(string code, Exception error)
        { return new FeatureDiagnostic(code, "theme.effect.output", details: error.GetType().Name); }
        private static FeatureValidationResult<T> Fault<T>(string code, Exception error) where T : class
        { return FeatureValidationResult<T>.Failure(Diagnostic(code, error)); }
        private static FeatureValidationResult<IThemeEffectLease> Fail(string code)
        { return FeatureValidationResult<IThemeEffectLease>.Failure(new FeatureDiagnostic(code, "theme.effect.output")); }
    }
}
