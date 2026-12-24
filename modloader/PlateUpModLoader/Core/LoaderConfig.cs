using System;

namespace PlateUpModLoader.Core
{
    /// <summary>Optional PlateUpModLoader.cfg: "key = value" lines, '#' comments.</summary>
    public sealed class LoaderConfig
    {
        public const string FileName = "PlateUpModLoader.cfg";
        public const string DefaultManifestUrl = "https://github.com/greendwin/plateup-mods/releases/latest/download/manifest.json";

        public string ManifestUrl = DefaultManifestUrl;

        public static LoaderConfig Parse(string text)
        {
            var cfg = new LoaderConfig();
            if (string.IsNullOrEmpty(text)) return cfg;
            foreach (var raw in text.Split(new[] { '\n' }))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var eq = line.IndexOf('=');
                if (eq < 0) continue;
                var key = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim();
                if (key.Equals("ManifestUrl", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
                    cfg.ManifestUrl = value;
            }
            return cfg;
        }
    }
}
