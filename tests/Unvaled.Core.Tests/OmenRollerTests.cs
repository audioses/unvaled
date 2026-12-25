using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class OmenRollerTests
{
    [Fact]
    public void NeverTheSameOmenTwiceInARow()
    {
        var rng = new Rng(5);
        string? last = null;
        for (int i = 0; i < 2000; i++)
        {
            var o = OmenRoller.Roll(Arenas.Yard, AllRoles, last, true, rng)!;
            Assert.NotEqual(last, o.Id);
            last = o.Id;
        }
    }

    [Fact]
    public void VolleyOnlyInRangedArenasWithARangedTemplate()
    {
        var rng = new Rng(6);
        foreach (var arena in Arenas.All)
        for (int i = 0; i < 500; i++)
        {
            Assert.NotEqual("volley", OmenRoller.Roll(arena, Roles(EnemyRole.Basic), null, true, rng)!.Id);
            if (!arena.HasRanged) Assert.NotEqual("volley", OmenRoller.Roll(arena, AllRoles, null, true, rng)!.Id);
        }
        var seen = Enumerable.Range(0, 500).Select(_ => OmenRoller.Roll(Arenas.Yard, AllRoles, null, true, rng)!.Id).ToList();
        Assert.Contains("volley", seen);
    }

    [Fact]
    public void KindledOnlyWithMagic()
    {
        var rng = new Rng(7);
        for (int i = 0; i < 1000; i++) Assert.NotEqual("kindled", OmenRoller.Roll(Arenas.Pit, AllRoles, null, false, rng)!.Id);
        var seen = Enumerable.Range(0, 500).Select(_ => OmenRoller.Roll(Arenas.Pit, AllRoles, null, true, rng)!.Id).ToList();
        Assert.Contains("kindled", seen);
    }

    [Fact]
    public void DenyListIsHonoured()
    {
        var arena = new ArenaDef { Id = "x", Scene = "x", OmenDeny = new[] { "surrounded", "braggarts", "iron" } };
        Assert.Null(OmenRoller.Roll(arena, AllRoles, null, false, new Rng(1)));
    }
}
