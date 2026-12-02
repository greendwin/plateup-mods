using PlateUpMoreMoney;
using Xunit;

public class RatioConfigTests
{
    [Theory]
    [InlineData("Ratio = 3", 3f)]
    [InlineData("# comment\n\n  ratio=1.5  ", 1.5f)]
    [InlineData("RATIO = 2.25\r\n", 2.25f)]
    public void Valid_Parses(string text, float expected)
    {
        Assert.True(RatioConfig.TryParse(text, out float ratio));
        Assert.Equal(expected, ratio);
    }

    [Theory]
    [InlineData("Ratio = 1,5")] // invariant culture only
    [InlineData("Ratio = 0")]
    [InlineData("Ratio = -1")]
    [InlineData("Ratio = NaN")]
    [InlineData("Ratio = Infinity")]
    [InlineData("Ratio = abc")]
    [InlineData("")]
    public void Invalid_FallsBackToDefault(string text)
    {
        Assert.False(RatioConfig.TryParse(text, out float ratio));
        Assert.Equal(2f, ratio);
    }

    [Fact]
    public void DefaultFileText_ParsesToDefault()
    {
        Assert.True(RatioConfig.TryParse(RatioConfig.DefaultFileText, out float ratio));
        Assert.Equal(2f, ratio);
    }
}

public class RatioConfigDirectoryTests
{
    // KitchenMods loads mods from bytes, so Assembly.Location is "" and Mono's
    // Path.GetDirectoryName("") throws: the fallback must be chosen without calling it.
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void EmptyLocation_UsesFallback(string location)
        => Assert.Equal("fallback", RatioConfig.ResolveDirectory(location, "fallback"));

    [Fact]
    public void RealLocation_UsesItsDirectory()
        => Assert.Equal(System.IO.Path.Combine("mods", "x"),
            RatioConfig.ResolveDirectory(System.IO.Path.Combine("mods", "x", "PlateUpMoreMoney.dll"), "fallback"));
}
