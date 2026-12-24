using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace PlateUpModLoader.Core
{
    public sealed class ManifestEntry
    {
        public string Id, Name, Version, Description, Url, Sha256, DllSha256, MinLoader;
        public long Size;
    }

    public sealed class Manifest
    {
        public const int SupportedSchema = 1;

        private static readonly Regex IdPattern = new Regex(@"\A[A-Za-z0-9_]+\z", RegexOptions.CultureInvariant);
        private static readonly Regex ShaPattern = new Regex(@"\A[0-9A-Fa-f]{64}\z", RegexOptions.CultureInvariant);

        public int Schema;
        public string Bundle;
        public List<ManifestEntry> Mods = new List<ManifestEntry>();

        public ManifestEntry Find(string id)
        {
            foreach (var m in Mods)
                if (m.Id == id) return m;
            return null;
        }

        /// <summary>Never throws. False for invalid JSON or unsupported schema; bad entries are dropped (reasons in error).</summary>
        public static bool TryParse(string json, out Manifest manifest, out string error)
        {
            manifest = null;
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(json)) { error = "manifest is empty"; return false; }
                var root = JToken.Parse(json) as JObject;
                if (root == null) { error = "manifest is not a JSON object"; return false; }

                var schema = Int(root["schema"]);
                if (schema != SupportedSchema) { error = "unsupported manifest schema " + (root["schema"]?.ToString() ?? "(missing)"); return false; }

                var result = new Manifest { Schema = schema, Bundle = Str(root["bundle"]) };
                var problems = new List<string>();
                if (root["mods"] is JArray arr)
                {
                    foreach (var token in arr)
                    {
                        var entry = ParseEntry(token as JObject, out var reason);
                        if (entry != null) result.Mods.Add(entry);
                        else problems.Add(reason);
                    }
                }
                manifest = result;
                if (problems.Count > 0) error = string.Join("; ", problems);
                return true;
            }
            catch (Exception ex)
            {
                manifest = null;
                error = "manifest parse failed: " + ex.Message;
                return false;
            }
        }

        private static ManifestEntry ParseEntry(JObject o, out string reason)
        {
            reason = null;
            if (o == null) { reason = "entry is not an object"; return null; }
            var e = new ManifestEntry
            {
                Id = Str(o["id"]),
                Name = Str(o["name"]),
                Version = Str(o["version"]),
                Description = Str(o["description"]),
                Url = Str(o["url"]),
                Sha256 = Str(o["sha256"]),
                DllSha256 = Str(o["dllSha256"]),
                MinLoader = Str(o["minLoader"]),
                Size = Long(o["size"]),
            };
            var label = e.Id ?? "(no id)";
            if (e.Id == null || !IdPattern.IsMatch(e.Id)) { reason = "'" + label + "': invalid id"; return null; }
            if (!ModVersion.TryParse(e.Version, out _)) { reason = "'" + label + "': invalid version"; return null; }
            if (e.Url == null || !(e.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || e.Url.StartsWith("file://", StringComparison.OrdinalIgnoreCase)))
            { reason = "'" + label + "': url must be https:// or file://"; return null; }
            if (e.Sha256 == null || !ShaPattern.IsMatch(e.Sha256)) { reason = "'" + label + "': invalid sha256"; return null; }
            if (e.Size <= 0) { reason = "'" + label + "': invalid size"; return null; }
            if (string.IsNullOrEmpty(e.MinLoader)) e.MinLoader = "0.0.0";
            return e;
        }

        private static string Str(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;
        // Out-of-range integers (parsed as BigInteger) count as 0, i.e. invalid.
        private static int Int(JToken t) => Long(t) is var n && n >= int.MinValue && n <= int.MaxValue ? (int)n : 0;
        private static long Long(JToken t) => t is JValue v && v.Type == JTokenType.Integer && v.Value is long l ? l : 0;
    }
}
