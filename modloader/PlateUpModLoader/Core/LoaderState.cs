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

        /// <summary>False only for corrupt JSON. The state is always usable: fresh when there is nothing to read.</summary>
        public static bool TryParse(string json, out LoaderState state)
        {
            state = new LoaderState();
            if (string.IsNullOrWhiteSpace(json)) return true;
            try
            {
                var s = JsonConvert.DeserializeObject<LoaderState>(json, Settings());
                if (s == null) return true;
                if (s.Dismissed == null) s.Dismissed = new Dictionary<string, string>();
                if (s.Held == null) s.Held = new Dictionary<string, string>();
                state = s;
                return true;
            }
            catch (Exception)
            {
                return false;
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
