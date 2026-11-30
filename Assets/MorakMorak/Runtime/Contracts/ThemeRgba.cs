namespace MorakMorak.Contracts
{
    // Display channels only. Conversion to Unity color types belongs to Presentation.
    public sealed class ThemeRgba
    {
        public byte Red { get; }
        public byte Green { get; }
        public byte Blue { get; }
        public byte Alpha { get; }

        public ThemeRgba(byte red, byte green, byte blue, byte alpha)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }
    }
}
