using PlateUpModLoader.Core;
using Xunit;

public class KeyRepeatTests
{
    private const float Frame = 0.01f;

    [Fact]
    public void Press_StepsOnce()
    {
        var r = new KeyRepeat(0.5f, 0.1f);
        Assert.Equal(1, r.Update(true, Frame));
        Assert.Equal(0, r.Update(true, Frame));
    }

    [Fact]
    public void Held_BeforeDelay_DoesNotRepeat()
    {
        var r = new KeyRepeat(0.5f, 0.1f);
        r.Update(true, Frame);
        Assert.Equal(0, r.Update(true, 0.45f));
    }

    [Fact]
    public void Held_PastDelay_RepeatsEveryInterval()
    {
        var r = new KeyRepeat(0.5f, 0.1f);
        r.Update(true, 0f);
        Assert.Equal(1, r.Update(true, 0.5f));
        Assert.Equal(0, r.Update(true, 0.05f));
        Assert.Equal(1, r.Update(true, 0.05f));
    }

    [Fact]
    public void LongFrame_MovesAtMostTwoSteps()
    {
        var r = new KeyRepeat(0.5f, 0.1f);
        r.Update(true, 0f);
        Assert.Equal(2, r.Update(true, 5f));
        Assert.Equal(0, r.Update(true, 0.05f)); // the rest of the hitch is forgotten
        Assert.Equal(1, r.Update(true, 0.06f));
    }

    [Fact]
    public void Release_ResetsDelay()
    {
        var r = new KeyRepeat(0.5f, 0.1f);
        r.Update(true, 0f);
        r.Update(true, 0.4f);
        Assert.Equal(0, r.Update(false, Frame));
        Assert.Equal(1, r.Update(true, Frame));
        Assert.Equal(0, r.Update(true, 0.4f));
    }
}
