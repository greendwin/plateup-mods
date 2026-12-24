using System;
using System.Globalization;
using System.IO;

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

        /// <summary>
        /// Folder of the mod DLL, or <paramref name="fallbackDir"/> when the location is empty.
        /// KitchenMods loads mods from bytes, so Assembly.Location is "" and Mono's
        /// Path.GetDirectoryName("") throws; it is only called on a non-empty location.
        /// </summary>
        public static string ResolveDirectory(string assemblyLocation, string fallbackDir)
        {
            if (string.IsNullOrEmpty(assemblyLocation)) return fallbackDir;
            string dir = Path.GetDirectoryName(assemblyLocation);
            return string.IsNullOrEmpty(dir) ? fallbackDir : dir;
        }

        public static bool TryParse(string text, out float ratio)
        {
            ratio = DefaultRatio;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string raw in text.Split(new[] { '\n' })) // the game has no Split(char)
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
