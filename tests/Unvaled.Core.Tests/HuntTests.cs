using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>NEXT-MILESTONE §5: The Hunt is offered between tiers, judges arrows from the game's counters, and says it all.</summary>
public class HuntTests
{
    [Theory]
    [InlineData(5, true)]    // the last round's shop: the next arena opens a new tier
    [InlineData(4, false)]
    [InlineData(1, false)]
    public void OfferedOnlyAsATierEnds(int round, bool offered) =>
        Assert.Equal(offered, Hunt.Offered(new RunAddress(1, round, 4, 5, 4)));

    [Theory]
    [InlineData(1, 1, 1, 1, 1, ArrowResult.Kill)]
    [InlineData(0, 1, 1, 1, 0, ArrowResult.Hit)]
    [InlineData(0, 0, 1, 1, 0, ArrowResult.MissClose)]
    [InlineData(0, 0, 0, 1, 0, ArrowResult.MissLeft)]
    [InlineData(0, 0, 0, 0, 2, ArrowResult.MissRight)]
    [InlineData(0, 0, 0, 2, 1, ArrowResult.MissLeft)]
    [InlineData(0, 0, 0, 0, 0, ArrowResult.MissWide)]
    public void ArrowsAreJudgedFromTheGamesCounters(int kills, int hits, int near, int left, int right, ArrowResult expected) =>
        Assert.Equal(expected, Hunt.Judge(kills, hits, near, left, right));

    [Fact]
    public void EveryHuntCueIsVoicedAndPersistent()
    {
        foreach (Cue c in new[] { Cue.HuntPrompt, Cue.HuntIntro, Cue.HuntEnd })
            Assert.Contains(Clips.Default[c], TestData.PersistentEvents);
    }

    [Fact]
    public void LinesSayTheKeysAndTheScore()
    {
        string intro = Phrases.HuntIntro(2, 10, Phrases.Hint(RunPhase.Hunt));
        Assert.Contains("every kill pays 10 copper", intro);
        Assert.Contains("Hold Space", intro);
        Assert.Contains("F4 or a right stick click, twice, ends the hunt", intro);
        Assert.Contains("shoot from where you stand", Phrases.HuntIntro(2, 10, null));
        Assert.DoesNotContain("creep up", Phrases.HuntIntro(2, 10, null));   // prey are placed just outside where they bolt
        // Deviations 93 and 94: the boar's hold is taught with the once-per-run keys, before the clock, never mid-hunt.
        Assert.Contains("A boar that notices you holds you in place, but you can still turn", intro);
        Assert.DoesNotContain("boar", Phrases.HuntIntro(2, 10, null));
        Assert.DoesNotContain("aim with the arrow keys", intro);   // in the hunt a held arrow turns you
        Assert.DoesNotContain("Hold Space", Phrases.HuntIntro(2, 10, null));   // the keys once per run
        Assert.Equal("62 seconds left, 1 arrow left, 0 kills.", Phrases.HuntStatus(61.2f, 1, 0));
        Assert.Equal("30 seconds left, 4 arrows left.", Phrases.HuntWarning(30f, 4));   // unasked: no kills (deviation 94)
        Assert.Equal("Time's up. 3 kills from 8 arrows, 30 copper.", Phrases.HuntEnd(Phrases.HuntTimeUp, 3, 8, 30));
        Assert.Equal("You call it off. 0 kills from 1 arrow.", Phrases.HuntEnd(Phrases.HuntStopped, 0, 1, 0));
    }

    [Fact]
    public void PreyComeFromEverySideAndAlternate()
    {
        var firsts = new List<float>();
        float last = 0f;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            float[] b = Hunt.PreyBearings(last, new Rng(seed));
            Assert.Equal(8, b.Length);
            Assert.Equal(8, b.Distinct().Count());
            Assert.All(b, x => Assert.True(Math.Abs(x) >= 30f && Math.Abs(x) <= 145f, $"{x}"));   // never dead ahead or dead behind
            if (last != 0f) Assert.All(b.Take(4), x => Assert.True(Math.Sign(x) == -Math.Sign(last), $"{x} after {last}"));
            firsts.Add(last = b[0]);
        }
        Assert.Contains(firsts, x => Phrases.Direction(x).StartsWith("front"));
        Assert.Contains(firsts, x => Phrases.Direction(x) is "left" or "right");
        Assert.Contains(firsts, x => Phrases.Direction(x).StartsWith("behind"));
        Assert.InRange(firsts.Count(x => Math.Abs(x) > 115f), 50, 150);   // some from behind, about one in four
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 6f, 10f)]      // never inside 6 m
    [InlineData(7f, 0f, 0f, 9f, 13f)]      // 2 m outside the radius where it bolts
    [InlineData(5f, 3f, 0f, 10f, 14f)]     // heavy armour's noise widens that radius
    [InlineData(0f, 0f, 9f, 6f, 7f)]       // 2 m inside the bow's reach
    [InlineData(0f, 0f, 5f, 6f, 6f)]       // a short bow never brings it inside 6 m
    public void PreyStayOutOfReachOfTheirNearRadiusButInsideTheBows(float near, float noise, float reach, float min, float max)
    {
        for (ulong seed = 1; seed <= 200; seed++)
            Assert.InRange(Hunt.PreyDistance(near, noise, reach, new Rng(seed)), min, max);
    }

    [Theory]
    [InlineData(19f, 30f, 8f, false)]   // not yet lingered
    [InlineData(20f, 8f, 8f, false)]    // still where it was placed: the player has a shot
    [InlineData(20f, 12f, 8f, true)]    // wandered off: placed again
    public void APreyThatWandersOffIsPlacedAgain(float age, float distance, float placed, bool again) =>
        Assert.Equal(again, Hunt.PreyLingers(age, distance, placed));

    [Fact]
    public void TheIntroSaysGameComesFromAnySide() =>
        Assert.Contains("from any side, even behind you", Phrases.HuntIntro(2, 10, null));

    [Fact]
    public void TheHuntSceneIsNotAnArena() => Assert.Null(Arenas.ByScene(Hunt.Scene));

    [Fact]
    public void TheNetherDenIsOptIn()
    {
        Assert.Equal(Arenas.Nether, Arenas.ByScene("Open_Combat_DEMO"));
        Assert.Empty(Arenas.Nether.Guests);   // a single-family arena
        Assert.Equal("nether wolf", Phrases.EnemyName("Enemy_nether_wolf|Weapon_NetherWolf|Armour_NetherWolf", EnemyRole.Basic));
    }
}
