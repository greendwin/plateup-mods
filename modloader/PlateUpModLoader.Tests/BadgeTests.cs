using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class BadgeTests
    {
        [Theory]
        [InlineData(0, false, null)]
        [InlineData(2, false, "2 new")]
        [InlineData(0, true, "restart to apply")]
        [InlineData(2, true, "2 new, restart to apply")]
        public void Pending_SaysWhatNeedsAttention(int n, bool r, string s) => Assert.Equal(s, Badge.Pending(n, r));

        [Theory]
        [InlineData(0, false, "Mod Loader")]
        [InlineData(2, false, "Mod Loader<color=#78BFFF>*</color>")]
        [InlineData(0, true, "Mod Loader<color=#FFC24D>*</color>")]
        [InlineData(2, true, "Mod Loader<color=#FFC24D>*</color>")]
        public void MenuLabel_AddsAStar(int n, bool r, string s) => Assert.Equal(s, Badge.MenuLabel(n, r));
    }
}
