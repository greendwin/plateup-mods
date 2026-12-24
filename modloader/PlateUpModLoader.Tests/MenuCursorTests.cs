using PlateUpModLoader.Core;
using Xunit;

public class MenuCursorTests
{
    [Fact]
    public void Move_WrapsBothWays()
    {
        Assert.Equal(0, MenuCursor.Move(4, 1, 5));
        Assert.Equal(4, MenuCursor.Move(0, -1, 5));
    }

    [Fact]
    public void Move_EmptyList() => Assert.Equal(0, MenuCursor.Move(0, 1, 0));

    [Fact]
    public void Scroll_FollowsDown() => Assert.Equal(3, MenuCursor.ScrollTop(12, 0, 10));

    [Fact]
    public void Scroll_FollowsUp() => Assert.Equal(2, MenuCursor.ScrollTop(2, 5, 10));

    [Fact]
    public void Scroll_StaysWhenVisible() => Assert.Equal(5, MenuCursor.ScrollTop(7, 5, 10));
}

public class MenuCursorClampTests
{
    [Fact]
    public void Clamp_StopsAtBothEnds()
    {
        Assert.Equal(4, MenuCursor.Clamp(3, 3, 5));
        Assert.Equal(0, MenuCursor.Clamp(1, -3, 5));
    }

    [Fact]
    public void Clamp_EmptyList() => Assert.Equal(0, MenuCursor.Clamp(0, 1, 0));
}
