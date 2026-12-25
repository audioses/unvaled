using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class DeathTipsTests
{
    [Theory]
    [InlineData(false, true, false, 1f, Cue.TipPatterns)]
    [InlineData(true, false, false, 1f, Cue.TipAvoid)]
    [InlineData(false, false, true, 1f, Cue.TipMoveQuick)]
    [InlineData(false, false, false, 16f, Cue.TipShield)]
    [InlineData(false, false, false, float.PositiveInfinity, Cue.TipShield)]
    [InlineData(false, false, false, 15f, Cue.TipCareful)]
    [InlineData(false, false, false, 3f, Cue.TipCareful)]
    [InlineData(false, true, true, 30f, Cue.TipPatterns)]   // the table's first matching row wins
    public void Classify(bool projectile, bool countering, bool charging, float sinceBlock, Cue expected)
    {
        var c = new DeathContext { Projectile = projectile, AttackerCountering = countering, AttackerCharging = charging, SecondsSinceLastBlock = sinceBlock };
        Assert.Equal(expected, DeathTips.Classify(c));
    }
}
