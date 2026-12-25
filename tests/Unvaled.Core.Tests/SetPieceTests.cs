using System;
using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>MILESTONE-4 §1 and §3a, Slice 4: set pieces rotate between tiers, and The Pursuit is built from persistent sounds.</summary>
public class SetPieceTests
{
    private static readonly SetPiece[] Both = { SetPiece.Pursuit, SetPiece.Hunt };

    [Fact]
    public void PiecesComeInTurnAndALapStartsAgain()
    {
        var offered = new List<SetPiece>();
        var got = Enumerable.Range(0, 5).Select(_ => SetPieces.Next(offered, Both)).ToArray();
        Assert.Equal(new SetPiece?[] { SetPiece.Pursuit, SetPiece.Hunt, SetPiece.Pursuit, SetPiece.Hunt, SetPiece.Pursuit }, got);
    }

    [Fact]
    public void AnUnavailablePieceIsPassedOver()
    {
        var offered = new List<SetPiece>();
        Assert.Equal(SetPiece.Pursuit, SetPieces.Next(offered, Both));
        // Gameplay.Hunt off after the first offer: the Pursuit starts a new lap rather than nothing.
        Assert.Equal(SetPiece.Pursuit, SetPieces.Next(offered, new[] { SetPiece.Pursuit }));
        Assert.Equal(SetPiece.Hunt, SetPieces.Next(offered, Both));
        Assert.Null(SetPieces.Next(offered, new SetPiece[0]));
    }

    [Theory]
    [InlineData(2, 60f, 1, 6)]
    [InlineData(3, 70f, 2, 8)]
    [InlineData(4, 80f, 3, 10)]
    [InlineData(9, 90f, 3, 20)]
    public void ThePursuitScalesWithTheTierAhead(int tier, float seconds, int alive, int chasers)
    {
        Assert.Equal(seconds, Pursuit.Seconds(tier));
        Assert.Equal(alive, Pursuit.MaxAlive(tier));
        Assert.Equal(chasers, Pursuit.Chasers(tier));
    }

    [Fact]
    public void NetherWolvesChaseWhenCaptured()
    {
        Assert.Equal("nether_wolves", Pursuit.Family(new HashSet<string> { "wolves", "nether_wolves" }));
        Assert.Equal("wolves", Pursuit.Family(new HashSet<string> { "wolves", "bear" }));
        Assert.Null(Pursuit.Family(new HashSet<string> { "bear" }));
        Assert.All(Pursuit.Families, f => Assert.NotNull(Bestiary.ById(f)));
    }

    [Theory]
    [InlineData(-60f, -150f)]
    [InlineData(-5f, -150f)]
    [InlineData(0f, 150f)]
    [InlineData(55f, 150f)]
    public void AChaserSpawnsBehindOnItsSlotsSide(float slot, float from) => Assert.Equal(from, Pursuit.From(slot));

    [Fact]
    public void EveryPursuitSoundIsPersistent()
    {
        var events = new[] { Pursuit.Bush(1).Event, Pursuit.GroundEvent, Pursuit.StepFallback, Clips.Default[Cue.PursuitPrompt] };
        Assert.All(events, e => Assert.Contains(e, PersistentEvents));
        Assert.All(Pursuit.Families, f => Assert.Contains(Clips.Default[Bestiary.ById(f).Callout], PersistentEvents));
    }

    [Fact]
    public void TheRiverRaidLeadsTheRotationWhenPiratesWereCaptured()
    {
        var offered = new List<SetPiece>();
        var all = new[] { SetPiece.Hunt, SetPiece.Pursuit, SetPiece.RiverRaid };
        var got = Enumerable.Range(0, 4).Select(_ => SetPieces.Next(offered, all)).ToArray();
        Assert.Equal(new SetPiece?[] { SetPiece.RiverRaid, SetPiece.Pursuit, SetPiece.Hunt, SetPiece.RiverRaid }, got);
        Assert.Equal(RiverRaid.Family, RiverRaid.FamilyOf(new HashSet<string> { "wolves", RiverRaid.Family }));
        Assert.Null(RiverRaid.FamilyOf(new HashSet<string> { "wolves" }));
        // 29's pirates are their own family: a raft's boarders, and guests in the human arenas (Deviation 131).
        FamilyDef pirates = Bestiary.ByKey("Enemy_pirate 03|Weapon_Sword_Worn|Armour_Cloth")!;
        Assert.Equal(RiverRaid.Family, pirates.Id);
        Assert.True(pirates.Guest && !pirates.Champion && !pirates.Ranged);
        Assert.Contains("CH03_02_combat_ferry", Bestiary.DefaultSources.Split(','));
    }

    [Theory]
    [InlineData(2, 1, 70f)]
    [InlineData(3, 2, 110f)]
    [InlineData(4, 3, 150f)]
    [InlineData(9, 3, 150f)]
    public void TheRiverRaidScalesWithTheTierAhead(int tier, int rafts, float seconds)
    {
        Assert.Equal(rafts, RiverRaid.Rafts(tier));
        Assert.Equal(seconds, RiverRaid.Seconds(tier));
        var sides = Enumerable.Range(0, rafts).Select(i => RiverRaid.Side(i, -1, tier)).ToArray();
        // One side until the rafts come from both.
        Assert.Equal(tier >= RiverRaid.BothSidesTier && rafts > 1, sides.Distinct().Count() == 2);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ARaftRowsInPanningAndGrowingThenHitsTheFerry(int side)
    {
        float b, d;
        RiverRaid.At(side, 0f, out b, out d);
        Assert.Equal((side * RiverRaid.RowFromDeg, RiverRaid.RowFrom), (b, d));
        RiverRaid.At(side, RiverRaid.RowSeconds, out b, out d);
        Assert.Equal((side * RiverRaid.Abeam, RiverRaid.HitDistance), (b, d));
        Beat[] row = RiverRaid.RowIn(side);
        Beat rowing = row[0];
        Assert.Equal((BeatSource.Moving, 0f, RiverRaid.RowSeconds), (rowing.Source, rowing.StartAt, rowing.MaxSeconds));
        Assert.Equal((side * RiverRaid.Abeam, RiverRaid.HitDistance), (rowing.ToBearing, rowing.ToDistance));
        Assert.Equal(row.Select(x => x.StartAt).OrderBy(x => x), row.Select(x => x.StartAt));   // by StartAt, as WaveRunner.PlayBeats needs
        Assert.Equal((RiverRaid.HitEvent, RiverRaid.RowSeconds), (row[^1].Event, row[^1].StartAt));
        // The archers draw early enough in the row that an arrow gives the full warning (the enemy bow: speed 10).
        RiverRaid.At(side, RiverRaid.FirstShot, out b, out d);
        Assert.True(d >= Fairness.MinReleaseDistance(10f, Barrage.WindUp));
    }

    [Fact]
    public void EveryRiverRaidSoundIsPersistent()
    {
        var events = RiverRaid.RowIn(1).Select(b => b.Event)
            .Concat(new[] { RiverRaid.Board(0f, 1f).Event, RiverRaid.Water(10f).Event, Clips.Default[Cue.RaidPrompt], Clips.Default[Cue.HintBlockArrows],
                            Clips.Default[Bestiary.ById(RiverRaid.Family)!.Callout] });
        Assert.All(events, e => Assert.Contains(e, PersistentEvents));
    }

    [Fact]
    public void RaidLinesFollowTheVoiceGuide()
    {
        foreach (string line in new[] { Phrases.RaidIntro(null), Phrases.PursuitEnd(Phrases.RaidAllDown, 4, 40), Phrases.RaidStopAsk })
        {
            Assert.DoesNotContain(";", line);
            foreach (string sentence in line.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None))
                Assert.True(sentence.Split(' ').Length <= 12, "over 12 words: " + sentence);
        }
        Assert.Equal("The river is clear. 4 kills, 40 copper.", Phrases.PursuitEnd(Phrases.RaidAllDown, 4, 40));
    }

    // MILESTONE-4 Slice 6: the Burning Bakery, third in the spec's order, with 78's Baker.
    [Fact]
    public void TheBakeryComesAfterThePursuitWhenTheBakerWasCaptured()
    {
        var offered = new List<SetPiece>();
        var all = new[] { SetPiece.Hunt, SetPiece.Bakery, SetPiece.Pursuit, SetPiece.RiverRaid };
        var got = Enumerable.Range(0, 5).Select(_ => SetPieces.Next(offered, all)).ToArray();
        Assert.Equal(new SetPiece?[] { SetPiece.RiverRaid, SetPiece.Pursuit, SetPiece.Bakery, SetPiece.Hunt, SetPiece.RiverRaid }, got);
        Assert.Equal(Bakery.Family, Bakery.FamilyOf(new HashSet<string> { "wolves", Bakery.Family }));
        Assert.Null(Bakery.FamilyOf(new HashSet<string> { "wolves" }));
        FamilyDef baker = Bestiary.ByKey("Enemy_baker|Weapon_paddle_Baker|Armour_Heavy_Leather_BAKER")!;
        Assert.Equal(Bakery.Family, baker.Id);
        Assert.False(baker.Guest || baker.Champion || baker.Ranged);
        Assert.Contains("CH05_03g_quest_freebird", Bestiary.DefaultSources.Split(','));
        Assert.Equal("The Baker", Bosses.ById(Bakery.Family)!.Name);
    }

    [Theory]
    [InlineData(2, 1f, 8f, 120f)]
    [InlineData(3, 1.1f, 7f, 135f)]
    [InlineData(6, 1.4f, 4f, 180f)]
    [InlineData(12, 2f, 4f, 180f)]
    public void TheBakerAndFinScaleWithTheTierAhead(int tier, float hpMul, float castGap, float seconds)
    {
        Assert.Equal(hpMul, Bakery.HpMul(tier), 4);
        Assert.Equal(castGap, Bakery.CastGap(tier));
        Assert.Equal(seconds, Bakery.Seconds(tier));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void FinCastsFromTheLeftAndTheRightInTurn(int first)
    {
        float[] bearings = Enumerable.Range(0, 4).Select(i => Bakery.Flank(i, first)).ToArray();
        Assert.Equal(new[] { first * Barrage.FlankDeg, -first * Barrage.FlankDeg, first * Barrage.FlankDeg, -first * Barrage.FlankDeg }, bearings);
    }

    [Fact]
    public void EveryBakerySoundIsPersistent()
    {
        var events = new[] { Cue.FamilyBaker, Cue.HintBaker, Cue.HintFin, Cue.HintAvoidFire, Cue.FireCast }.Select(c => Clips.Default[c])
            .Concat(new[] { "VO_effort_baker_attack", "VO_effort_baker_hitreact", "VO_effort_baker_death" });
        Assert.All(events, e => Assert.Contains(e, PersistentEvents));
        Assert.DoesNotContain("SFX_action_fin_firespell_cast", Clips.Known);   // Fin's own cast is scene 78's bank only
    }

    [Fact]
    public void BakeryLinesFollowTheVoiceGuide()
    {
        foreach (string line in new[] { Phrases.BakeryIntro(null), Phrases.PursuitEnd(Phrases.BakeryWon, 1, 10), Phrases.BakeryStopAsk })
        {
            Assert.DoesNotContain(";", line);
            foreach (string sentence in line.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None))
                Assert.True(sentence.Split(' ').Length <= 12, "over 12 words: " + sentence);
        }
        Assert.Equal("The Baker is down. 1 kill, 10 copper.", Phrases.PursuitEnd(Phrases.BakeryWon, 1, 10));
    }

    // MILESTONE-4 Slice 7: the Shaman duel and the Sleeping camp complete the spec's order.
    [Fact]
    public void TheShamanAndTheCampComeBeforeTheHunt()
    {
        var offered = new List<SetPiece>();
        var all = Enum.GetValues<SetPiece>();
        var got = Enumerable.Range(0, 7).Select(_ => SetPieces.Next(offered, all)).ToArray();
        Assert.Equal(new SetPiece?[] { SetPiece.RiverRaid, SetPiece.Pursuit, SetPiece.Bakery, SetPiece.Shaman, SetPiece.SleepingCamp, SetPiece.Hunt,
                                       SetPiece.RiverRaid }, got);
        Assert.Equal(Bestiary.FireFamily, ShamanDuel.FamilyOf(new HashSet<string> { Bestiary.FireFamily }));
        Assert.Null(ShamanDuel.FamilyOf(new HashSet<string> { "undead" }));
        // 89's camp warriors are their own family, only ever asleep in the camp; its raiders and archers stay out.
        FamilyDef camp = Bestiary.ByKey("Enemy_warrior|Weapon_Sword_Worn|Armour_Leather")!;
        Assert.Equal(SleepingCamp.Family, camp.Id);
        Assert.False(camp.Guest || camp.Champion || camp.Ranged);
        Assert.Equal("archers", Bestiary.ByKey("Enemy_warrior_ranged|Weapon_Sword_Worn|Armour_Leather")!.Id);   // Deviation 132
        Assert.Null(Bestiary.ByKey("Enemy_warrior_ranged MISS|Weapon_Sword_Worn|Armour_Leather"));
        Assert.Null(Bestiary.ByKey("Enemy_warrior|Weapon_Sword_Worn_NO_DAMAGE|Armour_Leather"));
        Assert.Equal(SleepingCamp.Family, SleepingCamp.FamilyOf(new HashSet<string> { SleepingCamp.Family }));
        Assert.Contains("CH06_06_sneak", Bestiary.DefaultSources.Split(','));
    }

    [Theory]
    [InlineData(2, 3, 1, 3f, 3)]
    [InlineData(3, 4, 2, 2.5f, 4)]
    [InlineData(4, 5, 3, 2f, 5)]
    [InlineData(9, 6, 3, 2f, 5)]
    public void TheDuelAndTheCampScaleWithTheTierAhead(int tier, int hits, int risers, float windUp, int sleepers)
    {
        Assert.Equal(hits, ShamanDuel.Hits(tier));
        Assert.Equal(risers, ShamanDuel.Risers(tier));
        Assert.Equal(windUp, ShamanDuel.CastWindUp(tier));
        Assert.Equal(sleepers, SleepingCamp.Sleepers(tier));
        Assert.True(ShamanDuel.Seconds(tier) >= 120f && SleepingCamp.Seconds(tier) >= 120f);
    }

    // The cast's wind-up must leave a turn (two snaps), a full draw and the arrow's flight; the fireball's flight, a step aside.
    [Fact]
    public void TheShamansCastLeavesTimeToTurnAndShoot()
    {
        const float twoSnaps = 0.6f, draw = 1f, flight = 1f;
        Assert.True(ShamanDuel.MinWindUp >= twoSnaps + draw / 2 + flight / 2, "wind-up " + ShamanDuel.MinWindUp);
        Assert.True(ShamanDuel.CastWindUp(99) >= ShamanDuel.MinWindUp);
        Assert.True(ShamanDuel.CastWindUp(2) > Barrage.WindUp);   // longer than a barrage's: the bow has no shield
        Assert.True(Barrage.Fair(6f));   // the shaman's fireball speed
        Assert.True(Fairness.Flight(ShamanDuel.Distance(0f), 6f) >= 1.5f);   // a walk of a metre or more before it lands
        // Every bearing is a 45-degree snap from the start facing, and a hit always moves him.
        Assert.All(ShamanDuel.Bearings, b => Assert.Equal(0f, b % 45f));
        var rng = new Rng(7);
        foreach (float b in ShamanDuel.Bearings)
            for (int i = 0; i < 10; i++) Assert.NotEqual(b, ShamanDuel.Next(b, rng));
        Assert.Equal(10f, ShamanDuel.Distance(0f));
        Assert.Equal(10f, ShamanDuel.Distance(15f));
        Assert.Equal(Volley.MinSpawnDistance, ShamanDuel.Distance(4f));
        Assert.Equal(8f, ShamanDuel.Distance(10f), 3);
    }

    [Fact]
    public void SleepersLieOnDifferentSnapBearings()
    {
        var rng = new Rng(3);
        for (int n = 1; n <= 5; n++)
        {
            float[] b = SleepingCamp.Bearings(n, rng);
            Assert.Equal(n, b.Distinct().Count());
            Assert.All(b, x => Assert.Equal(0f, x % 45f));
            Assert.All(b, x => Assert.InRange(x, -90f, 90f));   // the held-key aim reaches them, no turning
        }
        Assert.Equal(5, SleepingCamp.Bearings(20, rng).Length);
    }

    [Fact]
    public void EveryDuelAndCampSoundIsPersistent()
    {
        var events = new[] { Cue.ShamanPrompt, Cue.HintShaman, Cue.CampPrompt, Cue.FireCast, Cue.FamilyRaiders }.Select(c => Clips.Default[c])
            .Concat(new[] { ShamanDuel.Teleport(0f, 15f).Event, ShamanDuel.Presence(120f).Event, Bestiary.Rise(0f, 1f).Event,
                            // the camp warriors' own stealth voices (their voice sets: captain01/02, raider02/03 generic)
                            "VO_effort_captain01_camp_idle", "VO_effort_captain01_camp_search", "VO_effort_captain01_camp_found",
                            "VO_effort_captain01_camp_discover", "VO_effort_raider02_GENERIC_camp_idle" });
        Assert.All(events, e => Assert.Contains(e, PersistentEvents));
    }

    [Fact]
    public void DuelAndCampLinesFollowTheVoiceGuide()
    {
        foreach (string line in new[] { Phrases.ShamanIntro(null), Phrases.ShamanStopAsk, Phrases.ShamanStatus(41.2f, 2, 4),
                                        Phrases.CampIntro(null), Phrases.CampStopAsk,
                                        Phrases.PursuitEnd(Phrases.ShamanWon, 2, 60), Phrases.PursuitEnd(Phrases.CampWon, 4, 40) })
        {
            Assert.DoesNotContain(";", line);
            foreach (string sentence in line.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None))
                Assert.True(sentence.Split(' ').Length <= 12, "over 12 words: " + sentence);
        }
        Assert.DoesNotContain(";", Phrases.CampIntro(Phrases.BowPieceKeys));
        Assert.Equal("42 seconds left, 2 of 4 hits.", Phrases.ShamanStatus(41.2f, 2, 4));
    }

    [Fact]
    public void PursuitLinesFollowTheVoiceGuide()
    {
        foreach (string line in new[] { Phrases.PursuitIntro(null), Phrases.PursuitEnd(Phrases.PursuitAllDown, 8, 80) })
        {
            Assert.DoesNotContain(";", line);
            foreach (string sentence in line.Split(new[] { ". ", "? ", "! " }, StringSplitOptions.None))
                Assert.True(sentence.Split(' ').Length <= 12, "over 12 words: " + sentence);
        }
        Assert.DoesNotContain(";", Phrases.PursuitIntro(Phrases.PursuitKeys));
        Assert.Equal("Time's up. 1 kill, 10 copper.", Phrases.PursuitEnd(Phrases.HuntTimeUp, 1, 10));
        Assert.Equal("42 seconds left, 3 kills.", Phrases.PursuitStatus(41.2f, 3));
    }
}
