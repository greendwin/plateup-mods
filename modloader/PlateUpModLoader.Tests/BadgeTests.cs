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
    }
}
