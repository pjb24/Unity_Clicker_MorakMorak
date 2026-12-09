using System;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Presentation
{
    // One explicit capture per Host lifetime. Synchronous bounded delivery; no queued payload or retry.
    public sealed class PlayerObservationSession : IDisposable
    {
        public const int MaximumAttempts = 600;
        public const double IntervalSeconds = 1;
        private readonly Func<double> _clock;
        private readonly Action<string> _sink;
        private readonly Func<PlayerObservation, string, string, string, string, PlayerObservationFormatter.Packet> _format;
        private readonly string _captureId;
        private object _segmentToken;
        private GameplayStamp _execution;
        private int _segment, _executionId;
        private long _version;
        private bool _busy;
        private double? _lastClock, _lastAttempt;
        public bool Enabled { get; private set; }
        public int Attempts { get; private set; }
        public string Status { get; private set; }
        public string CaptureId { get { return _captureId; } }

        public PlayerObservationSession(bool enabled, Func<double> clock, Action<string> sink,
            Func<PlayerObservation, string, string, string, string, PlayerObservationFormatter.Packet> format = null)
        {
            if (enabled && (clock == null || sink == null)) { throw new ArgumentNullException("observation port"); }
            Enabled = enabled; _clock = clock; _sink = sink; _format = format ?? PlayerObservationFormatter.Format;
            _captureId = enabled ? Guid.NewGuid().ToString("N") : null; Status = enabled ? "Ready" : "Disabled";
        }
        public void Advance(object segmentToken, GameplayStamp execution, Func<bool> isCurrent, Func<PlayerObservation> collect)
        {
            if (!Enabled || _busy) { return; } // No diagnostic clock, lease, collector, format or sink when disabled/exhausted.
            _busy = true; long version = _version;
            try
            {
                if (segmentToken == null || execution == null || isCurrent == null || collect == null || !isCurrent()) { Suspend(); return; }
                if (!Enabled || version != _version) { return; }
                double now;
                try { now = _clock(); } catch (Exception) { Stop("ClockFailed"); return; }
                if (double.IsNaN(now) || double.IsInfinity(now) || now < 0 || _lastClock.HasValue && now < _lastClock.Value)
                { Stop("InvalidClock"); return; }
                _lastClock = now;
                if (!CanContinue(version, isCurrent)) { return; }
                if (_lastAttempt.HasValue && now - _lastAttempt.Value < IntervalSeconds) { return; }
                _lastAttempt = now; Attempts++;
                if (!ReferenceEquals(_segmentToken, segmentToken)) { _segmentToken = segmentToken; _segment++; }
                if (_execution == null || !_execution.SameExecution(execution)) { _execution = execution; _executionId++; }
                PlayerObservation observation;
                try { observation = collect(); } catch (Exception) { Stop("CaptureFailed"); return; }
                if (!CanContinue(version, isCurrent)) { return; }
                if (observation == null || observation.Current != null && !execution.Matches(observation.Current.Gameplay.State.Stamp))
                { Status = "SourceChanged"; return; }
                PlayerObservationFormatter.Packet packet;
                try
                {
                    packet = _format(observation, _captureId, _segment.ToString(CultureInfo.InvariantCulture),
                        Attempts.ToString(CultureInfo.InvariantCulture), _executionId.ToString(CultureInfo.InvariantCulture));
                }
                catch (Exception) { Stop("FormatFailed"); return; }
                if (!CanContinue(version, isCurrent)) { return; }
                Status = packet.Status;
                foreach (string line in packet.Lines)
                {
                    if (!CanContinue(version, isCurrent)) { return; }
                    try { _sink(line); } catch (Exception) { Stop("SinkFailed"); return; }
                }
            }
            catch (Exception) { Stop("LeaseFailed"); }
            finally
            {
                _busy = false;
                if (Enabled && Attempts >= MaximumAttempts) { Stop("QuotaReached"); }
            }
        }
        private bool CanContinue(long version, Func<bool> isCurrent)
        {
            if (!Enabled || version != _version) { return false; }
            if (!isCurrent()) { Suspend(); return false; }
            return Enabled && version == _version;
        }
        public void Suspend()
        {
            if (!Enabled) { return; }
            _version = unchecked(_version + 1); _segmentToken = null; Status = "Suspended";
            // Keep last attempt/clock/quota. Resume samples only the latest state, at most once per second.
        }
        public void Stop(string reason = "Stopped")
        { Enabled = false; _version = unchecked(_version + 1); _segmentToken = null; _execution = null; Status = reason; }
        public void Dispose() { Stop("Disposed"); }
    }
}
