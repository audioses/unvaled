using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>NEXT-MILESTONE §2: bow volley openings.</summary>
public class VolleyTests
{
    private static readonly HashSet<float> KeyboardAngles = new() { -90f, -45f, 0f, 45f, 90f };

    private static float Gap(float a, float b)
    {
        float d = Math.Abs(a - b) % 360f;
        return Math.Min(d, 360f - d);
    }

    [Fact]
    public void VolleysOpenWaveOneOfRoundTwoAndUpOnlyWhenPicked()
    {
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 2, 5 })
        for (int r = 1; r <= 5; r++)
        for (int w = 1; w <= 4; w++)
        {
            var on = WaveRecipe.Plan(arena, At(t, r, w), AllRoles, AllTraits, null, true, new Rng(7), volleys: true);
            var off = WaveRecipe.Plan(arena, At(t, r, w), AllRoles, AllTraits, null, true, new Rng(7), volleys: false);
            Assert.Equal(w == 1 && r >= 2, on.Volley);
            Assert.False(off.Volley);
        }
    }

    // No shield and no mana in Hunting: an archer in the opening group would shoot an unshielded player.
    [Fact]
    public void VolleyWavesNeverOpenWithTheRangedRole()
    {
        var rosters = new[] { AllRoles, Roles(EnemyRole.Ranged), Roles(EnemyRole.Ranged, EnemyRole.Champion), Roles(EnemyRole.Basic) };
        for (ulong seed = 1; seed <= 30; seed++)
        foreach (var roles in rosters)
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 3, 10 })
        for (int r = 1; r <= 5; r++)
        {
            var p = WaveRecipe.Plan(arena, At(t, r, 1), roles, AllTraits, null, false, new Rng(seed), volleys: true);
            if (p.Volley) Assert.DoesNotContain(p.Opening, o => o.Role == EnemyRole.Ranged);
        }
        // An archers-only roster has no volley at all.
        Assert.False(WaveRecipe.Plan(Arenas.All[1], At(1, 2, 1), Roles(EnemyRole.Ranged), AllTraits, null, false, new Rng(1), volleys: true).Volley);
    }

    [Fact]
    public void VolleyBearingsAreKeyboardAnglesAndSeparated()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        for (int n = 0; n <= SpawnRing.MaxCount; n++)
        foreach (bool surrounded in new[] { false, true })
        {
            var b = SpawnRing.Bearings(n, surrounded, new Rng(seed), volley: true);
            Assert.All(b, x => Assert.Contains(x, KeyboardAngles));
            for (int i = 0; i < b.Length; i++)
            for (int j = i + 1; j < b.Length; j++)
                Assert.True(Gap(b[i], b[j]) >= SpawnRing.MinSeparationDeg);
            var rng = new Rng(seed);
            Assert.Contains(SpawnRing.Next(b.Take(Math.Min(n, 4)), surrounded, rng, volley: true), KeyboardAngles);
        }
    }

    // Deviations 81 and 86: a turn and four 2 s draws before the first foe is within sword distance, the rest arriving later.
    [Theory]
    [InlineData(1f)]
    [InlineData(0.8f)]
    public void VolleyFoesWalkInLongEnoughAndOneAfterAnother(float speed)
    {
        float first = Volley.SpawnDistance(speed, 0, 3, 30f);
        Assert.True((first - Volley.CloseDistance) / speed >= 2f + 4 * 2.5f);
        Assert.True(Volley.SpawnDistance(1f, 0, 2, 30f) >= 15f);      // at 1 m/s a pair's first foe starts 15.5 m out
        Assert.True(Volley.TimeoutSeconds > (first - Volley.CloseDistance) / speed);
        float second = Volley.SpawnDistance(speed, 1, 3, 30f), third = Volley.SpawnDistance(speed, 2, 3, 30f);
        Assert.True((second - first) / speed >= 2.5f);
        Assert.True((third - second) / speed >= 2.5f);
    }

    [Fact]
    public void VolleySpawnDistanceIsClamped()
    {
        Assert.Equal(Volley.MaxSpawnDistance, Volley.SpawnDistance(1f, 10, 3, 0f), 3);  // far down the group, bow unknown
        Assert.Equal(12f, Volley.SpawnDistance(1f, 2, 3, 15f), 3);                       // 80 % of a 15 m bow
        Assert.Equal(Volley.MinSpawnDistance, Volley.SpawnDistance(1f, 0, 3, 2f));       // never closer than a melee spawn
        Assert.Equal(Volley.SpawnDistance(Volley.DefaultWalkSpeed, 0, 3, 30f), Volley.SpawnDistance(0f, 0, 3, 30f));
        Assert.Equal(Volley.SpawnDistance(1f, 0, 3, 30f), Volley.SpawnDistance(1f, -1, 3, 30f));
    }

    // Deviation 82: a capped group (fast wolves, a short bow) is squeezed evenly, so it still arrives in turn.
    [Theory]
    [InlineData(2f, 0f)]
    [InlineData(3f, 0f)]
    [InlineData(1f, 15f)]
    public void CappedVolleyGroupStillArrivesInTurn(float speed, float reach)
    {
        float max = reach > 0f ? Math.Min(Volley.MaxSpawnDistance, reach * Volley.ReachShare) : Volley.MaxSpawnDistance;
        float[] d = Enumerable.Range(0, 3).Select(i => Volley.SpawnDistance(speed, i, 3, reach)).ToArray();
        Assert.Equal(max, d[2], 3);
        Assert.True(d[0] < d[1] && d[1] < d[2]);
        Assert.Equal(d[1] - d[0], d[2] - d[1], 3);   // the gaps stay even
    }

    [Theory]
    [InlineData(null, ArrowResult.MissWide)]
    [InlineData(0f, ArrowResult.MissClose)]
    [InlineData(-10f, ArrowResult.MissClose)]
    [InlineData(30f, ArrowResult.MissLeft)]    // the foe stood right of the arrow: it passed left
    [InlineData(-45f, ArrowResult.MissRight)]
    [InlineData(60f, ArrowResult.MissLeft)]
    [InlineData(90f, ArrowResult.MissWide)]
    [InlineData(-170f, ArrowResult.MissWide)]
    public void MissSideComesFromTheArrowsPath(float? offset, ArrowResult expected) => Assert.Equal(expected, Volley.Miss(offset));

    [Fact]
    public void OnlyMissesHaveALine()   // deviation 94: the game's miss is silent; a hit or kill sounds on its own
    {
        Assert.Null(Volley.CueOf(ArrowResult.Hit));
        Assert.Null(Volley.CueOf(ArrowResult.Kill));
        var misses = new[] { ArrowResult.MissLeft, ArrowResult.MissRight, ArrowResult.MissClose, ArrowResult.MissWide }
            .Select(r => Volley.CueOf(r)!.Value).ToList();
        Assert.Equal(4, misses.Distinct().Count());
        Assert.All(misses, c => Assert.False(string.IsNullOrEmpty(Phrases.Of(c))));
        Assert.All(misses, c => Assert.Contains(Clips.Default[c], PersistentEvents));
    }

    [Fact]
    public void ShadesStayOutOfVolleys()
    {
        Assert.True(Volley.Excluded("Enemy_shade|Weapon_x|Armour_y"));
        Assert.False(Volley.Excluded("Enemy_wolf_easy|Weapon_x|Armour_y"));
        Assert.False(Volley.Excluded(null!));
    }

    [Fact]
    public void BriefingNamesTheBowKeysOnlyTheFirstTime()
    {
        Assert.Contains("Space or right trigger", Phrases.Volley(true));
        // Deviation 86: the arrows turn you between draws and aim (exactly, on release) while the bow is drawn.
        Assert.Contains("Turn to face a sound with the left and right arrows, and let go", Phrases.Volley(true));   // the game's own Hunting turn
        Assert.Contains("release to shoot straight ahead", Phrases.Volley(true));
        Assert.DoesNotContain("Space", Phrases.Volley(false));
        Assert.Equal("Weapon_Bow_Tier_1_PLAYER", new Kit("w", "a", "s").Bow);
    }
}
