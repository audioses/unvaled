using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class RollCallBudgetTests
{
    private static void Bark(RollCallBudget b, float seconds)
    {
        b.Tick(seconds);
        b.Barked(seconds);
    }

    [Fact]
    public void ShortRollCallKeepsEverything()
    {
        var b = new RollCallBudget();
        Bark(b, 0.8f);
        b.Tick(RollCallBudget.Gap);
        // An elite with a two-sound signature, then a champion owed its bark and its second one.
        Assert.True(b.Allows(2, 1 + 1));
        Assert.True(b.Allows(1, 0));
    }

    [Fact]
    public void EliteSignaturesGoBeforeTheChampionsSecondBark()
    {
        var b = new RollCallBudget();
        for (int i = 0; i < 2; i++)
        {
            Bark(b, 1.5f);
            b.Tick(RollCallBudget.Gap);
        }
        // 4 s gone, two barks owed (the champion's first, plus its second): a two-sound signature no longer fits...
        Assert.False(b.Allows(2, 1 + 1));
        // ...but the champion's second bark does once its first is in.
        Bark(b, 1.5f);
        Assert.True(b.Allows(1, 0));
    }

    [Fact]
    public void LearnsBarkLengthAndStopsAtEightSeconds()
    {
        var b = new RollCallBudget();
        Assert.Equal(RollCallBudget.DefaultBark, b.AverageBark);
        Bark(b, 2f);
        Bark(b, 3f);
        Assert.Equal(2.5f, b.AverageBark);
        Assert.False(b.Exhausted);
        b.Tick(RollCallBudget.Seconds - b.Elapsed);
        Assert.True(b.Exhausted);
        Assert.False(b.Allows(1, 0));
    }
}
