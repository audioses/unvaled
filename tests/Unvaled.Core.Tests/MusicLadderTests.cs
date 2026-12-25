using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class MusicLadderTests
{
    private static FightMood M(int alive, int queued = 0, bool champion = false, bool boss = false, float health = 1f, int tier = 1) =>
        new FightMood { Alive = alive, Queued = queued, Champion = champion, Boss = boss, Health = health, Tier = tier };

    [Fact]
    public void TheFightPicksItsRung()
    {
        Assert.Equal(MusicLadder.Low, MusicLadder.Level(M(2)));
        Assert.Equal(MusicLadder.Mid, MusicLadder.Level(M(2, queued: 1)));
        Assert.Equal(MusicLadder.Mid, MusicLadder.Level(M(3)));
        Assert.Equal(MusicLadder.High, MusicLadder.Level(M(4)));
        Assert.Equal(MusicLadder.High, MusicLadder.Level(M(1, champion: true)));
        Assert.Equal(MusicLadder.Boss, MusicLadder.Level(M(1, boss: true, champion: true)));
        Assert.Equal(MusicLadder.Calm, MusicLadder.Level(M(1)));                 // the last one, none to come
        Assert.Equal(MusicLadder.Mid, MusicLadder.Level(M(1, health: 0.2f)));     // hurt: a rung up, never calm
        Assert.Equal(MusicLadder.High, MusicLadder.Level(M(3, health: 0.2f)));
        Assert.Equal(MusicLadder.Mid, MusicLadder.Level(M(2, tier: 3)));
    }

    [Fact]
    public void EveryRungHasTwoGameLoops()
    {
        for (int level = MusicLadder.Calm; level <= MusicLadder.Boss; level++)
        for (int v = 0; v < 2; v++)
            Assert.StartsWith("MUSIC_combat_", Clips.Default[MusicLadder.Track(level, v)]);
    }

    [Fact]
    public void ThePacerClimbsAfterAGapAndFallsAfterAHold()
    {
        var p = new MusicPacer();
        Assert.Equal(1, p.Tick(0.1f, 1));        // the first tick starts a loop
        Assert.Null(p.Tick(1f, 3));              // too soon after the start
        Assert.Equal(3, p.Tick(MusicPacer.UpGap, 3));
        Assert.Null(p.Tick(MusicPacer.DownHold - 1f, 1));
        Assert.Null(p.Tick(0.5f, 3));            // back up: the fall's hold starts over
        Assert.Null(p.Tick(MusicPacer.DownHold - 1f, 1));
        Assert.Equal(1, p.Tick(1f, 1));
        p.Reset();
        Assert.Equal(4, p.Tick(0.1f, 4));
    }
}
