using System.Linq;
using PlateUpBlueShop;
using Xunit;

public class BlueprintRulesTests
{
    static PoolOption O(int id, int tags = 0x20, bool removed = false, bool upgrade = false, bool staple = false) =>
        new PoolOption { Appliance = id, Tags = tags, IsRemoved = removed, SellAsUpgrade = upgrade, IsStaple = staple };

    [Fact]
    public void Allowed_DropsRemovedUpgradesAndNonDefaultTags() =>
        Assert.Equal(new[] { 1 }, BlueprintRules.AllowedAppliances(new[] {
            O(1), O(2, removed: true), O(3, upgrade: true), O(4, tags: 0x2), O(5, tags: 0x2000) }));

    [Fact]
    public void Allowed_KeepsStapleWithoutDefaultTag() =>
        Assert.Equal(new[] { 6 }, BlueprintRules.AllowedAppliances(new[] { O(6, tags: 0, staple: true) }));

    [Fact]
    public void Allowed_Deduplicates() =>
        Assert.Equal(new[] { 1 }, BlueprintRules.AllowedAppliances(new[] { O(1), O(1, staple: true) }));

    [Fact]
    public void Allowed_Empty() => Assert.Empty(BlueprintRules.AllowedAppliances(new PoolOption[0]));

    [Fact]
    public void Price_KeepsCardRatio() => Assert.Equal(60, BlueprintRules.NewPrice(30, 40, 80, 1f));

    [Fact]
    public void Price_RoundsUp() => Assert.Equal(34, BlueprintRules.NewPrice(25, 30, 40, 1f));

    [Fact]
    public void Price_ZeroBaseUsesDiscount() => Assert.Equal(75, BlueprintRules.NewPrice(10, 0, 100, 0.75f));

    [Fact]
    public void Price_SameApplianceUnchanged() => Assert.Equal(25, BlueprintRules.NewPrice(25, 40, 40, 1f));

    [Fact]
    public void Changeable_PaidNormalCard() => Assert.True(BlueprintRules.IsChangeable(40, 0x20));

    [Fact]
    public void NotChangeable_Free() => Assert.False(BlueprintRules.IsChangeable(0, 0x20));

    [Fact]
    public void NotChangeable_Decor() => Assert.False(BlueprintRules.IsChangeable(40, 0x2));

    [Fact]
    public void NotChangeable_SpecialEvent() => Assert.False(BlueprintRules.IsChangeable(40, 0x2000 | 0x20));

    [Fact]
    public void Entries_SortedByNameWithRatioPrices()
    {
        var e = BlueprintRules.BuildEntries(new[] { (2, "sink", 30), (1, "Hob", 40) }, cardPrice: 20, currentBase: 40, discountMultiplier: 1f);
        Assert.Equal(new[] { "Hob", "sink" }, e.Select(x => x.Name));
        Assert.Equal(new[] { 20, 15 }, e.Select(x => x.Price));
    }
}
