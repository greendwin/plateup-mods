using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace PlateUpModLoader.Core
{
    /// <summary>Persistent loader state (state.json): cached manifest, dismissed offers, held updates.</summary>
    public sealed class LoaderState
    {
        public string ManifestEtag;
        public string ManifestJson;
        public Dictionary<string, string> Dismissed = new Dictionary<string, string>();
        public Dictionary<string, string> Held = new Dictionary<string, string>();
        public DateTime? LastCheckUtc;
        public string LastError;

        private static JsonSerializerSettings Settings() => new JsonSerializerSettings
        {
            ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false } },
            DateTimeZoneHandling = DateTimeZoneHandling.Utc,
            DateParseHandling = DateParseHandling.DateTime,
            Formatting = Formatting.Indented,
        };

        /// <summary>Fresh state for null, empty or corrupt JSON.</summary>
        public static LoaderState Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new LoaderState();
            try
            {
                var s = JsonConvert.DeserializeObject<LoaderState>(json, Settings());
                if (s == null) return new LoaderState();
                if (s.Dismissed == null) s.Dismissed = new Dictionary<string, string>();
                if (s.Held == null) s.Held = new Dictionary<string, string>();
                return s;
            }
            catch (Exception)
            {
                return new LoaderState();
            }
        }

        public string ToJson() => JsonConvert.SerializeObject(this, Settings());

        /// <summary>The cached manifest, or null when absent, corrupt or from an unsupported schema.</summary>
        public Manifest CachedManifest()
        {
            if (string.IsNullOrEmpty(ManifestJson)) return null;
            return Manifest.TryParse(ManifestJson, out var m, out _) ? m : null;
        }
    }
}
