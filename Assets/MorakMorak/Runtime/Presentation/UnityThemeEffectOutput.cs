using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // One physical pool/capacity/sequence owner for both spaces. No new visual objects or UI nodes.
    public sealed class UnityThemeEffectOutput : IThemeEffectOutput, IDisposable
    {
        public sealed class PanelFrame
        {
            public Camera Camera { get; }
            public Rect Viewport { get; }
            // Host supplies the rectangle occupied by the panel in this camera's normalized viewport.
            // Input is normalized panel-local (top-left origin). No automatic UIDocument/screen inference.
            public PanelFrame(Camera camera, Rect viewport) { Camera = camera; Viewport = viewport; }
            internal bool IsValid
            {
                get { return Camera != null && Camera.isActiveAndEnabled && Finite(Camera.pixelRect.width) && Finite(Camera.pixelRect.height)
                    && Camera.pixelRect.width > 0 && Camera.pixelRect.height > 0 && Finite(Viewport.x) && Finite(Viewport.y)
                    && Finite(Viewport.width) && Finite(Viewport.height) && Viewport.width > 0 && Viewport.height > 0
                    && Viewport.x >= 0 && Viewport.y >= 0 && Viewport.xMax <= 1 && Viewport.yMax <= 1; }
            }
            internal bool TryProject(ThemeEffectRequest request, UnityAnchorThemeEffectOutput.Slot slot, float z, out Vector3 position)
            {
                position = Vector3.zero;
                if (!IsValid || slot.Anchor == null) { return false; }
                var viewport = new Vector3(Viewport.x + UnityAnchorThemeEffectOutput.Unit(request.LocalX) * Viewport.width,
                    Viewport.y + (1 - UnityAnchorThemeEffectOutput.Unit(request.LocalY)) * Viewport.height, 0);
                var ray = Camera.ViewportPointToRay(viewport);
                var normal = Vector3.Cross(slot.Anchor.TransformVector(Vector3.right), slot.Anchor.TransformVector(Vector3.up));
                var origin = slot.Anchor.TransformPoint(new Vector3(0, 0, z));
                if (!Finite(ray.origin) || !Finite(ray.direction) || !Finite(normal) || !Finite(origin)
                    || !Finite(normal.sqrMagnitude) || normal.sqrMagnitude < 1e-12f) { return false; }
                float distance;
                if (!new Plane(normal, origin).Raycast(ray, out distance) || !Finite(distance)) { return false; }
                var local = slot.Anchor.InverseTransformPoint(ray.GetPoint(distance));
                // The panel's valid top edge maps to the plane's maximum Y: clip bounds are inclusive.
                float tolerance = 1e-6f * Mathf.Max(1, Mathf.Max(slot.Area.width, slot.Area.height));
                if (!Finite(local) || local.x < slot.Area.xMin - tolerance || local.x > slot.Area.xMax + tolerance
                    || local.y < slot.Area.yMin - tolerance || local.y > slot.Area.yMax + tolerance) { return false; }
                position = new Vector3(local.x, local.y, z); return true;
            }
            private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
            private static bool Finite(Vector3 value) { return Finite(value.x) && Finite(value.y) && Finite(value.z); }
        }
        private readonly UnityAnchorThemeEffectOutput _pool;
        public long Generation { get { return _pool.Generation; } }
        public bool IsClosed { get { return _pool.IsClosed; } }
        public int PoolSize { get { return _pool.PoolSize; } }
        public int ActiveCount { get { return _pool.ActiveCount; } }
        public FeatureDiagnostic CleanupError { get { return _pool.CleanupError; } }
        public UnityThemeEffectOutput(ThemeDefinitionSnapshot theme, PreparedUnityThemeAssets assets, GameplayStamp execution, long generation,
            UnityAnchorThemeEffectOutput.Slot[] slots, Shader[] hostShaders, IDictionary<string, PanelFrame> panelFrames)
        {
            if (panelFrames == null) { throw new ArgumentNullException(nameof(panelFrames)); }
            _pool = new UnityAnchorThemeEffectOutput(theme, assets, execution, generation, slots, hostShaders, panelFrames);
        }
        public FeatureValidationResult<IThemeEffectLease> TryPlay(ThemeEffectRequest request) { return _pool.TryPlay(request); }
        public void CancelAll() { _pool.CancelAll(); }
        public void Dispose() { _pool.Dispose(); }
    }
}
