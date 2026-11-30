using System;

namespace MorakMorak.Contracts
{
    public static class PresentationRelativePath
    {
        public static bool IsValid(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 240)
            {
                return false;
            }

            foreach (string part in text.Split('/'))
            {
                if (part == "" || part == "." || part == ".." || part.EndsWith(".", StringComparison.Ordinal))
                {
                    return false;
                }

                foreach (char value in part)
                {
                    if (!(value >= 'a' && value <= 'z' || value >= 'A' && value <= 'Z' || value >= '0' && value <= '9' || value == '-' || value == '_' || value == '.'))
                    {
                        return false;
                    }
                }

                string stem = part.Split('.')[0].ToUpperInvariant();
                if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" || stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] >= '1' && stem[3] <= '9')
                {
                    return false;
                }
            }

            return true;
        }
    }
}
