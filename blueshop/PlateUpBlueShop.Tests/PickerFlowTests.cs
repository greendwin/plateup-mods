using PlateUpBlueShop;
using Xunit;

public class PickerFlowTests
{
    [Theory]
    // Not showing yet.
    [InlineData(false, false, false, false, MenuStep.None)]
    [InlineData(false, true, false, false, MenuStep.None)] // waiting for the entries
    [InlineData(false, true, false, true, MenuStep.Activate)]
    [InlineData(false, true, true, false, MenuStep.Free)] // the card went away before the menu showed
    [InlineData(false, true, true, true, MenuStep.Free)]
    // Showing.
    [InlineData(true, true, false, true, MenuStep.None)]
    [InlineData(true, true, true, true, MenuStep.Close)]
    [InlineData(true, false, false, false, MenuStep.Close)] // the world was destroyed and the state reset
    public void Menu_WithOwnerPresent(bool active, bool isOpen, bool closeRequested, bool hasEntries, MenuStep expected) =>
        Assert.Equal(expected, PickerFlow.Menu(active, isOpen, closeRequested, hasEntries, ownerPresent: true, hasInput: true));

    [Fact]
    public void Menu_ClosesWhenOwnerLeaves() =>
        Assert.Equal(MenuStep.Close, PickerFlow.Menu(active: true, isOpen: true, closeRequested: false, hasEntries: true, ownerPresent: false, hasInput: true));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Menu_WithoutInputNeverOpensAndFreesThePicker(bool hasEntries) =>
        Assert.Equal(MenuStep.Free, PickerFlow.Menu(active: false, isOpen: true, closeRequested: false, hasEntries, ownerPresent: false, hasInput: false));

    [Theory]
    [InlineData(false, false, true, false, CardStep.None)]
    [InlineData(false, false, false, false, CardStep.None)]
    [InlineData(true, false, true, false, CardStep.Fill)]
    [InlineData(true, false, true, true, CardStep.None)]
    [InlineData(false, true, true, false, CardStep.Apply)]
    [InlineData(true, false, false, false, CardStep.Abandon)]
    [InlineData(true, false, false, true, CardStep.Abandon)]
    [InlineData(false, true, false, false, CardStep.Abandon)] // the card went away after the pick
    public void Card(bool isOpen, bool hasPick, bool cardValid, bool hasEntries, CardStep expected) =>
        Assert.Equal(expected, PickerFlow.Card(isOpen, hasPick, cardValid, hasEntries));

    [Theory]
    [InlineData(true, true, false, PingStep.Open)]
    [InlineData(true, true, true, PingStep.Swallow)]
    [InlineData(false, true, false, PingStep.Ignore)]
    [InlineData(false, true, true, PingStep.Ignore)] // the vanilla popup still shows
    [InlineData(true, false, false, PingStep.Ignore)]
    [InlineData(true, false, true, PingStep.Ignore)]
    public void Ping(bool changeableCard, bool localPlayer, bool busy, PingStep expected) =>
        Assert.Equal(expected, PickerFlow.Ping(changeableCard, localPlayer, busy));
}
