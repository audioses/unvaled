using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>NEXT-MILESTONE §4: pre-battle scenes are audible where they play, short, and always have text.</summary>
public class SceneTests
{
    private static IEnumerable<ScenePlan> All() =>
        Scenes.Arrivals.Concat(Scenes.RushArrivals).Concat(Scenes.Champions).Concat(Enumerable.Range(2, NumberSpeech.MaxTier - 1).Select(Scenes.Tier));

    [Fact]
    public void ArenaFixtureHasEveryArenaBank()
    {
        foreach (ArenaDef a in Arenas.All) Assert.True(ArenaEvents[a.Scene].Any(), "arena-events.txt has no bank " + a.Scene);
    }

    // A wrong event is silent, not an error (AudioWrapper frees the voice): this is what catches it.
    [Fact]
    public void EveryEventIsPersistentOrInItsOwnArenasBank()
    {
        var bad = new List<string>();
        foreach (ScenePlan p in All())
        {
            string? scene = p.ArenaId == null ? null : Arenas.All.Single(a => a.Id == p.ArenaId).Scene;
            foreach (string e in p.Events)
                if (!PersistentEvents.Contains(e) && (scene == null || !ArenaEvents[scene].Contains(e))) bad.Add(p.Key + ": " + e);
        }
        Assert.True(bad.Count == 0, "Not playable there: " + string.Join(", ", bad));
    }

    [Fact]
    public void EveryArenaHasAnArrivalAndAChampionEntrance()
    {
        foreach (ArenaDef a in Arenas.All)
        {
            Assert.NotNull(Scenes.Arrival(a.Id));
            Assert.NotNull(Scenes.Champion(a.Id));
        }
    }

    [Fact]
    public void ScenesStayUnderTheirCaps()
    {
        foreach (ScenePlan p in All())
        {
            float cap = p.Kind == SceneKind.Arrival ? Scenes.ArrivalCap : p.Kind == SceneKind.Champion ? Scenes.ChampionCap : Scenes.TierCap;
            Assert.True(p.Length <= cap, $"{p.Key} lasts {p.Length} s, cap {cap} s");
            Assert.True(p.WalkAt + p.WalkMeters <= p.Length, p.Key + ": the walk outlasts the scene");
        }
    }

    // Playtest: "in the starting scenes it waits extra seconds". At most 1 s of ambience before anything plays;
    // an arrival plans 6 to 8 s, and the player drops the dead air between beats (Deviation 90).
    [Fact]
    public void ScenesStartAtOnceAndStayShort()
    {
        foreach (ScenePlan p in All())
        {
            Assert.True(p.Beats.Min(b => b.StartAt) <= 1f, p.Key + ": the first sound waits");
            Assert.True(p.WalkAt <= 1f, p.Key + ": the walk waits");
            // Deviation 142: a rush's shouts overlap, and the fight is on.
            if (p.Kind == SceneKind.Arrival) Assert.InRange(p.Length, p.ArenaId == null ? 3f : 6f, p.ArenaId == null ? 5f : Scenes.ArrivalCap);
        }
    }

    [Fact]
    public void EveryBeatIsWellFormedAndEverySceneHasText()
    {
        foreach (ScenePlan p in All())
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Text), p.Key + " has no text");
            Assert.NotEmpty(p.Beats);
            foreach (Beat b in p.Beats)
            {
                Assert.True(b.StartAt >= 0f && b.MaxSeconds > 0f, p.Key + ": bad timing");
                // null = the champion's own taunt, only where a champion walks in.
                Assert.True(b.Event != null || b.Source == BeatSource.Champion, p.Key + ": a beat has no event");
                Assert.True(b.Source != BeatSource.Champion || p.Kind == SceneKind.Champion, p.Key + ": champion beat outside an entrance");
                if (b.Source == BeatSource.Point || b.Source == BeatSource.Moving) Assert.True(b.Distance > 0f, p.Key + ": no distance");
            }
        }
    }

    // NEXT-MILESTONE §8.4: story voices are welcome, but not lines that name the plot or its people.
    [Fact]
    public void NoStoryLineFromThePlot()
    {
        // Transcribed (Deviation 139): the fight-master, his crowd and his fighter name no one and nothing of the plot.
        bool Ring(string e) => e.StartsWith("VO_story_5_02_hub_fight") && (e.EndsWith("_fightmaster") || e.EndsWith("_villager07") || e.EndsWith("_thug03"));
        string[] plot = { "_alex", "_maggie", "_cass", "_shaman", "_intro_", "_outro", "_accepts_", "_decline", "_success", "_return", "_replay" };
        var lines = All().SelectMany(p => p.Events).Where(e => e.StartsWith("VO_story_") && !Ring(e) && plot.Any(e.Contains)).Distinct().ToList();
        Assert.True(lines.Count == 0, "Plot lines: " + string.Join(", ", lines));
    }

    // Deviation 139 (playtest: "it says place your bets at the start"): no two runs in a row open the same way.
    [Fact]
    public void OpeningsTakeTurnsAndARushHasItsOwn()
    {
        var training = Enumerable.Range(0, 4).Select(i => Scenes.Arrival("training", false, i)).ToList();
        Assert.Equal(4, training.Distinct().Count());
        Assert.Same(training[0], Scenes.Arrival("training", false, 4));
        Assert.Single(training, p => p.Events.Any(e => e.Contains("fight01_intro_08")));   // the call for bets, one in four
        Assert.NotSame(Scenes.Arrival("pit", true, 0), Scenes.Arrival("pit", true, 1));
        Assert.All(Scenes.RushArrivals, p => { Assert.Null(p.Place); Assert.DoesNotContain(p.Events, e => e.Contains("5_02")); });
        Assert.Same(Scenes.Arrival("wolves"), Scenes.Arrival("wolves", false, 7));
        Assert.Null(Scenes.Arrival("nowhere", false, 1));
    }

    [Fact]
    public void TheFightMasterSpeaksOnlyWhereHisBankIsLoaded()
    {
        ISet<string> bank = ArenaEvents[Arenas.All.Single(a => a.Id == "training").Scene].ToHashSet();
        var lines = Scenes.Return("training")!.Events.Append(Scenes.ChampionStart("training")!)
            .Concat(Scenes.ChampionWon("training", 0)!).Concat(Scenes.ChampionWon("training", 1)!).ToList();
        Assert.Equal(4, lines.Distinct().Count());
        Assert.All(lines, e => Assert.Contains(e, bank));
        foreach (ArenaDef a in Arenas.All.Where(a => a.Id != "training"))
        {
            Assert.Null(Scenes.Return(a.Id));
            Assert.Null(Scenes.ChampionStart(a.Id));
            Assert.Null(Scenes.ChampionWon(a.Id, 0));
        }
    }

    [Fact]
    public void TierTextSaysOnlyWhatChanges()
    {
        Assert.Equal("Tier 2. They're tougher now. More of them at once. The champions are bigger.", Scenes.TierText(2));
        Assert.Equal("Tier 3. They're tougher now, and they hit harder. The champions are bigger, and they bring more friends.",
                     Scenes.TierText(3));
        Assert.DoesNotContain("harder", Scenes.TierText(4));
        Assert.Equal("Tier 12. They're tougher now.", Scenes.TierText(12));
        Assert.StartsWith("Tier 5.", Scenes.Tier(5).Text);
    }

    [Fact]
    public void SceneBookFollowsTheMode()
    {
        var book = new SceneBook();
        ScenePlan pit = Scenes.Arrival("pit"), yard = Scenes.Arrival("yard");
        Assert.True(book.Due(pit, SceneMode.FirstPerRun));
        Assert.False(book.Due(pit, SceneMode.FirstPerRun));
        Assert.True(book.Due(yard, SceneMode.FirstPerRun));
        Assert.True(book.Due(pit, SceneMode.Always));
        Assert.False(book.Due(Scenes.Arrival("ridge"), SceneMode.Off));
        // One champion entrance per run, whichever arena it is in.
        Assert.True(book.Due(Scenes.Champion("training"), SceneMode.FirstPerRun));
        Assert.False(book.Due(Scenes.Champion("pit"), SceneMode.FirstPerRun));
        Assert.True(book.Due(Scenes.Tier(2), SceneMode.FirstPerRun));
        Assert.True(book.Due(Scenes.Tier(3), SceneMode.FirstPerRun));
        Assert.False(book.Due(Scenes.Champion("yard"), SceneMode.FirstPerRun));
        book.Forget(Scenes.Champion("training"));   // a briefing skipped before the entrance: still owed
        Assert.True(book.Due(Scenes.Champion("yard"), SceneMode.FirstPerRun));
        book.Reset();
        Assert.True(book.Due(pit, SceneMode.FirstPerRun));
    }

    [Fact]
    public void TierClipHeard_OnlyOnceTheClipsHaveEnded()
    {
        int clips = NumberSpeech.Tier(2).Length;
        float end = Scenes.Tier(2).Beats.Where(b => b.Event != null && b.Event.Contains("cheer")).Single().StartAt;
        Assert.True(clips > 0);
        Assert.False(Scenes.TierClipHeard(2, 1f));          // during the rift
        Assert.False(Scenes.TierClipHeard(2, end - 0.1f));  // during the clip
        Assert.True(Scenes.TierClipHeard(2, end));          // the cheer
    }
}
