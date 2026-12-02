using System.Linq;
using PlateUpKeepGarage;
using Xunit;

public class CrateReturnTests
{
    static SeenCrate C(int index, int id) =>
        new SeenCrate { EntityIndex = index, EntityVersion = 1, UpgradeId = id };

    [Fact]
    public void RunStarting_DeletedCrates_ReturnsThem()
    {
        var seen = new[] { C(1, 100), C(2, 200) };
        var r = CrateReturn.ToReturn(seen, _ => false, true);
        Assert.Equal(new[] { 100, 200 }, r.Select(c => c.UpgradeId));
    }

    [Fact]
    public void RunStarting_AllStillExist_ReturnsNone()
    {
        Assert.Empty(CrateReturn.ToReturn(new[] { C(1, 100) }, _ => true, true));
    }

    [Fact]
    public void NotStarting_DeletedCrate_ReturnsNone()
    {
        Assert.Empty(CrateReturn.ToReturn(new[] { C(1, 100) }, _ => false, false));
    }

    [Fact]
    public void RunStarting_OnlyDeletedOnes()
    {
        var r = CrateReturn.ToReturn(new[] { C(1, 100), C(2, 200) }, c => c.EntityIndex == 2, true);
        Assert.Equal(100, Assert.Single(r).UpgradeId);
    }

    [Fact]
    public void TwoDeletedSameId_ReturnsBoth()
    {
        Assert.Equal(2, CrateReturn.ToReturn(new[] { C(1, 100), C(2, 100) }, _ => false, true).Count);
    }

    [Fact]
    public void KeepsIsFromLevel()
    {
        var c = C(1, 100);
        c.IsFromLevel = true;
        Assert.True(Assert.Single(CrateReturn.ToReturn(new[] { c }, _ => false, true)).IsFromLevel);
    }

    [Fact]
    public void SecondCallWithClearedSnapshot_ReturnsNone()
    {
        Assert.Empty(CrateReturn.ToReturn(new SeenCrate[0], _ => false, true));
    }
}
