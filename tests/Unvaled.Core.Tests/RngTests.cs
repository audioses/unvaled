using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class RngTests
{
    [Fact]
    public void SameSeedSameSequence()
    {
        var a = new Rng(42); var b = new Rng(42);
        for (int i = 0; i < 100; i++) Assert.Equal(a.Next(1000), b.Next(1000));
    }

    [Fact]
    public void ZeroSeedIsUsable()
    {
        var r = new Rng(0);
        Assert.Contains(Enumerable.Range(0, 50).Select(_ => r.Next(10)), v => v != 0);
    }

    [Fact]
    public void RangesHold()
    {
        var r = new Rng(7);
        for (int i = 0; i < 10_000; i++)
        {
            int n = r.Next(5); Assert.InRange(n, 0, 4);
            float f = r.NextFloat(); Assert.True(f >= 0f && f < 1f);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => r.Next(0));
    }

    [Fact]
    public void ShuffleIsAPermutation()
    {
        var xs = Enumerable.Range(0, 20).ToList();
        new Rng(3).Shuffle(xs);
        Assert.Equal(Enumerable.Range(0, 20), xs.OrderBy(x => x));
    }
}
