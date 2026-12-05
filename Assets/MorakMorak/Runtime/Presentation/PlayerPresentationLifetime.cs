using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // Owns the coordinator, borrows the prepared context. Final composition closes this before outputs/assets.
    public sealed class PlayerPresentationLifetime : IPlayerThemeEffectFeedback, IDisposable
    {
        private sealed class Frame
        {
            internal Transform Anchor;
            internal UnityThemeEffectOutput.PanelFrame Panel;
            private Matrix4x4 _world, _projection, _view;
            private Rect _rect, _pixels;
            private bool _captured;
            internal bool Read(out bool changed)
            {
                changed = false;
                if (Anchor == null || Panel != null && !Panel.IsValid) { return false; }
                Matrix4x4 world = Anchor.localToWorldMatrix;
                Matrix4x4 projection = Panel == null ? Matrix4x4.identity : Panel.Camera.projectionMatrix;
                Matrix4x4 view = Panel == null ? Matrix4x4.identity : Panel.Camera.worldToCameraMatrix;
                if (!Finite(world) || !Finite(projection) || !Finite(view)) { return false; }
                Rect rect = Panel == null ? default(Rect) : Panel.Camera.rect;
                Rect pixels = Panel == null ? default(Rect) : Panel.Camera.pixelRect;
                changed = _captured && (!_world.Equals(world) || !_projection.Equals(projection) || !_view.Equals(view) || _rect != rect || _pixels != pixels);
                _world = world; _projection = projection; _view = view; _rect = rect; _pixels = pixels; _captured = true;
                return true;
            }
            private static bool Finite(Matrix4x4 matrix)
            { for (int i = 0; i < 16; i++) { if (float.IsNaN(matrix[i]) || float.IsInfinity(matrix[i])) { return false; } } return true; }
        }
        private readonly PreparedPlayerPresentation _context;
        private readonly ThemeEffectCoordinator _effects;
        private readonly Func<long> _publishedGeneration;
        private readonly Dictionary<string, ThemeAssetCatalogSnapshot.Effect> _settings;
        private readonly Frame[] _frames;
        private GameplayStamp _current;
        private long _lastRevision, _lastSequence;
        private object _cancellation = new object();
        private bool _activated, _busy, _checking, _focused = true, _paused, _blocked, _running = true;
        public bool IsClosed { get; private set; }
        public FeatureDiagnostic LastError { get; private set; }
        public long Generation { get { return Available() ? _context.Generation : -1; } }

        // On successful construction coordinator ownership transfers here; context/output ownership does not.
        public PlayerPresentationLifetime(PreparedPlayerPresentation context, ThemeEffectCoordinator effects, Func<long> publishedGeneration)
        {
            if (context == null || !context.IsValid || effects == null || effects.IsClosed || effects.Generation != context.Generation || publishedGeneration == null)
            { throw new ArgumentException("InvalidPlayerPresentationLifetime"); }
            _context = context; _effects = effects; _publishedGeneration = publishedGeneration;
            _settings = context.CopyEffectSettings(); _current = context.Execution; _lastRevision = context.Execution.Revision;
            var frames = new List<Frame>(); var anchors = new HashSet<Transform>();
            foreach (var slot in context.Bindings.CopyEffects())
            { if (anchors.Add(slot.Anchor)) { frames.Add(new Frame { Anchor = slot.Anchor }); } }
            foreach (var panel in context.Bindings.CopyPanels().Values)
            {
                // A panel camera affects every pool in that projection; poll it even with no active lease/input.
                if (frames.Count == 0) { throw new ArgumentException("MissingPreparedEffectSlot"); }
                frames.Add(new Frame { Anchor = frames[0].Anchor, Panel = panel });
            }
            _frames = frames.ToArray();
        }
        public bool Activate()
        {
            if (IsClosed || !OwnsPublishedGeneration() || !_context.IsValid || _effects.IsClosed) { return false; }
            if (_activated) { return true; }
            bool changed;
            if (!ReadFrames(out changed)) { return false; }
            _activated = true; return true;
        }
        public string GetSpace(string action)
        {
            ThemeAssetCatalogSnapshot.Effect setting;
            return action == "tap" || action == "purchase"
                ? _settings.TryGetValue(action == "tap" ? "tap-success-effect" : "purchase-success-effect", out setting) ? setting.Space : null : null;
        }
        public void PublishedSuccess(ThemeEffectRequest request)
        {
            if (IsClosed || _busy || request == null || request.Generation != _context.Generation || !_context.Execution.SameExecution(request.Stamp)
                || request.Stamp.Revision <= _lastRevision || request.Sequence <= _lastSequence) { return; }
            // Consume even a blocked/cancelled admission. It can never become a deferred replay after resume.
            _lastRevision = request.Stamp.Revision; _lastSequence = request.Sequence;
            _busy = true; object cancellation = _cancellation;
            try
            {
                if (!Available() || !ReferenceEquals(cancellation, _cancellation)) { return; }
                bool changed;
                if (!ReadFrames(out changed) || changed) { CancelAll(); return; }
                if (!Available() || !ReferenceEquals(cancellation, _cancellation)) { return; }
                var result = _effects.TryPlay(request);
                if (!result.IsValid) { LastError = result.Error; }
                // Coordinator owns all returned leases and handles reentrant cancellation before returning.
            }
            catch (Exception error) { Fault("PlayerEffectDeliveryFailed", error); CancelAll(); }
            finally { _busy = false; }
        }
        public void ObserveSession(GameplayStamp current, bool active, bool running)
        {
            if (IsClosed) { return; }
            if (current != null && _context.Execution.SameExecution(current) && current.Revision < _current.Revision) { return; }
            if (!active || current == null || !_context.IsUsableFor(current, _context.Generation)) { Dispose(); return; }
            _current = current;
            if (_running != running) { _running = running; CancelAll(); }
        }
        public void Advance()
        {
            if (IsClosed || _busy) { return; }
            _busy = true;
            try
            {
                if (!Available()) { return; }
                bool changed;
                if (!ReadFrames(out changed)) { CancelAll(); return; }
                if (changed) { CancelAll(); }
                if (!Available()) { return; }
                var result = _effects.Advance(); if (!result.IsValid) { LastError = result.Error; }
                if (_effects.CleanupError != null) { LastError = _effects.CleanupError; }
            }
            catch (Exception error) { Fault("PlayerPresentationAdvanceFailed", error); CancelAll(); }
            finally { _busy = false; }
        }
        public void SetFocused(bool focused) { if (IsClosed || _focused == focused) { return; } _focused = focused; CancelAll(); }
        public void SetPaused(bool paused) { if (IsClosed || _paused == paused) { return; } _paused = paused; CancelAll(); }
        public void SetBlocked(bool blocked) { if (IsClosed || _blocked == blocked) { return; } _blocked = blocked; CancelAll(); }
        public void CancelAll()
        {
            if (IsClosed) { return; }
            _cancellation = new object();
            try { _effects.CancelAll(); if (_effects.CleanupError != null) { LastError = _effects.CleanupError; } }
            catch (Exception error) { Fault("PlayerPresentationCancellationFailed", error); }
        }
        private bool Available()
        {
            if (IsClosed || !_activated) { return false; }
            if (!_context.IsUsableFor(_current, _context.Generation) || _effects.IsClosed) { Dispose(); return false; }
            if (!OwnsPublishedGeneration() || IsClosed) { return false; }
            if (!_context.IsUsableFor(_current, _context.Generation) || _effects.IsClosed) { Dispose(); return false; }
            return _focused && !_paused && !_blocked && _running;
        }
        private bool OwnsPublishedGeneration()
        {
            if (IsClosed || _checking) { return false; }
            _checking = true; object cancellation = _cancellation;
            try
            {
                long generation = _publishedGeneration();
                if (IsClosed || !ReferenceEquals(cancellation, _cancellation)) { return false; }
                if (generation == _context.Generation) { return true; }
                if (_activated) { Dispose(); } return false;
            }
            catch (Exception error) { Fault("PlayerPresentationGenerationUnavailable", error); CancelAll(); return false; }
            finally { _checking = false; }
        }
        private bool ReadFrames(out bool changed)
        {
            changed = false;
            foreach (var frame in _frames)
            {
                bool itemChanged;
                if (!frame.Read(out itemChanged)) { LastError = new FeatureDiagnostic("InvalidPlayerPresentationFrame", "player.presentation"); return false; }
                changed |= itemChanged;
            }
            return true;
        }
        public void Dispose()
        {
            if (IsClosed) { return; } IsClosed = true; _activated = false; _cancellation = new object();
            try { _effects.Dispose(); if (_effects.CleanupError != null) { LastError = _effects.CleanupError; } }
            catch (Exception error) { Fault("PlayerPresentationCloseFailed", error); }
        }
        private void Fault(string code, Exception error)
        { LastError = new FeatureDiagnostic(code, "player.presentation", details: error.GetType().Name); }
    }
}
