using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>Playtest wish: sometimes two bosses at once, from Tier 3.</summary>
public class BossPairTests
{
    private static readonly HashSet<string> Captured = Bestiary.All.Select(f => f.Id).ToHashSet();

    [Fact]
    public void TierThreeBossWavesSometimesBringTwoDifferentUnstagedBosses()
    {
        int pairs = 0;
        for (ulong seed = 1; seed <= 300; seed++)
        {
            WavePlan p = WaveRecipe.Plan(Arenas.Pit, At(3, 5, 4), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured);
            string[] bosses = p.Opening.Where(o => o.Boss != null).Select(o => o.Boss).ToArray();
            if (bosses.Length < 2) continue;
            pairs++;
            Assert.Equal(2, bosses.Distinct().Count());
            Assert.All(bosses, b => Assert.False(Bosses.ById(b).Staged));
            Assert.Empty(p.Queue);
            Assert.Equal(2, p.AliveCap);
        }
        Assert.InRange(pairs, 1, 150);
    }

    [Fact]
    public void TierTwoNeverPairs()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            WavePlan p = WaveRecipe.Plan(Arenas.Pit, At(2, 5, 4), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured);
            Assert.True(p.Opening.Count(o => o.Boss != null) <= 1);
        }
    }
}
