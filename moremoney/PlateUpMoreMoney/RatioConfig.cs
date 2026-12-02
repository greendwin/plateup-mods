using System;
using System.Globalization;

namespace PlateUpMoreMoney
{
    /// <summary>Parses PlateUpMoreMoney.cfg (pure, unit-tested).</summary>
    public static class RatioConfig
    {
        public const float DefaultRatio = 2f;
        public const string FileName = "PlateUpMoreMoney.cfg";
        public const string DefaultFileText =
            "# Earned money is multiplied by Ratio (2 = double, 1.5 = +50%, 1 = vanilla). Restart the game after editing.\n" +
            "Ratio = 2\n";

        public static bool TryParse(string text, out float ratio)
        {
            ratio = DefaultRatio;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                if (!string.Equals(line.Substring(0, eq).Trim(), "ratio", StringComparison.OrdinalIgnoreCase)) continue;

                if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    || float.IsNaN(value) || float.IsInfinity(value) || value <= 0)
                    return false;
                ratio = value;
                return true;
            }
            return false;
        }
    }
}
