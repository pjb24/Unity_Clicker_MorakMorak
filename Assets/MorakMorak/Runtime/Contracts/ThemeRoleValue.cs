using System;

namespace MorakMorak.Contracts
{
    public sealed class ThemeRoleValue
    {
        public string Key { get; }
        public ThemeRoleKind Kind { get; }
        public string Value { get; }
        public ThemeRgba Color { get; }

        public ThemeRoleValue(string key, ThemeRoleKind kind, string value, ThemeRgba color = null)
        {
            if (key == null || value == null)
            {
                throw new ArgumentNullException("theme role input");
            }

            Key = key;
            Kind = kind;
            Value = value;
            Color = color;
        }
    }
}
