using System;
using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class ModVersionTests
    {
        [Theory]
        [InlineData("0.1.0", "0.1.1", -1)]
        [InlineData("0.10.0", "0.9.9", 1)]
        [InlineData("1.0.0", "1.0.0", 0)]
        [InlineData("garbage", "0.0.1", -1)]
        [InlineData("garbage", "0.0.0", 0)]
        public void Compare(string a, string b, int sign) => Assert.Equal(sign, Math.Sign(ModVersion.Compare(a, b)));

        [Fact]
        public void TryParse_RejectsTwoAndFourParts()
        {
            Assert.False(ModVersion.TryParse("1.0", out _));
            Assert.False(ModVersion.TryParse("1.0.0.0", out _));
        }

        [Fact] public void FromAssembly_DropsRevision() => Assert.Equal("0.1.0", ModVersion.FromAssembly(new Version(0, 1, 0, 0)));
        [Fact] public void FromAssembly_Null() => Assert.Equal("0.0.0", ModVersion.FromAssembly(null));
    }
}
