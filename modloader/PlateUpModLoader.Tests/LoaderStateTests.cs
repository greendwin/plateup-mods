using System;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class LoaderStateTests
    {
        [Fact]
        public void State_RoundTrips()
        {
            var s = new LoaderState
            {
                ManifestEtag = "\"abc\"",
                ManifestJson = "{\"schema\":1}",
                LastCheckUtc = new DateTime(2026, 12, 16, 10, 30, 0, DateTimeKind.Utc),
                LastError = "boom",
            };
            s.Dismissed["A"] = "0.1.0";
            s.Held["B"] = "0.2.0";
            var json = s.ToJson();
            Assert.Contains("\"manifestEtag\"", json);
            Assert.Contains("\"manifestJson\"", json);
            Assert.Contains("\"dismissed\"", json);
            Assert.Contains("\"held\"", json);
            Assert.Contains("\"lastCheckUtc\"", json);
            Assert.Contains("\"lastError\"", json);
            Assert.True(LoaderState.TryParse(json, out var r));
            Assert.Equal(s.ManifestEtag, r.ManifestEtag);
            Assert.Equal(s.ManifestJson, r.ManifestJson);
            Assert.Equal("0.1.0", r.Dismissed["A"]);
            Assert.Equal("0.2.0", r.Held["B"]);
            Assert.Equal(s.LastCheckUtc, r.LastCheckUtc);
            Assert.Equal(DateTimeKind.Utc, r.LastCheckUtc.Value.Kind);
            Assert.Equal("boom", r.LastError);
        }

        [Theory]
        [InlineData("{", false)]
        [InlineData("[]", false)]
        [InlineData("", true)]
        [InlineData(null, true)]
        [InlineData("null", true)]
        public void State_NothingUsableIsFresh_AndOnlyCorruptJsonFails(string json, bool ok)
        {
            Assert.Equal(ok, LoaderState.TryParse(json, out var s));
            Assert.Null(s.ManifestEtag);
            Assert.Empty(s.Dismissed);
            Assert.Empty(s.Held);
        }

        [Fact]
        public void State_CorruptManifestJsonIsIgnored()
        {
            var s = new LoaderState { ManifestJson = "nope" };
            Assert.Null(s.CachedManifest());
            s.ManifestJson = null;
            Assert.Null(s.CachedManifest());
        }

        [Fact]
        public void State_CachedManifestParses()
        {
            var s = new LoaderState { ManifestJson = "{ \"schema\": 1, \"bundle\": \"b\", \"mods\": [] }" };
            Assert.Equal("b", s.CachedManifest().Bundle);
        }
    }
}
