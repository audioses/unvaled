using System;
using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class WaveRecipeTests
{
    private static IEnumerable<(ArenaDef arena, RunAddress at)> Grid()
    {
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 2, 3, 4, 5, 10, 30 })
        for (int r = 1; r <= 5; r++)
        for (int w = 1; w <= 4; w++)
            yield return (arena, At(t, r, w));
    }

    private static WavePlan Plan(ArenaDef a, RunAddress at, ulong seed, ISet<EnemyRole>? roles = null, string? lastOmen = null, bool magic = true)
        => WaveRecipe.Plan(a, at, roles ?? AllRoles, AllTraits, lastOmen, magic, new Rng(seed));

    private static string Describe(WavePlan p) => string.Join(",", p.Opening.Concat(p.Queue)
        .Select(o => $"{o.Role}/{o.TraitId}/{o.HpMul:F3}/{o.DamageBonus}/{o.Champion}")) + $"|{p.AliveCap}|{p.OmenId}|{p.Opening.Length}";

    [Fact]
    public void DeterministicPerSeed()
    {
        foreach (var (a, at) in Grid())
            Assert.Equal(Describe(Plan(a, at, 99)), Describe(Plan(a, at, 99)));
    }

    [Fact]
    public void TotalsCappedAtTenAndRangedAtTwo()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        foreach (var (a, at) in Grid())
        {
            var p = Plan(a, at, seed);
            Assert.InRange(p.Total, 1, WaveRecipe.MaxTotal);
            Assert.True(p.Opening.Concat(p.Queue).Count(o => o.Role == EnemyRole.Ranged) <= WaveRecipe.MaxRanged);
            Assert.InRange(p.AliveCap, 1, Escalation.HardMaxAlive);
            Assert.True(p.Opening.Length <= p.AliveCap);
        }
    }

    [Fact]
    public void ChampionOnlyOnTheLastWaveAndLastInTheRollCall()
    {
        foreach (var (a, at) in Grid())
        {
            var p = Plan(a, at, 5);
            var all = p.Opening.Concat(p.Queue).ToList();
            if (at.IsChampionWave)
            {
                Assert.Single(all, o => o.Champion);
                Assert.True(p.Opening[^1].Champion);
            }
            else Assert.DoesNotContain(all, o => o.Champion);
        }
    }

    [Theory]
    [InlineData(1, 1, 1, 2)]
    [InlineData(3, 1, 1, 4)]
    [InlineData(1, 1, 2, 3)]
    [InlineData(1, 5, 2, 5)]
    [InlineData(2, 3, 2, 5)]
    [InlineData(1, 1, 3, 4)]
    [InlineData(20, 5, 1, 10)]
    public void TotalsFollowTheDesignTable(int t, int r, int w, int expected)
    {
        // Training Grounds has no ranged role and wave 3 of T1R1 has no omen, so the formula is bare.
        Assert.Equal(expected, Plan(Arenas.Training, At(t, r, w), 1).Total);
    }

    [Fact]
    public void OmenAddsItsEnemies()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var p = Plan(Arenas.Yard, At(1, 3, 3), seed);
            var omen = Omens.ById(p.OmenId!);
            Assert.NotNull(omen);
            Assert.Equal(4 + 1 + omen!.ExtraEnemies + omen.ExtraRanged, p.Total);
        }
    }

    [Fact]
    public void NoOmenOnTheFirstRoundOfTheRunOrOutsideWaveThree()
    {
        foreach (var (a, at) in Grid())
        {
            var p = Plan(a, at, 11);
            if (at.Wave != 3 || (at.Tier == 1 && at.Round == 1)) Assert.Null(p.OmenId);
            else Assert.NotNull(p.OmenId);
        }
    }

    [Fact]
    public void OnlyAvailableRolesAreRequested()
    {
        var sets = new[]
        {
            Roles(EnemyRole.Basic),
            Roles(EnemyRole.Veteran, EnemyRole.Champion),
            Roles(EnemyRole.Basic, EnemyRole.Ranged),
            Roles(EnemyRole.Veteran),
        };
        foreach (var roles in sets)
        foreach (var (a, at) in Grid())
        {
            var p = Plan(a, at, 3, roles);
            Assert.All(p.Opening.Concat(p.Queue), o => Assert.Contains(o.Role, roles));
        }
    }

    [Fact]
    public void EmptyRolesIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Plan(Arenas.Training, At(1, 1, 1), 1, Roles()));
    }

    [Fact]
    public void ElitesCarryAValidTraitAndTheEliteHpBonus()
    {
        var only = new HashSet<string> { "braggart" };
        var at = At(3, 2, 3);
        var p = WaveRecipe.Plan(Arenas.Training, at, AllRoles, only, null, false, new Rng(8));
        var elites = p.Opening.Concat(p.Queue).Where(o => o.TraitId != null).ToList();
        Assert.Equal(2, elites.Count);
        Assert.All(elites, e => Assert.Equal("braggart", e.TraitId));
        Assert.All(elites, e => Assert.Equal(Escalation.EnemyHpMul(at) * Traits.EliteHpMul, e.HpMul, 4));

        var none = WaveRecipe.Plan(Arenas.Training, at, AllRoles, new HashSet<string>(), null, false, new Rng(8));
        Assert.DoesNotContain(none.Opening.Concat(none.Queue), o => o.TraitId != null);
    }

    [Fact]
    public void ChampionScalingAndEscorts()
    {
        var p = Plan(Arenas.Wolves, At(5, 2, 4), 1, Roles(EnemyRole.Basic));
        var champ = p.Opening[^1];
        Assert.Equal(EnemyRole.Basic, champ.Role);              // the Alpha is a wolf
        Assert.Equal("ironhide", champ.TraitId);
        Assert.Equal(4f * 1.4f, champ.HpMul, 4);
        Assert.Equal(2, champ.DamageBonus);
        Assert.Equal(3, p.Total - 1);                           // min(1 + ⌊4/2⌋, 3) escorts
        Assert.Equal(Math.Min(p.AliveCap, p.Total), p.Opening.Length);   // escorts up to the cap

        var noTrait = WaveRecipe.Plan(Arenas.Wolves, At(1, 2, 4), Roles(EnemyRole.Basic), new HashSet<string>(), null, false, new Rng(1));
        Assert.Null(noTrait.Opening[^1].TraitId);               // probe dropped the trait: authored kit
        Assert.Equal(0, champ.HitResist);                       // the Alpha's resist comes from Ironhide
    }

    [Fact]
    public void TheCaptainShrugsOffOneHitFromTierTwo()
    {
        var first = WaveRecipe.Plan(Arenas.Training, At(1, 1, 4), AllRoles, AllTraits, null, false, new Rng(1));
        Assert.Equal(0, first.Opening[^1].HitResist);           // Tier 1: fought with starter gear
        Assert.Equal(0, RunRules.PhaseTwoHitResist(At(1, 1, 4)));

        var p = WaveRecipe.Plan(Arenas.Training, At(2, 1, 4), AllRoles, AllTraits, null, false, new Rng(1));
        Assert.Equal(1, p.Opening[^1].HitResist);
        Assert.Equal(1, RunRules.PhaseTwoHitResist(At(2, 1, 4)));
        Assert.All(p.Opening.Take(p.Opening.Length - 1).Concat(p.Queue), o => Assert.Equal(0, o.HitResist));
    }

    [Theory]
    [InlineData(1, 1.00f, 1.38f, 1.0f, 0)]
    [InlineData(2, 1.15f, 1.53f, 1.1f, 0)]
    [InlineData(3, 1.30f, 1.68f, 1.2f, 1)]
    [InlineData(4, 1.45f, 1.83f, 1.3f, 1)]
    [InlineData(5, 1.60f, 1.98f, 1.4f, 2)]
    [InlineData(10, 2.35f, 2.73f, 1.9f, 4)]
    public void EscalationMatchesTheDesignTable(int t, float first, float last, float champion, int damage)
    {
        Assert.Equal(first, Escalation.EnemyHpMul(At(t, 1, 1)), 4);
        Assert.Equal(last, Escalation.EnemyHpMul(At(t, 5, 4)), 4);
        Assert.Equal(champion, Escalation.ChampionHpMul(t), 4);
        Assert.Equal(damage, Escalation.DamageBonus(t));
    }

    [Fact]
    public void ChampionHpMulCapsAtTwo() => Assert.Equal(2f, Escalation.ChampionHpMul(40), 4);

    [Theory]
    [InlineData(1, 1, false, 2)]
    [InlineData(2, 1, false, 3)]
    [InlineData(3, 2, false, 4)]
    [InlineData(4, 1, true, 3)]
    [InlineData(1, 3, false, 3)]
    [InlineData(2, 3, false, 4)]
    [InlineData(4, 9, true, 6)]
    [InlineData(2, 6, false, 6)]
    public void AliveCap(int wave, int tier, bool champion, int expected)
        => Assert.Equal(expected, Escalation.AliveCap(wave, tier, champion));

    [Theory]
    [InlineData(1, 1f)]
    [InlineData(2, 1.1f)]
    [InlineData(6, 1.5f)]
    [InlineData(20, 1.5f)]
    public void HasteGrowsByTierToTheSpeedClamp(int tier, float expected)
    {
        Assert.Equal(expected, Escalation.Haste(tier), 4);
        Assert.True(Escalation.Haste(tier) <= Fairness.MaxSpeedMul);
        var p = Plan(Arenas.All[0], At(tier, 1, 2), 1, Roles(EnemyRole.Basic));
        Assert.All(p.Opening.Concat(p.Queue), o => Assert.Equal(expected, o.Haste, 4));
    }

    [Fact]
    public void PhaseTwoEscortMatchesThePlannedEscorts()
    {
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 3, 7 })
        {
            var at = At(t, 5, 4);
            var planned = Plan(arena, at, 5).Opening.Concat(Plan(arena, at, 5).Queue).First(o => !o.Champion);
            var extra = WaveRecipe.Escort(at, AllRoles);
            Assert.Equal(planned.Role, extra.Role);
            Assert.Equal(planned.HpMul, extra.HpMul, 4);
            Assert.Equal(planned.DamageBonus, extra.DamageBonus);
            Assert.False(extra.Champion);
            Assert.Null(extra.TraitId);
        }
        // The Pit has no basic soldiers: its escorts are veterans.
        Assert.Equal(EnemyRole.Veteran, WaveRecipe.Escort(At(1, 5, 4), Roles(EnemyRole.Veteran, EnemyRole.Champion)).Role);
    }
}
