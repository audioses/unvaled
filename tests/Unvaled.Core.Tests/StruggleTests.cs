using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

public class StruggleTests
{
    [Fact]
    public void SwingsBreakTheHold()
    {
        var s = new Struggle();
        for (int i = 1; i < Struggle.Swings; i++) s.Swing();
        Assert.False(s.Free);
        s.Swing();
        Assert.True(s.Free);
        s.Swing();
        Assert.Equal(Struggle.Swings, s.Landed);
    }

    [Fact]
    public void HeldTooLongThePlayerDrowns()
    {
        var s = new Struggle();
        Assert.Equal(0, s.Tick(Struggle.DrownAfter - 0.1f));
        Assert.Equal(1, s.Tick(0.1f));
        Assert.Equal(0, s.Tick(Struggle.DrownEvery - 0.1f));
        Assert.Equal(2, s.Tick(Struggle.DrownEvery + 0.1f));   // a long frame owes both
        for (int i = 0; i < Struggle.Swings; i++) s.Swing();
        Assert.Equal(0, s.Tick(60f));                           // free: no more drowning
    }

    [Fact]
    public void ItsSoundsAreInThePersistentBanks()
    {
        foreach (string e in new[] { Bosses.PullUnderEvent, Bosses.HeldHitEvent, Bosses.ResurfaceEvent })
            Assert.Contains(e, PersistentEvents);
    }
}
