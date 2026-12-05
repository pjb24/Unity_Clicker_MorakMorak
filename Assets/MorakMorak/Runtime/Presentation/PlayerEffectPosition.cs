using System;
using MorakMorak.Contracts;
using UnityEngine;

namespace MorakMorak.Presentation
{
    // Captured before command publication can refresh or move the view. No game/movement coordinates change.
    public sealed class PlayerEffectPosition
    {
        private const int NormalizedPrecision = 1 << 24;
        private readonly ExactValue _panelX, _panelY, _anchorX, _anchorY;
        private PlayerEffectPosition(Vector2 panelPosition, Rect panelRect, Vector2 inputLocalPosition, Rect inputRect)
        {
            Normalize(panelPosition, panelRect, false, out _panelX, out _panelY);
            Normalize(inputLocalPosition, inputRect, true, out _anchorX, out _anchorY);
        }
        public static PlayerEffectPosition Capture(Vector2 panelPosition, Rect panelRect, Vector2 inputLocalPosition, Rect inputRect)
        { return new PlayerEffectPosition(panelPosition, panelRect, inputLocalPosition, inputRect); }
        public bool TryGet(string space, out ExactValue x, out ExactValue y)
        {
            x = null; y = null;
            if (space == "panel-local") { x = _panelX; y = _panelY; }
            if (space == "anchor-local") { x = _anchorX; y = _anchorY; }
            return x != null && y != null;
        }
        private static void Normalize(Vector2 point, Rect rect, bool positiveY, out ExactValue x, out ExactValue y)
        {
            x = null; y = null;
            if (!Finite(point.x) || !Finite(point.y) || !Finite(rect.x) || !Finite(rect.y)
                || !Finite(rect.width) || !Finite(rect.height) || rect.width <= 0 || rect.height <= 0) { return; }
            double unitX = ((double)point.x - rect.x) / rect.width, unitY = ((double)point.y - rect.y) / rect.height;
            if (unitX < 0 || unitX > 1 || unitY < 0 || unitY > 1) { return; }
            // UI has a top-left origin. An authored native anchor's Rect uses positive local Y upwards.
            if (positiveY) { unitY = 1 - unitY; }
            x = Unit(unitX); y = Unit(unitY);
        }
        private static ExactValue Unit(double value)
        {
            // Requests are half-open [0,1); retain inclusive UI edges at the last representable pool unit.
            return ExactValue.Create(Math.Min(NormalizedPrecision - 1, (long)Math.Floor(value * NormalizedPrecision)), NormalizedPrecision);
        }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
