using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>Deviation 123: Rush batches climb a wave each and a tier every four, with bosses from Tier 2.</summary>
public class RushTests
{
    private static readonly HashSet<string> Captured = Bestiary.All.Select(f => f.Id).ToHashSet();

    [Fact]
    public void AddressClimbsAWavePerBatchAndATierAfterTheChampion()
    {
        RunAddress at = Rush.Start(1);
        var seen = new List<string>();
        for (int i = 0; i < 9; i++, at = Rush.Next(at)) seen.Add(at.ToString());
        Assert.Equal(new[] { "T1 R1 W1", "T1 R1 W2", "T1 R1 W3", "T1 R1 W4", "T2 R1 W1", "T2 R1 W2", "T2 R1 W3", "T2 R1 W4", "T3 R1 W1" }, seen);
    }

    [Fact]
    public void EveryChampionBatchFromTierTwoIsAnUnstagedBoss()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            RunAddress at = new RunAddress(2 + (int)(seed % 4), 1, 4, 1, 4);
            WavePlan p = Rush.Plan(Arenas.Pit, at, AllRoles, AllTraits, true, new Rng(seed), Captured, new List<string>(), true, true);
            Assert.NotNull(p.Boss);
            Assert.All(p.Opening.Concat(p.Queue).Where(o => o.Boss != null), o => Assert.False(Bosses.ById(o.Boss).Staged));
            Assert.Equal(BarrageKind.None, p.Barrage);
        }
    }

    [Fact]
    public void PlainBatchesSometimesBringABarrageAndNeverAnOmenOrVolley()
    {
        int arrows = 0, fire = 0;
        for (ulong seed = 1; seed <= 300; seed++)
        {
            WavePlan p = Rush.Plan(Arenas.Pit, new RunAddress(1 + (int)(seed % 3), 1, 1 + (int)(seed % 3), 1, 4), AllRoles, AllTraits, true,
                                   new Rng(seed), Captured, new List<string>(), true, true);
            Assert.Null(p.OmenId);
            Assert.False(p.Volley);
            if (p.Barrage == BarrageKind.Arrows) arrows++;
            if (p.Barrage == BarrageKind.Fire) fire++;
        }
        Assert.InRange(arrows, 20, 150);
        Assert.InRange(fire, 5, 100);
    }

    [Fact]
    public void NoBarrageWithoutItsSourceAndNoFireAtTierOne()
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            Assert.Equal(BarrageKind.None, Rush.Plan(Arenas.Pit, Rush.Start(2), AllRoles, AllTraits, true, new Rng(seed), Captured, null, false, false).Barrage);
            Assert.NotEqual(BarrageKind.Fire, Rush.Plan(Arenas.Pit, Rush.Start(1), AllRoles, AllTraits, true, new Rng(seed), Captured, null, true, true).Barrage);
        }
    }

    [Fact]
    public void ScoreIsKillsAndRanksByThem()
    {
        var book = new RecordBook();
        Assert.True(book.Submit(RecordBook.Normal, Rush.Score(12), 0, 1, "death", 1, Rush.TagSuffix));
        Assert.False(book.Submit(RecordBook.Normal, Rush.Score(9), 500, 2, "death", 2, Rush.TagSuffix));
        Assert.True(book.Submit(RecordBook.Normal, Rush.Score(20), 0, 3, "death", 3, Rush.TagSuffix));
        Assert.Equal(20, Rush.Kills(book.Best(RecordBook.Normal, Rush.TagSuffix)!.Value));
        Assert.Null(book.Best(RecordBook.Normal));
    }

    // Deviation 133: Rush has no raft and no caster pack, so its guest roll takes pirates and archers; casters stay barrages.
    [Fact]
    public void RushGuestsIncludePiratesAndArchersButNoCasters()
    {
        var seen = new HashSet<string>();
        foreach (ArenaDef a in Arenas.All)
        for (int w = 2; w <= 3; w++)
        for (ulong seed = 1; seed <= 60; seed++)
        {
            WavePlan p = Rush.Plan(a, new RunAddress(3, 1, w, 1, 4), AllRoles, AllTraits, true, new Rng(seed), Captured, new List<string>(), false, false);
            var orders = p.Opening.Concat(p.Queue).ToList();
            Assert.DoesNotContain(orders, o => o.Family == Bestiary.FireFamily);
            Assert.True(orders.Count(o => o.Role == EnemyRole.Ranged) <= WaveRecipe.MaxRanged);
            foreach (SpawnOrder o in orders) if (o.Family != null) seen.Add(o.Family);
        }
        Assert.Contains(RiverRaid.Family, seen);
        Assert.Contains("archers", seen);
        Assert.DoesNotContain(ChaosDirector.Packs(Arenas.Training, Captured, 3), f => f.Id == RiverRaid.Family || f.Id == "archers");   // Chaos unchanged
    }

    // Deviation 134: from the first batch, plain basics mix with loaded families; no two alike in a row among them.
    [Fact]
    public void RushBatchesMixFamiliesAndNeverRepeatOneInARow()
    {
        bool mixedAtTierOne = false;
        var seen = new HashSet<string>();
        foreach (ArenaDef a in Arenas.All)
        foreach (int t in new[] { 1, 2, 3 })
        for (int w = 1; w <= 3; w++)
        for (ulong seed = 1; seed <= 30; seed++)
        {
            WavePlan p = Rush.Plan(a, new RunAddress(t, 1, w, 1, 4), AllRoles, AllTraits, true, new Rng(seed), Captured, new List<string>(), false, false);
            var orders = p.Opening.Concat(p.Queue).ToList();
            if (t == 1 && orders.Any(o => o.Family != null)) mixedAtTierOne = true;
            foreach (SpawnOrder o in orders) if (o.Family != null) seen.Add(o.Family);
            Assert.True(orders.Count(o => o.Role == EnemyRole.Ranged) <= WaveRecipe.MaxRanged);
            Assert.True(t >= 3 || !orders.Any(o => o.Family == "shade"));
            Assert.DoesNotContain(orders, o => o.Family == Bestiary.FireFamily);
            for (int i = 1; i < orders.Count; i++)
            {
                SpawnOrder x = orders[i - 1], y = orders[i];
                bool plainHome(SpawnOrder o) => o.Family == null && !o.Champion && o.Boss == null && o.TraitId == null && o.Role == WaveRecipe.Resolve(EnemyRole.Basic, AllRoles);
                Assert.False(plainHome(x) && plainHome(y), $"{a.Id} T{t} W{w} seed {seed}: two home basics in a row");
            }
        }
        Assert.True(mixedAtTierOne);
        Assert.Contains("shade", seen);
        Assert.Contains("archers", seen);
    }

    // Deviation 140: three fight, so more than three alive from the first batch means someone always stands ready.
    [Fact]
    public void PlainBatchesStandAReserveFromTheStart()
    {
        Assert.Equal(new[] { 4, 5, 6, 6 }, new[] { 1, 2, 3, 9 }.Select(Rush.AliveCap));
        for (ulong seed = 1; seed <= 100; seed++)
            for (int t = 1; t <= 4; t++)
                for (int w = 1; w <= 4; w++)
                {
                    WavePlan p = Rush.Plan(Arenas.Pit, new RunAddress(t, 1, w, 1, 4), AllRoles, AllTraits, true, new Rng(seed), Captured, new List<string>(), true, true);
                    if (w < 4) Assert.Equal(Rush.AliveCap(t), p.AliveCap);
                    else Assert.True(p.AliveCap <= Escalation.AliveCap(4, t, true));
                    Assert.True(p.Opening.Length <= p.AliveCap);
                }
    }

    // Deviation 141 (playtest: "some enemies can start at 11, some at 30, some at 25"): a mix, never two long ones running.
    [Fact]
    public void SomeStartFarOutButNeverTwoInARow()
    {
        var rng = new Rng(7);
        var starts = new List<float>();
        for (int i = 0; i < 600; i++) starts.Add(Rush.RunUp(rng, i > 0 && starts[i - 1] > 0f));
        Assert.All(starts.Where(d => d > 0f), d => Assert.InRange(d, Rush.FarNear, Rush.FarFar));
        Assert.InRange(starts.Count(d => d > 0f), 180, 300);
        Assert.Contains(starts, d => d > 27f);
        for (int i = 1; i < starts.Count; i++) Assert.False(starts[i] > 0f && starts[i - 1] > 0f);
    }
}
