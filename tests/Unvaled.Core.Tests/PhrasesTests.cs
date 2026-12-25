using System.Linq;
using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class PhrasesTests
{
    [Theory]
    [InlineData(0f, "ahead")]
    [InlineData(-20f, "ahead")]
    [InlineData(-45f, "front left")]
    [InlineData(45f, "front right")]
    [InlineData(-90f, "left")]
    [InlineData(100f, "right")]
    [InlineData(-130f, "behind left")]
    [InlineData(180f, "behind")]
    [InlineData(270f, "left")]   // normalized: 270 = -90
    public void Direction(float bearing, string expected) => Assert.Equal(expected, Phrases.Direction(bearing));

    [Theory]
    [InlineData("Enemy_warrior_captain01|Weapon_Sword|Armour_Heavy", EnemyRole.Champion, "captain")]
    [InlineData("Enemy_warrior_knight|w|a", EnemyRole.Veteran, "knight")]
    [InlineData("Enemy_warrior|w|a", EnemyRole.Basic, "warrior")]
    [InlineData("Enemy_warrior_ranged|w|a", EnemyRole.Ranged, "archer")]
    [InlineData("Enemy_streetfighter|w|a", EnemyRole.Veteran, "street fighter")]
    [InlineData("Enemy_wolf", EnemyRole.Basic, "wolf")]
    [InlineData("Enemy_wolf (3)|Weapon_Wolf|Armour_Wolf", EnemyRole.Basic, "wolf")]
    [InlineData("Enemy_wolf_easy|Weapon_Wolf|Armour_Wolf", EnemyRole.Basic, "wolf")]
    [InlineData("Enemy_nether_bear|Weapon_NetherBear|Armour_Bear", EnemyRole.Champion, "nether bear")]
    [InlineData("Enemy_nether_wolf_chase|w|a", EnemyRole.Basic, "nether wolf")]
    [InlineData("Enemy_swamp_monster_STAGE01|w|a", EnemyRole.Basic, "swamp monster")]
    [InlineData("Enemy_guardian Easy|w|a", EnemyRole.Champion, "guardian")]
    [InlineData("Enemy_general|Weapon_Hammer_General|Armour_Plate", EnemyRole.Champion, "general")]
    [InlineData("Enemy_01|w|a", EnemyRole.Ranged, "archer")]   // nothing usable: the role
    [InlineData(null, EnemyRole.Basic, "enemy")]
    public void EnemyName(string? key, EnemyRole role, string expected) => Assert.Equal(expected, Phrases.EnemyName(key!, role));

    [Fact]
    public void FoeName_PrefixesChampionAndTrait()
    {
        Assert.Equal("champion captain", Phrases.FoeName("Enemy_warrior_captain01|w|a", EnemyRole.Champion, null!, true));
        Assert.Equal("duelist knight", Phrases.FoeName("Enemy_warrior_knight|w|a", EnemyRole.Basic, "duelist", false));
    }

    [Fact]
    public void Enemies_ListsLeftToRight()
    {
        // Plan order puts the champion last; the text is spatial.
        var opening = new[] { ("warrior", 60f), ("knight", -60f), ("captain", 0f) };
        Assert.Equal("3 of them: knight front left, captain ahead, warrior front right.", Phrases.Enemies(3, opening));
    }

    [Fact]
    public void Enemies_NamesTheOnesStillToCome()
    {
        var opening = new[] { ("warrior", 90f), ("warrior", -90f) };
        Assert.Equal("5 in all. 2 here now: warrior left, warrior right. 3 more on the way.", Phrases.Enemies(5, opening));
    }

    [Fact]
    public void Enemies_CountAloneWithoutRollCall()
    {
        Assert.Equal("4 enemies.", Phrases.Enemies(4, null!));
        Assert.Equal("Just one: wolf ahead.", Phrases.Enemies(1, new[] { ("wolf", 0f) }));
    }

    [Fact]
    public void Numbers_AreDigits()
    {
        Assert.Equal("Tier 2. Round 3 of 5.", Phrases.Arrival(2, 3, 5));
        Assert.Equal("Round 3 of 5.", Phrases.Arrival(null, 3, 5));
        Assert.Equal("Wave 2 of 4.", Phrases.Wave(2, 4));
        Assert.Equal("Wave 4 of 4. The champion.", Phrases.Wave(4, 4));
        Assert.Equal("Wolf Hollow, round 2 of 5.", Phrases.Arrival(null, 2, 5, "Wolf Hollow"));
        Assert.Equal("Tier 1. The Pit, round 5 of 5.", Phrases.Arrival(1, 5, 5, "The Pit"));
        Assert.Equal("Health 80 percent. 3 enemies left.", Phrases.Status(80, 3));
        Assert.Equal("Health 100 percent.", Phrases.Status(100, null));
        Assert.Equal("Tier 1, round 2 of 5, wave 3 of 4. 120 copper.", Phrases.Progress(new RunAddress(1, 2, 3, 5, 4), 120));
        Assert.Equal("tier 1, round 2 of 5, wave 3 of 4", Phrases.Depth(new Depth(1, 2, 3), 5));
    }

    [Fact]
    public void EveryRunTimeCue_HasText()
    {
        var cues = Omens.All.Select(o => o.Announce)
            .Concat(Arenas.All.SelectMany(a => new[] { a.FamilyCallout, a.ChampionHint }))
            .Concat(new[] { Cue.TipPatterns, Cue.TipAvoid, Cue.TipMoveQuick, Cue.TipShield, Cue.TipCareful, Cue.NeedMana });
        foreach (Cue c in cues) Assert.False(string.IsNullOrEmpty(Phrases.Of(c)), c + " has no text");
    }

    [Fact]
    public void HintBook_SpeaksEachPhaseOncePerRun()
    {
        var book = new HintBook();
        Assert.True(book.First(RunPhase.Camp));
        Assert.False(book.First(RunPhase.Camp));
        Assert.True(book.First(RunPhase.Briefing));
        Assert.False(book.First(RunPhase.Loading));   // no hint for this phase
        book.Reset();
        Assert.True(book.First(RunPhase.Camp));
    }

    [Fact]
    public void CampHint_SaysMovementIsLockedAndEnterStarts()
    {
        string hint = Phrases.Hint(RunPhase.Camp);
        Assert.Contains("can't move", hint);
        Assert.Contains("Enter twice keeps yours", hint);   // deviation 95: the first Enter with an offer open only recalls it
        Assert.DoesNotContain("worn", hint);   // F3 only repeats now (playtest)
        Assert.Contains("F3 on a weapon or armour", Phrases.Hint(RunPhase.Shop));
        Assert.DoesNotContain("F3", Phrases.Hint(RunPhase.Shop, wear: false));      // Roulette: the shop stocks no gear
    }

    // MILESTONE-3 §4.1: the voice guide's mechanical rules, on every fixed line it rewrote.
    [Fact]
    public void LinesFollowTheVoiceGuide()
    {
        var lines = new[] { Cue.HintHeavy, Cue.HintAttack, Cue.HintCombos, Cue.HintShield, Cue.HintAvoidArrows, Cue.CoachSideSwipe,
                            Cue.OmenSurrounded, Cue.OmenVolley, Cue.OmenBraggarts, Cue.OmenIron, Cue.OmenKindled,
                            Cue.TipPatterns, Cue.TipAvoid, Cue.TipMoveQuick, Cue.TipShield, Cue.TipCareful, Cue.ShopConfirm }
            .Select(Phrases.Of)
            .Concat(new[] { Phrases.Hint(RunPhase.Arrival), Phrases.Hint(RunPhase.Camp), Phrases.Volley(false),
                            Phrases.SecondWindSpent, Phrases.OfferReminder("sturdy sword"), Phrases.HuntIntro(3, 10, null) })
            .Concat(Scenes.Arrivals.Concat(Scenes.Champions).Select(p => p.Text));
        foreach (string line in lines)
        {
            Assert.DoesNotContain(";", line);
            foreach (string sentence in line.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None))
                Assert.True(sentence.Split(' ').Length <= 12, "over 12 words: " + sentence);
        }
        // Key-teaching lines keep their wording (rule 6) but not their semicolons (rule 1).
        Assert.All(new[] { Phrases.HuntKeys, Phrases.VolleyKeys, Phrases.HuntIntro(3, 10, Phrases.HuntKeys) }, l => Assert.DoesNotContain(";", l));
        Assert.All(new[] { Cue.OmenSurrounded, Cue.OmenVolley, Cue.OmenBraggarts, Cue.OmenIron, Cue.OmenKindled },
                   c => Assert.Contains("omen", Phrases.Of(c)));   // a marker word
        Assert.Equal("Left: keep your sturdy sword.", Phrases.KeepSide("sturdy sword"));
        Assert.Equal("Right: take the war hammer.", Phrases.TakeSide("war hammer"));
    }

    [Fact]
    public void Hints_NameTheKeysThatWorkThere()
    {
        Assert.Contains("arrow", Phrases.Hint(RunPhase.Spoils));
        Assert.Contains("Escape", Phrases.Hint(RunPhase.Shop));
        Assert.Null(Phrases.Hint(RunPhase.Summary));   // its two sides say their own keys
    }

    [Fact]
    public void SceneSkipKeys_AreTaughtOnlyWhenScenesPlay()
    {
        Assert.Contains("sound scene", Phrases.Hint(RunPhase.Arrival, scenes: true));
        Assert.DoesNotContain("scene", Phrases.Hint(RunPhase.Arrival, scenes: false));
        Assert.Contains("entrance", Phrases.Hint(RunPhase.Briefing, scenes: true));
        Assert.DoesNotContain("entrance", Phrases.Hint(RunPhase.Briefing, scenes: false));
    }
}
