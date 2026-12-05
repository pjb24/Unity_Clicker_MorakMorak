using System;
using System.Collections.Generic;

namespace MorakMorak.Presentation
{
    // All pointers, including information/scroll pointers, participate in the first-until-all-released lock.
    public sealed class PlayerPointerModel
    {
        public const string TapAction = "tap";
        private readonly HashSet<int> _held = new HashSet<int>();
        private readonly double _maximumMovement;
        private int _owner;
        private double _x, _y;
        private string _action;
        private bool _cancelled;
        public bool IsPressed { get { return _action != null && !_cancelled; } }
        public int HeldCount { get { return _held.Count; } }
        public bool Owns(int id) { return _action != null && _owner == id; }
        public bool Owns(int id, string action) { return Owns(id) && _action == action; }

        public PlayerPointerModel(double maximumMovement)
        {
            if (!Finite(maximumMovement) || maximumMovement < 0) { throw new ArgumentOutOfRangeException(nameof(maximumMovement)); }
            _maximumMovement = maximumMovement;
        }
        public bool Down(int id, double x, double y, string action, bool primary)
        {
            if (_held.Contains(id)) { return false; }
            bool first = _held.Count == 0;
            _held.Add(id);
            if (!first) { return false; }
            _action = null; _cancelled = false;
            if (!primary || action == null || !Finite(x) || !Finite(y)) { return false; }
            _owner = id; _x = x; _y = y; _action = action;
            return true;
        }
        public void Move(int id, double x, double y, string action)
        {
            if (_action == null || id != _owner) { return; }
            double dx = x - _x, dy = y - _y;
            if (!Finite(x) || !Finite(y) || action != _action || dx * dx + dy * dy > _maximumMovement * _maximumMovement) { _cancelled = true; }
        }
        public string Up(int id, double x, double y, string action)
        {
            if (!_held.Remove(id)) { return null; }
            Move(id, x, y, action);
            string accepted = id == _owner && IsPressed ? _action : null;
            if (id == _owner) { _action = null; }
            return accepted;
        }
        public void Cancel() { _cancelled = true; }
        public void Release(int id) { _held.Remove(id); if (id == _owner) { _action = null; } }
        public void Reset() { _held.Clear(); _action = null; _cancelled = true; }
        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
    }
}
