using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class LoaderConfigTests
    {
        [Fact] public void Config_Default() => Assert.Equal(LoaderConfig.DefaultManifestUrl, LoaderConfig.Parse("").ManifestUrl);
        [Fact] public void Config_Override() => Assert.Equal("file:///C:/m.json", LoaderConfig.Parse("# x\nmanifesturl = file:///C:/m.json\n").ManifestUrl);
        [Fact] public void Config_EmptyValueKeepsDefault() => Assert.Equal(LoaderConfig.DefaultManifestUrl, LoaderConfig.Parse("ManifestUrl =").ManifestUrl);
        [Fact] public void Config_NullKeepsDefault() => Assert.Equal(LoaderConfig.DefaultManifestUrl, LoaderConfig.Parse(null).ManifestUrl);
    }
}
