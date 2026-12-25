using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>MILESTONE-3 §3 and §5: the Chaos run's rules and ChaosDirector's events.</summary>
public class ChaosDirectorTests
{
    private static readonly HashSet<string> Captured = Bestiary.All.Select(f => f.Id).ToHashSet();

    private static ChaosCamp Camp(RunAddress at, int hp = 100, bool bow = true) => new()
    {
        At = at, Start = At(1, 1, 1), HpPercent = hp, Bow = bow, Pack = true, Windfall = true, Blessing = true,
    };

    private static IEnumerable<RunAddress> Camps()
    {
        foreach (int t in new[] { 1, 2, 3, 4, 6 })
        for (int r = 1; r <= 5; r++)
        for (int w = 1; w <= 4; w++)
            yield return At(t, r, w);
    }

    [Fact]
    public void ChanceGrowsWithTierAndRoundUpToItsCap()
    {
        Assert.Equal(0.32f, ChaosDirector.Chance(At(1, 2, 2)), 3);
        Assert.Equal(0.40f, ChaosDirector.Chance(At(2, 1, 2)), 3);
        Assert.Equal(0.70f, ChaosDirector.Chance(At(5, 1, 2)), 3);
        Assert.Equal(0.85f, ChaosDirector.Chance(At(9, 5, 2)), 3);
    }

    [Fact]
    public void RollsOnlyBeforeWavesTwoToFourAndNeverAtTheRunsFirstCamp()
    {
        foreach (RunAddress at in Camps())
        {
            var r = new RunState();
            for (ulong seed = 1; seed <= 20; seed++)
                if (at.Wave == 1) Assert.Empty(ChaosDirector.Roll(r, Camp(at), new Rng(seed)));
        }
        Assert.False(ChaosDirector.Rolls(At(2, 3, 2), At(2, 3, 2)));
        Assert.True(ChaosDirector.Rolls(At(2, 3, 3), At(2, 3, 2)));
    }

    [Fact]
    public void NoGatedEventBelowItsTier()
    {
        var r = new RunState();
        foreach (int w in new[] { 2, 3, 4 })
        {
            ChaosCamp first = Camp(At(1, 1, w));   // T1 R1: Beast pack, Broken weapon and Windfall wait for R2
            Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BeastPack, r, first));
            Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BrokenWeapon, r, first));
            Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.Windfall, r, first));
            Assert.True(ChaosDirector.Weight(ChaosEvent.Blessing, r, first) > 0);
            Assert.True(ChaosDirector.Weight(ChaosEvent.BrokenWeapon, r, Camp(At(1, 2, w))) > 0);
            Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.SurpriseVolley, r, Camp(At(2, 2, w), bow: false)));   // no bow in the kit
        }
        Assert.True(ChaosDirector.Weight(ChaosEvent.SurpriseVolley, r, Camp(At(3, 2, 4))) > 0);   // before wave 4 too (the camp clears Bow for a boss)
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BeastPack, r, Camp(At(3, 2, 4))));        // the champion's escorts stay home
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BeastPack, r, Camp(At(3, 2, 2)) with { Pack = false }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.Windfall, r, Camp(At(3, 2, 2)) with { Windfall = false }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.Blessing, r, Camp(At(3, 2, 2)) with { Blessing = false }));
        // §3.3's table: T1, T2, T3, T4+.
        Assert.Equal(20, ChaosDirector.Weight(ChaosEvent.BeastPack, r, Camp(At(2, 1, 2))));
        Assert.Equal(12, ChaosDirector.Weight(ChaosEvent.BeastPack, r, Camp(At(7, 1, 2))));
        Assert.Equal(4, ChaosDirector.Weight(ChaosEvent.SurpriseVolley, r, Camp(At(4, 1, 3))));
    }

    [Fact]
    public void MercyDropsTheBreakAndDoublesTheBlessing()
    {
        var r = new RunState();
        ChaosCamp hurt = Camp(At(2, 2, 2), hp: 34), fine = Camp(At(2, 2, 2), hp: 35);
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BrokenWeapon, r, hurt));
        Assert.Equal(12, ChaosDirector.Weight(ChaosEvent.BrokenWeapon, r, fine));
        Assert.Equal(24, ChaosDirector.Weight(ChaosEvent.Blessing, r, hurt));
        Assert.Equal(12, ChaosDirector.Weight(ChaosEvent.Blessing, r, fine));
        for (ulong seed = 1; seed <= 300; seed++)
            Assert.DoesNotContain(ChaosEvent.BrokenWeapon, ChaosDirector.Roll(new RunState(), hurt, new Rng(seed)));
    }

    [Fact]
    public void NoEventTwiceInARow()
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var r = new RunState();
            var rng = new Rng(seed);
            List<ChaosEvent> last = new();
            foreach (RunAddress at in Camps())
            {
                List<ChaosEvent> fired = ChaosDirector.Roll(r, Camp(at), rng);
                if (fired.Count == 0) continue;
                Assert.Empty(fired.Intersect(last));
                last = fired;
            }
        }
    }

    [Fact]
    public void GearEventsKeepTwoCampsApartAndAWearBreakCounts()
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var r = new RunState();
            var rng = new Rng(seed);
            int lastGear = -100;
            foreach (RunAddress at in Camps())
            {
                if (ChaosDirector.Roll(r, Camp(at), rng).Any(e => ChaosDirector.KindOf(e) == ChaosKind.Gear))
                {
                    int i = ChaosDirector.CampIndex(at);
                    Assert.True(i - lastGear > ChaosDirector.GearGap, $"seed {seed}: gear at {at} after camp {lastGear}");
                    lastGear = i;
                }
            }
        }
        // A wear break at this camp blocks a gear event here and at the next two camps (the camp before wave 1 counts).
        var s = new RunState();
        ChaosDirector.Roll(s, Camp(At(2, 2, 2)) with { GearBlocked = true }, new Rng(1));
        Assert.Equal(ChaosDirector.CampIndex(At(2, 2, 2)), s.ChaosGearAt);
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.Windfall, s, Camp(At(2, 2, 3))));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.BrokenWeapon, s, Camp(At(2, 2, 4))));
        Assert.True(ChaosDirector.Weight(ChaosEvent.BrokenWeapon, s, Camp(At(2, 3, 2))) > 0);
    }

    [Fact]
    public void TwoEventsOnlyFromTierThreeAndThenOneFightAndOneGear()
    {
        bool sawTwo = false;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var r = new RunState();
            var rng = new Rng(seed);
            foreach (RunAddress at in Camps())
            {
                List<ChaosEvent> fired = ChaosDirector.Roll(r, Camp(at), rng);
                Assert.True(fired.Count <= 2);
                if (fired.Count < 2) continue;
                sawTwo = true;
                Assert.True(at.Tier >= ChaosDirector.TwoEventsTier, at.ToString());
                Assert.Equal(new[] { ChaosKind.Fight, ChaosKind.Gear }, fired.Select(ChaosDirector.KindOf).OrderBy(k => k));
            }
        }
        Assert.True(sawTwo);
    }

    [Fact]
    public void EveryEventHasAPersistentSoundAndALine()
    {
        FamilyDef wolves = Bestiary.ById("wolves")!;
        foreach (ChaosEvent e in ChaosDirector.All)
        {
            Cue cue = ChaosDirector.Sound(e, wolves, Gear.Find("Armour_Heavy_Tier_4_PLAYER"));
            Assert.True(PersistentEvents.Contains(Clips.Default[cue]), e + ": " + Clips.Default[cue]);
            string line = Phrases.Chaos(e, "wolves", "war hammer");
            Assert.False(string.IsNullOrWhiteSpace(line));
            Assert.EndsWith(".", line);
            Assert.DoesNotContain(";", line);
        }
        foreach (FamilyDef f in ChaosDirector.Packs(Arenas.Training, Captured, 5))
            Assert.True(PersistentEvents.Contains(Clips.Default[ChaosDirector.Sound(ChaosEvent.BeastPack, f)]), f.Id);
        Assert.Equal("Next wave: wolves.", Phrases.Chaos(ChaosEvent.BeastPack, "wolves"));
        Assert.Equal("Next wave opens with the bow.", Phrases.Chaos(ChaosEvent.SurpriseVolley));
        Assert.Equal("Free: padded armour.", Phrases.Chaos(ChaosEvent.Windfall, "padded armour"));
        Assert.Equal("Free: iron shield.", Phrases.Chaos(ChaosEvent.Windfall, "iron shield"));
        Assert.Equal("Gift. Left heals you, right gives you a second wind.",
                     Phrases.Chaos(ChaosEvent.Blessing, Phrases.Gift(Boon.Heal, 0, false, 0), Phrases.Gift(Boon.SecondWind, 0, false, 0)));
        Assert.Equal("raises your flame sword to tier 3", Phrases.Gift(Boon.Magic, 0, true, 3));
        Assert.Equal("gives you 100 copper", Phrases.Gift(Boon.Copper, 100, false, 0));
        Assert.Equal("100 copper.", Phrases.GiftTaken(Boon.Copper, 100, false, 0));
    }

    [Fact]
    public void EveryChaosPlanKeepsTheCaps()
    {
        foreach (var arena in Arenas.All)
        foreach (RunAddress at in Camps())
        foreach (string? pack in new string?[] { null }.Concat(ChaosDirector.Packs(arena, Captured, at.Tier).Select(f => f.Id)))
        foreach (bool volley in new[] { false, true })
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var chaos = new ChaosWave { On = true, Pack = pack, Volley = volley };
            WavePlan p = WaveRecipe.Plan(arena, at, AllRoles, AllTraits, null, true, new Rng(seed), true, Captured, new List<string>(), chaos);
            var all = p.Opening.Concat(p.Queue).ToList();
            string where = $"{arena.Id} {at} pack {pack} volley {volley} seed {seed}";
            Assert.True(p.Total <= WaveRecipe.MaxTotal, where);
            Assert.True(p.AliveCap <= Escalation.HardMaxAlive, where);
            Assert.True(all.Count(o => o.Role == EnemyRole.Ranged) <= WaveRecipe.MaxRanged, where);
            Assert.True(all.Select(o => Group(o.Family)).Distinct().Count() <= 2, where);   // the home family (null) and one more
            Assert.NotEmpty(p.Opening);
            Assert.Contains(p.Opening, o => o.Role != EnemyRole.Ranged);   // never a lone archer
            if (p.Volley) Assert.All(p.Opening, o => Assert.NotEqual(EnemyRole.Ranged, o.Role));
            if (volley) Assert.True(p.Volley, where);   // a volley the camp announced always comes
            if (volley) Assert.Null(p.OmenId);
            Assert.Equal(p.Queue.Count(o => o.Family != null && !o.Champion), p.GuestCount);
        }
    }

    [Fact]
    public void BeastPackTurnsEveryPlainBasicIntoTheFamily()
    {
        var chaos = new ChaosWave { On = true, Pack = "wolves" };
        WavePlan p = WaveRecipe.Plan(Arenas.Training, At(1, 2, 3), AllRoles, AllTraits, null, true, new Rng(3), false, Captured, null, chaos);
        var all = p.Opening.Concat(p.Queue).ToList();
        Assert.DoesNotContain(all, o => o.Role == EnemyRole.Basic && o.TraitId == null && o.Family == null);
        Assert.Contains(all, o => o.Family == "wolves");
        Assert.Equal("wolves", p.GuestFamily);
        Assert.Equal(p.Queue.Count(o => o.Family != null), p.GuestCount);
    }

    [Fact]
    public void ChaosGuestsComeFromTierOneRoundTwoInAnyArena()
    {
        var chaos = new ChaosWave { On = true };
        bool guests = false;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            Assert.Null(WaveRecipe.Plan(Arenas.Pit, At(1, 1, 2), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos).GuestFamily);
            guests |= WaveRecipe.Plan(Arenas.Pit, At(1, 2, 2), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos).GuestFamily != null;
        }
        Assert.True(guests);   // the Pit takes no guests in a Normal run
    }

    [Fact]
    public void ChaosWaveFourMayBeABossFromTierTwo()
    {
        var chaos = new ChaosWave { On = true };
        int bosses = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            Assert.False(ChaosDirector.Boss(At(1, 2, 4), Captured, new Rng(seed)));
            Assert.False(ChaosDirector.Boss(At(3, 2, 3), Captured, new Rng(seed)));
            Assert.False(ChaosDirector.Boss(At(3, 5, 4), Captured, new Rng(seed)));   // already due: Bosses.Pick has it
            Assert.False(ChaosDirector.Boss(At(3, 2, 4), new HashSet<string>(), new Rng(seed)));   // none captured: never promised
            Assert.NotNull(WaveRecipe.Plan(Arenas.Training, At(2, 5, 4), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos).Boss);
            if (ChaosDirector.Boss(At(3, 2, 4), Captured, new Rng(seed))) bosses++;
            // The camp's roll is the plan's: a boss when it said so, the arena's champion otherwise.
            Assert.NotNull(WaveRecipe.Plan(Arenas.Training, At(3, 2, 4), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos with { Boss = true }).Boss);
            Assert.Null(WaveRecipe.Plan(Arenas.Training, At(3, 2, 4), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos).Boss);
        }
        Assert.InRange(bosses, 60, 120);   // about 45%
        Assert.Equal(0f, ChaosDirector.BossChance(1));
        Assert.Equal(0.30f, ChaosDirector.BossChance(2));
        Assert.Equal(0.45f, ChaosDirector.BossChance(5));
    }

    [Fact]
    public void OneFreeOfferPerArenaInChaosAndARandomArenaEachRound()
    {
        var start = At(1, 1, 1);
        Assert.True(RunRules.OffersGear(At(1, 2, 1), start, false, chaos: true));    // one per arena, at its first camp
        Assert.False(RunRules.OffersGear(start, start, false, chaos: true));
        Assert.False(RunRules.OffersGear(At(3, 2, 2), start, true, chaos: true));
        string[] arenas = Arenas.All.Select(a => a.Scene).ToArray();
        for (ulong seed = 1; seed <= 50; seed++)
            Assert.NotEqual(arenas[1], ChaosDirector.NextArena(arenas, arenas[1], new Rng(seed)));
        Assert.Equal("only", ChaosDirector.NextArena(new[] { "only" }, "only", new Rng(1)));
    }

    [Fact]
    public void WindfallIsOneCostBandUpThenTheNextShield()
    {
        var kit = new Kit("Weapon_Sword_Tier_2_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER");
        var pool = ChaosDirector.WindfallPool(kit);
        Assert.Equal(new[] { 50 }, pool.Where(g => g.Slot == GearSlot.Weapon).Select(g => g.Cost).Distinct());
        Assert.Equal(new[] { 60 }, pool.Where(g => g.Slot == GearSlot.Armour).Select(g => g.Cost).Distinct());
        var top = new Kit("Weapon_Hammer_Tier_6_PLAYER", "Armour_Heavy_Tier_5_PLAYER", "Shield_Wood_Tier_2_PLAYER");
        Assert.Equal(new[] { "Shield_Wood_Tier_3_PLAYER" }, ChaosDirector.WindfallPool(top).Select(g => g.Asset));
        Assert.Empty(ChaosDirector.WindfallPool(top with { Shield = "Shield_Wood_Tier_5_PLAYER" }));
    }

    [Fact]
    public void BlessingOffersTwoDifferentBoonsThatChangeSomething()
    {
        Assert.Equal(new[] { Boon.Heal, Boon.SecondWind, Boon.Magic, Boon.Copper }, ChaosDirector.Boons(50, false, 2, 0));
        Assert.Equal(new[] { Boon.Copper }, ChaosDirector.Boons(100, true, 5, 0));   // too few: no Blessing
        Assert.Null(ChaosDirector.MagicStep(0, 0));   // never a new spell
        Assert.Equal((false, 4), ChaosDirector.MagicStep(5, 3));
        for (ulong seed = 1; seed <= 30; seed++)
        {
            Boon[] two = ChaosDirector.Blessing(ChaosDirector.Boons(50, false, 2, 0), new Rng(seed));
            Assert.Equal(2, two.Distinct().Count());
        }
        Assert.Equal(150, ChaosDirector.Copper(3));
    }

    [Fact]
    public void AChaosGuestNeverLeavesALoneArcherOrDropsAPromisedVolley()
    {
        // Review: T1 R2 wave 2 in a ranged arena is [archer, basic, basic]; a 2-strong guest family took both basics.
        foreach (ArenaDef arena in Arenas.All.Where(a => a.HasRanged))
        foreach (bool volley in new[] { false, true })
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var chaos = new ChaosWave { On = true, Volley = volley };
            WavePlan p = WaveRecipe.Plan(arena, At(1, 2, 2), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null, chaos);
            Assert.Contains(p.Opening, o => o.Role != EnemyRole.Ranged);
            Assert.Equal(volley, p.Volley);
        }
    }

    [Fact]
    public void ThePackAndTheGuestsAreNeverTheArenasOwnFamily()
    {
        Assert.DoesNotContain(ChaosDirector.Packs(Arenas.Wolves, Captured, 5), f => f.Id == "wolves");
        Assert.DoesNotContain(ChaosDirector.Packs(Arenas.Nether, Captured, 5), f => f.Id == "nether_wolves");
        Assert.Contains(ChaosDirector.Packs(Arenas.Training, Captured, 5), f => f.Id == "wolves");
        foreach (ArenaDef arena in Arenas.All)
        foreach (FamilyDef f in ChaosDirector.Packs(arena, Captured, 5))
            Assert.NotEqual(arena.FamilyCallout, f.Callout);
    }

    [Fact]
    public void OnlyEventsThatLandedAreRecorded()
    {
        var r = new RunState();
        ChaosCamp camp = Camp(At(2, 2, 2));
        ChaosDirector.Record(r, camp, new List<ChaosEvent>());   // a Broken weapon with no replacement: nothing heard
        Assert.Equal(ChaosDirector.NoGearYet, r.ChaosGearAt);
        Assert.Empty(r.ChaosLast);
        Assert.True(ChaosDirector.Weight(ChaosEvent.BrokenWeapon, r, Camp(At(2, 2, 3))) > 0);
        ChaosDirector.Record(r, camp, new List<ChaosEvent> { ChaosEvent.Windfall });
        Assert.Equal(ChaosDirector.CampIndex(At(2, 2, 2)), r.ChaosGearAt);
        Assert.Equal(new[] { ChaosEvent.Windfall }, r.ChaosLast);
        ChaosDirector.Record(r, Camp(At(2, 2, 3)), new List<ChaosEvent>());   // a camp with no event keeps the last one's
        Assert.Equal(new[] { ChaosEvent.Windfall }, r.ChaosLast);
    }

    // MILESTONE-4 §3: Rising dead, a fight event of waves 2-3 when the undead were captured.
    [Fact]
    public void RisingDeadIsAFightEventOfWavesTwoAndThree()
    {
        var r = new RunState();
        Assert.Equal(ChaosKind.Fight, ChaosDirector.KindOf(ChaosEvent.RisingDead));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RisingDead, r, Camp(At(2, 1, 2))));   // no undead captured
        Assert.Equal(10, ChaosDirector.Weight(ChaosEvent.RisingDead, r, Camp(At(2, 1, 2)) with { Rising = true }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RisingDead, r, Camp(At(2, 1, 4)) with { Rising = true }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RisingDead, r, Camp(At(1, 1, 2)) with { Rising = true }));
        Assert.Equal("SFX_move_ground_spawn", Clips.Default[ChaosDirector.Sound(ChaosEvent.RisingDead)]);
        Assert.Contains(Bestiary.RiseEvent, PersistentEvents);
        Assert.Equal("Next wave rises from the ground.", Phrases.Chaos(ChaosEvent.RisingDead));
    }

    [Fact]
    public void ARisingWaveIsUndeadAllQueuedAndNeverAVolley()
    {
        foreach (var arena in Arenas.All)
        foreach (RunAddress at in Camps().Where(a => a.Wave == 2 || a.Wave == 3))
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var chaos = new ChaosWave { On = true, Rise = true };
            WavePlan p = WaveRecipe.Plan(arena, at, AllRoles, AllTraits, null, true, new Rng(seed), true, Captured, new List<string>(), chaos);
            string where = $"{arena.Id} {at} seed {seed}";
            Assert.True(p.Rise, where);
            Assert.False(p.Volley, where);
            Assert.All(p.Opening, o => Assert.Null(o.Family));   // risers come up after the briefing, never in the roll call
            var risers = p.Queue.Where(o => o.Family != null).ToList();
            Assert.NotEmpty(risers);
            Assert.All(risers, o => Assert.Equal("undead", Group(o.Family)));
            Assert.True(risers.Count(o => o.Family == "undead_knight") <= 1, where);
            Assert.True(p.Total <= WaveRecipe.MaxTotal, where);
        }
        // No undead captured: a plain Chaos wave, no rise.
        WavePlan plain = WaveRecipe.Plan(Arenas.Training, At(2, 1, 2), AllRoles, AllTraits, null, true, new Rng(1), false,
                                         new HashSet<string> { "wolves" }, null, new ChaosWave { On = true, Rise = true });
        Assert.False(plain.Rise);
        Assert.DoesNotContain(plain.Opening.Concat(plain.Queue), o => o.Family == "undead");
        Beat up = Bestiary.Rise(30f, 2f);
        Assert.Equal((Bestiary.RiseEvent, BeatSource.Point, 30f, 2f), (up.Event, up.Source, up.Bearing, up.Distance));
        Assert.True(up.MaxSeconds <= Bestiary.RiseGap);
    }

    // MILESTONE-4 §3 River ambush (Slice 5): one raft's pirates board as risers rise, on waves 2-3 when pirates were captured.
    [Fact]
    public void ARiverAmbushIsOneRaftOfPiratesBoardingOnWavesTwoAndThree()
    {
        var r = new RunState();
        Assert.Equal(ChaosKind.Fight, ChaosDirector.KindOf(ChaosEvent.RiverAmbush));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RiverAmbush, r, Camp(At(2, 1, 2))));   // no pirates captured
        Assert.Equal(6, ChaosDirector.Weight(ChaosEvent.RiverAmbush, r, Camp(At(2, 1, 2)) with { Boarders = true }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RiverAmbush, r, Camp(At(2, 1, 4)) with { Boarders = true }));
        Assert.Equal(0, ChaosDirector.Weight(ChaosEvent.RiverAmbush, r, Camp(At(1, 1, 2)) with { Boarders = true }));
        Assert.Contains(Clips.Default[ChaosDirector.Sound(ChaosEvent.RiverAmbush)], PersistentEvents);
        Assert.Equal("Next wave: river ambush.", Phrases.Chaos(ChaosEvent.RiverAmbush));
        // Never a pack or a guest: pirates only ever come by raft.
        Assert.DoesNotContain(ChaosDirector.Packs(Arenas.Training, Captured, 5), f => f.Id == RiverRaid.Family);

        int ambushes = 0;
        foreach (var arena in Arenas.All)
        foreach (RunAddress at in Camps().Where(a => a.Wave == 2 || a.Wave == 3))
        for (ulong seed = 1; seed <= 4; seed++)
        {
            WavePlan p = WaveRecipe.Plan(arena, at, AllRoles, AllTraits, null, true, new Rng(seed), true, Captured, new List<string>(),
                                         new ChaosWave { On = true, Board = true });
            string where = $"{arena.Id} {at} seed {seed}";
            if (!p.Rise) continue;   // no plain basic to replace
            ambushes++;
            Assert.True(p.Board, where);
            Assert.False(p.Volley, where);
            Assert.NotEqual(0, p.GuestSide);   // the raft's side
            Assert.All(p.Opening, o => Assert.Null(o.Family));
            var boarders = p.Queue.Where(o => o.Family != null).ToList();
            Assert.InRange(boarders.Count, 1, RiverRaid.PerRaft);
            Assert.All(boarders, o => Assert.Equal(RiverRaid.Family, o.Family));
        }
        Assert.True(ambushes > 0);
        // No pirates captured: a plain Chaos wave.
        WavePlan plain = WaveRecipe.Plan(Arenas.Training, At(2, 1, 2), AllRoles, AllTraits, null, true, new Rng(1), false,
                                         new HashSet<string> { "wolves" }, null, new ChaosWave { On = true, Board = true });
        Assert.False(plain.Rise || plain.Board);
    }
}
