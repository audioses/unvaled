using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>The Unvaled menu's Practice: its targets, where each starts, and the forced boss.</summary>
public class PracticeTests
{
    private static readonly string[] Rotation = { Arenas.Training.Scene, Arenas.Wolves.Scene, Arenas.Yard.Scene, Arenas.Ridge.Scene, Arenas.Pit.Scene };

    private static PracticeTarget Find(string name) => Practice.Targets(_ => true).Single(t => t.Name == name);

    [Fact]
    public void TargetsAreLoadableArenasThenSetPiecesThenBosses()
    {
        List<string> names = Practice.Targets(scene => scene != Arenas.Nether.Scene).Select(t => t.Name).ToList();
        Assert.Equal(Arenas.All.Length - 1 + SetPieces.Rotation.Length + 1 + Bosses.All.Length, names.Count);
        Assert.Equal("Arena: the Training Grounds", names[0]);
        Assert.Contains("Arena: Wolf Hollow", names);
        Assert.DoesNotContain("Arena: the Nether Den", names);
        Assert.Equal("Set piece: River raid", names[Arenas.All.Length - 1]);
        Assert.Equal("Boss: the General", names[names.Count - Bosses.All.Length - 1]);
        Assert.Equal("Boss: the Guardian", names[names.Count - Bosses.All.Length]);
        Assert.Equal("Boss: the Baker", names.Last());
    }

    [Fact]
    public void BossesOfferOnlyTheTiersTheyCanAppearAt()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Practice.Tiers(Find("Arena: Wolf Hollow")));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, Practice.Tiers(Find("Set piece: Pursuit")));
        Assert.Equal(new[] { 2, 3, 4, 5 }, Practice.Tiers(Find("Boss: the Nether Bear")));
    }

    [Fact]
    public void AnArenaStartsAtItsRoundWaveOne()
    {
        PracticeTarget t = Find("Arena: the Soldiers' Yard");
        Assert.Same(Rotation, Practice.Rotation(t, Rotation));
        RunAddress at = Practice.Start(t, 3, Rotation);
        Assert.Equal((3, 3, 1, 5), (at.Tier, at.Round, at.Wave, at.RoundsPerTier));
    }

    [Fact]
    public void AnArenaOutOfTheRotationJoinsItBeforeTheLast()
    {
        PracticeTarget t = Find("Arena: the Bandit Camp");
        string[] r = Practice.Rotation(t, Rotation);
        Assert.Equal(Rotation.Take(4).Concat(new[] { Arenas.Bandits.Scene, Arenas.Pit.Scene }), r);
        RunAddress at = Practice.Start(t, 2, r);
        Assert.Equal((2, 5, 1, 6), (at.Tier, at.Round, at.Wave, at.RoundsPerTier));
        Assert.Equal(new[] { Arenas.Bandits.Scene }, Practice.Rotation(t, new string[0]));
        Assert.Same(Rotation, Practice.Rotation(null, Rotation));
    }

    [Fact]
    public void ASetPieceStartsBeforeTheTiersFirstRound()
    {
        RunAddress at = Practice.Start(Find("Set piece: Shaman duel"), 4, Rotation);
        Assert.Equal((4, 1, 1), (at.Tier, at.Round, at.Wave));
    }

    [Fact]
    public void TheGeneralIsThePitsOwnChampionWhereverThePitIs()
    {
        PracticeTarget t = Find("Boss: the General");
        Assert.DoesNotContain(Practice.Targets(s => s != Arenas.Pit.Scene), x => x.Name == t.Name);
        Assert.Equal(new[] { 1 }, Practice.Tiers(t));
        Assert.Empty(Practice.BossesUsed(t));
        var captured = new HashSet<string>(Bosses.All.Select(b => b.Id));
        foreach (string[] configured in new[] { Rotation, Rotation.Reverse().ToArray(), Rotation.Take(4).ToArray(), Array.Empty<string>() })
        {
            string[] r = Practice.Rotation(t, configured);
            RunAddress at = Practice.Start(t, 1, r);
            Assert.Equal(Arenas.Pit.Scene, r[at.Round - 1]);
            Assert.True(at.IsChampionWave);
            Assert.Null(Bosses.Pick(at, new Rng(1), Practice.BossesUsed(t), captured));
            Assert.Empty(Bestiary.Champions(Arenas.Pit, at, captured));
        }
    }

    [Fact]
    public void EveryBossIsForcedOnItsTiersBossWave()
    {
        var captured = new HashSet<string>(Bosses.All.Select(b => b.Id));
        foreach (BossDef b in Bosses.All)
        {
            PracticeTarget t = Practice.Targets(_ => true).Single(x => x.Boss == b.Id);
            Assert.DoesNotContain(b.Id, Practice.BossesUsed(t));
            foreach (int tier in Practice.Tiers(t))
            {
                RunAddress at = Practice.Start(t, tier, Rotation);
                Assert.True(Bosses.Due(at));
                for (ulong seed = 1; seed <= 20; seed++)
                    Assert.Equal(b.Id, Bosses.Pick(at, new Rng(seed), Practice.BossesUsed(t), captured)?.Id);
            }
        }
        Assert.Empty(Practice.BossesUsed(Find("Arena: Wolf Hollow")));
        Assert.Empty(Practice.BossesUsed(null));
    }
}
