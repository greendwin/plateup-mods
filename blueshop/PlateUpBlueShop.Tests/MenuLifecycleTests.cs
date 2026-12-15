using PlateUpBlueShop;
using Xunit;

public class MenuLifecycleTests
{
    [Fact]
    public void StaysOpen_WhileOwnerPresent() =>
        Assert.False(MenuLifecycle.ShouldClose(closeRequested: false, isOpen: true, ownerPresent: true));

    [Fact]
    public void Closes_WhenOwnerLeaves() =>
        Assert.True(MenuLifecycle.ShouldClose(closeRequested: false, isOpen: true, ownerPresent: false));

    [Fact]
    public void Closes_WhenRequested() =>
        Assert.True(MenuLifecycle.ShouldClose(closeRequested: true, isOpen: true, ownerPresent: true));

    [Fact]
    public void Closes_WhenNoLongerOpen() =>
        Assert.True(MenuLifecycle.ShouldClose(closeRequested: false, isOpen: false, ownerPresent: true));
}
