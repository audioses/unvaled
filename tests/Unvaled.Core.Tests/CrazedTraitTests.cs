using Unvaled.Core;
using Xunit;

public class CrazedTraitTests
{
    [Fact]
    public void CrazedIsFasterAndRestlessButKeepsTheFairnessFloors()
    {
        var authored = new EnemyTuning { CooldownMin = 2f, CooldownMax = 4f, ComboChance = 0.1f };
        var t = authored.Clone();
        Traits.Crazed.Apply(t);
        EnemyTuning r = Fairness.Clamp(authored, t);

        Assert.Equal(Fairness.MaxSpeedMul, r.SpeedMul);
        Assert.Equal(0.5f, r.ComboChance);
        Assert.Equal(Fairness.MinCooldown, r.CooldownMin);   // 1.0 asked, the floor wins
        Assert.Equal(2f, r.CooldownMax);
        Assert.Same(Traits.Crazed, Traits.ById("crazed"));

        // At Pressure it comes back sooner: the 1.0 s it asks for (CoordinatedWait still spaces it a telegraph from anyone's attack).
        r = Fairness.Clamp(authored, t, PressureLevel.Pressure);
        Assert.Equal(Fairness.PressureMinCooldown, r.CooldownMin);
        Assert.Equal(2f, r.CooldownMax);
        var quick = new EnemyTuning { CooldownMin = 1f, CooldownMax = 1.2f };
        var q = quick.Clone();
        Traits.Crazed.Apply(q);
        Assert.Equal(Fairness.PressureMinCooldown, Fairness.Clamp(quick, q, PressureLevel.Pressure).CooldownMin);   // never below 1.0
    }

    [Theory]
    [InlineData(3f, 1.5f)]
    [InlineData(0.5f, 1f)]
    public void SpeedIsClampedBetweenAuthoredAndTheCap(float asked, float expected)
    {
        var authored = new EnemyTuning();
        var t = authored.Clone();
        t.SpeedMul = asked;
        Assert.Equal(expected, Fairness.Clamp(authored, t).SpeedMul);
    }

    [Fact]
    public void CrazedComesMoreOftenAtHigherTiers()
    {
        var ids = Traits.All.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        // Tier 1: every trait weighs 1, the same pick as Rng.Pick, so Tier 1 seeds repeat.
        for (ulong seed = 1; seed <= 50; seed++)
            Assert.Equal(new Rng(seed).Pick(ids), Traits.PickElite(ids, 1, new Rng(seed)));
        int Crazed(int tier)
        {
            var rng = new Rng(9);
            return Enumerable.Range(0, 7000).Count(_ => Traits.PickElite(ids, tier, rng) == Traits.Crazed.Id);
        }
        int t1 = Crazed(1), t3 = Crazed(3), t5 = Crazed(5), t9 = Crazed(9);
        Assert.InRange(t1, 800, 1200);          // 1 in 7
        Assert.True(t3 > 2 * t1);               // 3 in 9
        Assert.InRange(t5, 2400, 3200);         // capped: 4 in 10
        Assert.InRange(t9, 2400, 3200);
        Assert.Equal("duelist", Traits.PickElite(new[] { "duelist" }, 5, new Rng(1)));   // without Crazed, nothing changes
    }
}
