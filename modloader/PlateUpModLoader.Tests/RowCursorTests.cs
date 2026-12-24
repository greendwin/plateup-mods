using PlateUpModLoader.Core;
using Xunit;

namespace PlateUpModLoader.Tests
{
    public class RowCursorTests
    {
        [Theory]
        [InlineData(3, 2, 1)]
        [InlineData(0, 0, 0)]
        [InlineData(-1, 2, 0)]
        [InlineData(1, 3, 1)]
        public void ClampAction_StaysOnACommand(int action, int count, int expected) =>
            Assert.Equal(expected, RowCursor.ClampAction(action, count));
    }
}
