using PlateUpMoreMoney;
using Xunit;

public class EarningsTests
{
    [Fact]
    public void Double_AddsDelta() { float r = 0; Assert.Equal(18, Earnings.Bonus(18, 2f, ref r)); }

    [Fact]
    public void Decrease_NoBonus()
    {
        float r = 0;
        Assert.Equal(0, Earnings.Bonus(-30, 2f, ref r));
        Assert.Equal(0, Earnings.Bonus(0, 2f, ref r));
    }

    [Fact]
    public void RatioOne_NoBonus() { float r = 0; Assert.Equal(0, Earnings.Bonus(25, 1f, ref r)); }

    [Fact]
    public void OnePointFive_CarriesRemainder()
    {
        float r = 0; int total = 0;
        for (int i = 0; i < 10; i++) total += Earnings.Bonus(3, 1.5f, ref r); // 10 × 1.5
        Assert.Equal(15, total);
    }

    [Fact]
    public void Half_NeverBelowPrevious()
    {
        float r = 0; int b = Earnings.Bonus(5, 0.5f, ref r);
        Assert.InRange(b, -5, 0);
        Assert.InRange(5 + b, 0, 5);
    }

    [Fact]
    public void Ten_ScalesLarge() { float r = 0; Assert.Equal(900, Earnings.Bonus(100, 10f, ref r)); }
}
