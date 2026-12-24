using System.Linq;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class ManifestTests
    {
        private static readonly string Sha = new string('a', 64);
        private static readonly string DllSha = new string('b', 64);

        private static string Entry(string id, string url = "https://example.com/x.zip", string sha = null, string version = "0.1.0", long size = 12345, bool minLoader = true)
        {
            sha = sha ?? Sha;
            return "{ \"id\": \"" + id.Replace("\\", "\\\\").Replace("\n", "\\n") + "\", \"name\": \"N\", \"version\": \"" + version + "\", \"description\": \"d\", \"url\": \"" + url
                + "\", \"sha256\": \"" + sha.Replace("\n", "\\n") + "\", \"size\": " + size + ", \"dllSha256\": \"" + DllSha + "\""
                + (minLoader ? ", \"minLoader\": \"0.1.0\"" : "") + " }";
        }

        private static string Wrap(params string[] entries) =>
            "{ \"schema\": 1, \"bundle\": \"2026.12.16\", \"mods\": [ " + string.Join(",", entries) + " ] }";

        [Fact]
        public void Manifest_ParsesSpecExample()
        {
            var json = "{ \"schema\": 1, \"bundle\": \"2026.12.16\", \"mods\": [ { \"id\": \"PlateUpBlueShop\", \"name\": \"PlateUp Blue Shop\", \"version\": \"0.1.0\","
                + " \"description\": \"desc\", \"url\": \"https://github.com/greendwin/plateup-mods/releases/download/bundle-2026.12.16/PlateUpBlueShop-0.1.0.zip\","
                + " \"sha256\": \"" + Sha + "\", \"size\": 12345, \"dllSha256\": \"" + DllSha + "\", \"minLoader\": \"0.1.0\" } ] }";
            Assert.True(Manifest.TryParse(json, out var m, out var err));
            Assert.Null(err);
            Assert.Equal(1, m.Schema);
            Assert.Equal("2026.12.16", m.Bundle);
            var e = Assert.Single(m.Mods);
            Assert.Equal("PlateUpBlueShop", e.Id);
            Assert.Equal("PlateUp Blue Shop", e.Name);
            Assert.Equal("0.1.0", e.Version);
            Assert.Equal("desc", e.Description);
            Assert.Equal("https://github.com/greendwin/plateup-mods/releases/download/bundle-2026.12.16/PlateUpBlueShop-0.1.0.zip", e.Url);
            Assert.Equal(Sha, e.Sha256);
            Assert.Equal(12345, e.Size);
            Assert.Equal(DllSha, e.DllSha256);
            Assert.Equal("0.1.0", e.MinLoader);
            Assert.Same(e, m.Find("PlateUpBlueShop"));
            Assert.Null(m.Find("Nope"));
        }

        [Fact]
        public void Manifest_RejectsUnsafeIds()
        {
            var json = Wrap(Entry("../x"), Entry("a\\b"), Entry(".hidden"), Entry(""), Entry("x\n"), Entry("Good_1"));
            Assert.True(Manifest.TryParse(json, out var m, out var err));
            Assert.Equal("Good_1", Assert.Single(m.Mods).Id);
            Assert.NotNull(err);
        }

        [Fact]
        public void Manifest_RejectsSchema2()
        {
            Assert.False(Manifest.TryParse("{ \"schema\": 2, \"mods\": [] }", out var m, out var err));
            Assert.NotNull(err);
        }

        [Fact]
        public void Manifest_InvalidJson()
        {
            Assert.False(Manifest.TryParse("{nope", out var m, out var err));
            Assert.Null(m);
            Assert.NotNull(err);
            Assert.False(Manifest.TryParse(null, out m, out err));
            Assert.False(Manifest.TryParse("", out m, out err));
        }

        [Fact]
        public void Manifest_DropsBadShaAndHttpUrl()
        {
            var json = Wrap(Entry("A", url: "http://example.com/a.zip"), Entry("B", sha: new string('a', 63)), Entry("C"));
            Assert.True(Manifest.TryParse(json, out var m, out var err));
            Assert.Equal(new[] { "C" }, m.Mods.Select(x => x.Id).ToArray());
            Assert.NotNull(err);
        }

        [Fact]
        public void Manifest_DropsShaWithTrailingNewline()
        {
            var json = Wrap(Entry("A", sha: Sha + "\n"), Entry("B"));
            Assert.True(Manifest.TryParse(json, out var m, out _));
            Assert.Equal("B", Assert.Single(m.Mods).Id);
        }

        [Fact]
        public void Manifest_DropsOutOfRangeSize()
        {
            var json = Wrap(Entry("A").Replace("\"size\": 12345", "\"size\": 100000000000000000000000000000"), Entry("B"));
            Assert.True(Manifest.TryParse(json, out var m, out var err));
            Assert.Equal("B", Assert.Single(m.Mods).Id);
            Assert.NotNull(err);
        }

        [Fact]
        public void Manifest_DropsBadVersionAndSize()
        {
            var json = Wrap(Entry("A", version: "1.0"), Entry("B", size: 0), Entry("C", url: "file:///C:/a.zip"));
            Assert.True(Manifest.TryParse(json, out var m, out _));
            Assert.Equal(new[] { "C" }, m.Mods.Select(x => x.Id).ToArray());
        }

        [Fact]
        public void Manifest_MissingMinLoaderIsZero()
        {
            Assert.True(Manifest.TryParse(Wrap(Entry("A", minLoader: false)), out var m, out var err));
            Assert.Null(err);
            Assert.Equal("0.0.0", m.Mods[0].MinLoader);
        }

        [Fact]
        public void Manifest_MissingModsIsEmpty()
        {
            Assert.True(Manifest.TryParse("{ \"schema\": 1 }", out var m, out var err));
            Assert.Empty(m.Mods);
            Assert.Null(err);
        }
    }
}
