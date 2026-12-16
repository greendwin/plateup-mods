using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class BadgeTests
    {
        [Theory]
        [InlineData(0, false, "Mods")]
        [InlineData(2, false, "Mods (2 new)")]
        [InlineData(0, true, "Mods (restart to apply)")]
        [InlineData(2, true, "Mods (2 new, restart to apply)")]
        public void Badge_Labels(int n, bool r, string s) => Assert.Equal(s, Badge.Label(n, r));
    }
}
