using System;
using System.Globalization;

namespace PlateUpModLoader.Core
{
    /// <summary>Strict major.minor.patch version math.</summary>
    public static class ModVersion
    {
        /// <summary>Accepts exactly major.minor.patch with non-negative integers.</summary>
        public static bool TryParse(string s, out Version v)
        {
            v = null;
            if (string.IsNullOrEmpty(s)) return false;
            var parts = s.Split(new[] { '.' });
            if (parts.Length != 3) return false;
            var n = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (parts[i].Length == 0) return false;
                foreach (var c in parts[i])
                    if (c < '0' || c > '9') return false;
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return false;
            }
            v = new Version(n[0], n[1], n[2]);
            return true;
        }

        /// <summary>Unparsable values sort lowest, equal to 0.0.0.</summary>
        public static int Compare(string a, string b) => Parse(a).CompareTo(Parse(b));

        /// <summary>Major.Minor.Build of an assembly version; missing Build counts as 0, null gives 0.0.0.</summary>
        public static string FromAssembly(Version v)
        {
            if (v == null) return "0.0.0";
            return v.Major + "." + v.Minor + "." + Math.Max(v.Build, 0);
        }

        private static Version Parse(string s) => TryParse(s, out var v) ? v : new Version(0, 0, 0);
    }
}
