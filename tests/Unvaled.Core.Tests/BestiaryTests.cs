using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>NEXT-MILESTONE §1.2-1.5: the bestiary's families, guests in waves and beast champions.</summary>
public class BestiaryTests
{
    private static readonly HashSet<string> Captured = Bestiary.All.Select(f => f.Id).ToHashSet();

    private static IEnumerable<(ArenaDef arena, RunAddress at, ulong seed)> Grid()
    {
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 2, 3, 5 })
        for (int r = 1; r <= 5; r++)
        for (int w = 1; w <= 4; w++)
        for (ulong seed = 1; seed <= 16; seed++)
            yield return (arena, At(t, r, w), seed);
    }

    private static WavePlan Plan(ArenaDef a, RunAddress at, ulong seed) =>
        WaveRecipe.Plan(a, at, AllRoles, AllTraits, null, true, new Rng(seed), false, Captured);

    private static IEnumerable<SpawnOrder> Orders(WavePlan p) => p.Opening.Concat(p.Queue);

    [Fact]
    public void EveryCalloutIsPersistent()
    {
        foreach (var f in Bestiary.All)
            Assert.True(PersistentEvents.Contains(Clips.Default[f.Callout]), f.Id + ": " + Clips.Default[f.Callout]);
        Assert.Contains(Clips.Default[Cue.HintHeavy], PersistentEvents);
    }

    [Fact]
    public void SwampMonstersStayOut()
    {
        Assert.Null(Bestiary.ByKey("Enemy_swamp_monster_STAGE01|w|a"));
        Assert.Equal("nether_wolves", Bestiary.ByKey("Enemy_nether_wolf (1)|w|a")!.Id);
        Assert.Equal("nether_bear", Bestiary.ByKey("Enemy_nether_bear|w|a")!.Id);
        Assert.Equal("wolves", Bestiary.ByKey("Enemy_wolf|w|a")!.Id);
        Assert.Equal("bear", Bestiary.ByKey("Enemy_bear|w|a")!.Id);
    }

    // MILESTONE-4 §2: the horde is "Enemy_undead|Weapon_Undead" only; 88's knight and Uncle are their own families.
    [Fact]
    public void TheUndeadFilterKeepsTheKnightAndTheUncleApart()
    {
        Assert.Equal("undead", Bestiary.ByKey("Enemy_undead|Weapon_Undead|Armour_Undead")!.Id);
        Assert.Null(Bestiary.ByKey("Enemy_undead|Weapon_Sword_Worn|Armour_Undead"));
        Assert.Null(Bestiary.ByKey("Enemy_UndeadC1|Weapon_Undead|Armour_Undead"));
        Assert.Equal("undead_knight", Bestiary.ByKey("Enemy_undead_knight|Weapon_Undead_Knight|Armour_Chain")!.Id);
        Assert.Equal("undead_uncle", Bestiary.ByKey("Enemy_undead_uncle|Weapon_Sword_Undead_uncle|Armour_Chain")!.Id);
        Assert.False(Bestiary.ById("undead_knight")!.Guest);
        Assert.False(Bestiary.ById("undead_uncle")!.Guest);
        Assert.True(Bestiary.ById("undead")!.Guest);
        Assert.True(Bestiary.IsElite("undead_knight"));
        Assert.False(Bestiary.IsElite("undead"));
        Assert.False(Bestiary.IsElite(null));
        Assert.Equal("undead knight", Phrases.EnemyName("Enemy_undead_knight|Weapon_Undead_Knight|Armour_Chain", EnemyRole.Basic));
        Assert.Equal("undead", Phrases.EnemyName("Enemy_undead|Weapon_Undead|Armour_Undead", EnemyRole.Basic));
    }

    // MILESTONE-4 §2: an undead group of two or more has its knight last; a group of one has none.
    [Fact]
    public void AnUndeadGroupEndsWithItsKnight()
    {
        bool seen = false;
        foreach (var (a, at, seed) in Grid())
        {
            var guests = Plan(a, at, seed).Queue.Where(o => o.Family != null && !o.Champion).ToList();
            if (guests.Count == 0 || Group(guests[0].Family) != "undead") continue;
            Assert.Equal("undead", guests[0].Family);
            Assert.Equal(guests.Count >= 2 ? "undead_knight" : "undead", guests[^1].Family);
            Assert.Single(guests, o => o.Family == "undead_knight");
            seen |= guests.Count >= 2;
        }
        Assert.True(seen);
        // Without the knight's template the group stays plain.
        var noKnight = new HashSet<string> { "undead" };
        foreach (var (a, at, seed) in Grid().Where(g => g.arena.Guests.Contains("undead")))
            Assert.DoesNotContain(WaveRecipe.Plan(a, at, AllRoles, AllTraits, null, true, new Rng(seed), false, noKnight).Queue, o => o.Family == "undead_knight");
    }

    // MILESTONE-4 §3a: the shade, a late guest placed by the campaign's own sounds.
    [Fact]
    public void TheShadeIsALateElusiveGuestWithItsOwnHint()
    {
        FamilyDef f = Bestiary.ById("shade")!;
        Assert.Same(f, Bestiary.ByKey("Enemy_shade|Weapon_Shade|Armour_Floating"));
        Assert.Null(Bestiary.ByKey("Enemy_shade|Weapon_Sword_Worn|Armour_Floating"));
        Assert.True(f.Guest && f.Elusive && !f.Champion && !f.Ranged && f.Elite == null);
        Assert.Equal(1, f.Group);
        Assert.Equal(3, f.MinTier);
        Assert.True(Volley.Excluded(f.KeyPrefix));
        Assert.All(Bestiary.All.Where(x => x.Id != "shade"), x => Assert.False(x.Elusive || Volley.Excluded(x.KeyPrefix), x.Id));
        Assert.Equal(Cue.HintShade, f.Hint);
        Assert.Contains(Clips.Default[Cue.FamilyShade], PersistentEvents);
        Assert.Contains(Clips.Default[Cue.HintShade], PersistentEvents);
        Assert.Equal("VO_hint_player_shade", Clips.Default[Cue.HintShade]);
        Assert.Equal("Shade.", Phrases.Of(Cue.FamilyShade));
        Assert.Equal("It can only be hurt as it attacks.", Phrases.Of(Cue.HintShade));
        Assert.Equal("shade", Phrases.EnemyName("Enemy_shade|Weapon_Shade|Armour_Floating", EnemyRole.Basic));
        Assert.Contains("shade", Arenas.Wolves.Guests);
        Assert.All(Bestiary.All.Where(x => x.Id != "shade"), x => Assert.Null(x.Hint));
        // Raised, never lowered: the authored 0.5 s becomes 1 s, a longer one stays.
        Assert.Equal(Fairness.MinElusiveWindUp, Fairness.ElusiveWindUp(0.5f));
        Assert.Equal(1.2f, Fairness.ElusiveWindUp(1.2f));
    }

    [Fact]
    public void AShadeGuestsAloneFromTierThreeAndNeverInAVolley()
    {
        bool normal = false, chaos = false;
        foreach (var (a, at, seed) in Grid())
        {
            var shades = Orders(Plan(a, at, seed)).Where(o => o.Family == "shade").ToList();
            if (shades.Count == 0) continue;
            normal = true;
            Assert.True(at.Tier >= 3 && a.Guests.Contains("shade"), $"{a.Id} {at}");
            Assert.Single(shades);
        }
        foreach (var arena in Arenas.All)
        foreach (int t in new[] { 1, 2, 3, 5 })
        {
            Assert.Equal(t >= 3, ChaosDirector.Packs(arena, Captured, t).Any(f => f.Id == "shade"));
            for (int r = 2; r <= 3; r++)
            foreach (int w in new[] { 2, 3 })
            foreach (bool volley in new[] { false, true })
            for (ulong seed = 1; seed <= 32; seed++)
            {
                var p = WaveRecipe.Plan(arena, At(t, r, w), AllRoles, AllTraits, null, true, new Rng(seed), false, Captured, null,
                                        new ChaosWave { On = true, Volley = volley });
                var shades = Orders(p).Where(o => o.Family == "shade").ToList();
                if (shades.Count == 0) continue;
                chaos = true;
                Assert.True(t >= 3 && !p.Volley, $"{arena.Id} T{t} R{r} W{w} volley {volley} seed {seed}");
                Assert.Single(shades);
            }
        }
        Assert.True(normal && chaos);
    }

    // MILESTONE-4 §2, Slice 6: 89's Raider Chief is the Ridge's champion, never a guest, a beast champion or a boss.
    [Fact]
    public void TheRaiderChiefIsTheRidgesOwnChampion()
    {
        FamilyDef chief = Bestiary.ByKey("Enemy_raider_chief|Weapon_Giant_Axe|Armour_Chain")!;
        Assert.Equal(Bestiary.RaiderChief, chief.Id);
        // Deviation 132: 89's axe raiders guest elsewhere, never on the Ridge, whose own they are.
        Assert.Equal("raiders", Bestiary.ByKey("Enemy_raider|Weapon_Battle_Axe|Armour_Chain")!.Id);
        Assert.DoesNotContain("raiders", Arenas.Ridge.Guests);
        Assert.False(chief.Guest || chief.Champion || chief.Ranged);
        Assert.Null(Bosses.ById(chief.Id));
        Assert.Equal(Bestiary.RaiderChief, Arenas.Ridge.ChampionFamily);
        Assert.Single(Arenas.All, a => a.ChampionFamily != null);
        Assert.Contains("CH06_06_sneak", Bestiary.DefaultSources.Split(','));
        Assert.Equal("chief", Phrases.EnemyName("Enemy_raider_chief|Weapon_Giant_Axe|Armour_Chain", EnemyRole.Basic));
    }

    // MILESTONE-4 Slice 6: the Bandit Camp: bandits, the one the story lets shoot as the archer, the plain one as the leader.
    [Fact]
    public void TheBanditCampHasBasicsArchersAndALeader()
    {
        ArenaDef a = Arenas.Bandits;
        Assert.Equal(EnemyRole.Champion, a.RoleFor("Enemy_bandit|Weapon_Sword_Worn|Armour_Leather"));
        Assert.Equal(EnemyRole.Ranged, a.RoleFor("Enemy_bandit03|Weapon_Sword_Worn|Armour_Leather"));
        Assert.Equal(EnemyRole.Basic, a.RoleFor("Enemy_bandit04|Weapon_Sword_Worn|Armour_Leather"));
        Assert.Equal(EnemyRole.Champion, a.RoleFor(a.ChampionKey));
        Assert.True(a.HasRanged && a.RangedShots > 0);
        Assert.DoesNotContain("bandits", a.Guests);   // Deviation 132: other humans guest here, never its own
        Assert.Equal(70, (int)(20 * a.ChampionHpMul));   // the leader: a 20 HP bandit
        Assert.Equal("Bandits.", Phrases.Of(a.FamilyCallout));
        Assert.Same(a, Arenas.ByScene("CH03_08b_combat_bandits"));
    }

    [Fact]
    public void ArenaGuestsAreKnownGuestFamiliesAndCrowdArenasStayHuman()
    {
        foreach (var a in Arenas.All)
            Assert.All(a.Guests, id => Assert.True(Bestiary.ById(id)?.Guest == true, a.Id + ": " + id));
        Assert.All(Arenas.Training.Guests, id => Assert.Contains(id, new[] { RiverRaid.Family, Bestiary.FireFamily, "raiders", "bandits", "trappers", "deserters", "archers", "street_fighters" }));   // humans only
        Assert.Empty(Arenas.Pit.Guests);
    }

    [Fact]
    public void TheDemoIsOptInAndTheTempleSwampAndShamanAreDefault()
    {
        var errors = new List<string>();
        string[] def = Bestiary.Scenes(Bestiary.DefaultSources.Split(','), errors);
        Assert.Empty(errors);
        // The demo (105) holds an always-loaded menu prompt; the temple (53) holds the Guardian boss (MILESTONE-3 Slice 5),
        // the swamp (35) the Swamp Thing (Slice 8), the shaman (88) the undead and the Undead Uncle (MILESTONE-4 Slice 1), the
        // ferry (29) the River raid's pirates (Slice 5), the bakery (78) the Baker and the sneak (89) the Raider Chief (Slice 6).
        Assert.Equal(new[] { "CH05_02_hunting", "CH05_03a_quest_treasure", "CH06_05_combat_shaman", "CH04_03a_quest_temple", "CH03_04b_quest_swamp_thing",
                             "CH03_02_combat_ferry", "CH05_03g_quest_freebird", "CH06_06_sneak",
                             "CH02_03b_quest_trappers", "CH03_04c_quest_sting", "CH03_08b_combat_bandits", "CH05_02_hub_greely", "CH05_05a_path_road" }, def);
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.SneakDefaultSources));   // Deviation 132
        // The unedited Slice 5 default gains the bakery and the sneak, in any order or spacing.
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.FerryDefaultSources));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate("CH03_02_combat_ferry, " + Bestiary.ShamanDefaultSources));
        Assert.StartsWith(Bestiary.FerryDefaultSources + ",", Bestiary.DefaultSources);
        // The unedited Slice 1 to 4 default gains the ferry, in any order or spacing.
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.ShamanDefaultSources));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate("CH06_05_combat_shaman, " + Bestiary.SwampDefaultSources));
        Assert.StartsWith(Bestiary.TempleDefaultSources + ",", Bestiary.DefaultSources);
        Assert.StartsWith(Bestiary.SwampDefaultSources + ",", Bestiary.DefaultSources);
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.TempleDefaultSources));
        // The unedited Slice 8 default gains the shaman, in any order or spacing.
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.SwampDefaultSources));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate("CH03_04b_quest_swamp_thing, CH04_03a_quest_temple,CH05_02_hunting , CH05_03a_quest_treasure"));
        Assert.Equal("CH05_02_hunting,CH04_03a_quest_temple,CH03_04b_quest_swamp_thing",
            Bestiary.Migrate("CH05_02_hunting,CH04_03a_quest_temple,CH03_04b_quest_swamp_thing"));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate("CH04_03a_quest_temple, CH05_02_hunting,CH05_03a_quest_treasure"));
        // An earlier default, in any order or spacing and with or without the demo, moves to the new one; an edited list is kept.
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.OldDefaultSources));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(" CH05_03a_quest_treasure , CH05_02_hunting,"));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate("CH05_02_hunting,CH05_03a_quest_treasure,Open_Combat_DEMO"));
        Assert.Equal(Bestiary.DefaultSources, Bestiary.Migrate(Bestiary.DefaultSources));
        Assert.Equal("CH05_02_hunting", Bestiary.Migrate("CH05_02_hunting"));
        Assert.Equal("", Bestiary.Migrate(""));
        Assert.Equal("CH05_02_hunting,CH05_03a_quest_treasure,CH06_05_combat_shaman",
            Bestiary.Migrate("CH05_02_hunting,CH05_03a_quest_treasure,CH06_05_combat_shaman"));
        Assert.Equal(new[] { "CH06_05_combat_shaman" }, Bestiary.Scenes(new[] { "CH06_05_combat_shaman", "CH07_04_prize" }, errors));
        Assert.Single(errors);
    }

    [Fact]
    public void NoGuestInTierOneAndNeverMoreThanTwoFamilies()
    {
        foreach (var (a, at, seed) in Grid())
        {
            var p = Plan(a, at, seed);
            var families = Orders(p).Select(o => Group(o.Family)).Distinct().ToList();
            Assert.True(families.Count <= 2, $"{a.Id} {at}: {string.Join(",", families)}");
            if (at.Tier == 1 && at.Round == 1) Assert.Null(p.GuestFamily);
        }
    }

    [Fact]
    public void GuestsJoinWavesTwoAndThreeAsOneGroupFromOneSide()
    {
        foreach (var (a, at, seed) in Grid())
        {
            var p = Plan(a, at, seed);
            var guests = Orders(p).Where(o => o.Family != null && !o.Champion).ToList();
            if (guests.Count == 0)
            {
                if (p.Boss == null) Assert.Equal(0, p.GuestSide);   // a boss plan holds the side of its phase-2 adds
                continue;
            }
            Assert.True(at.Wave == 2 || at.Wave == 3);
            Assert.Contains(guests[0].Family, a.Guests);
            var f = Bestiary.ById(guests[0].Family)!;
            Assert.True(guests.Count <= f.Group);
            Assert.Equal(guests, p.Queue.Skip(p.Queue.Length - guests.Count).ToList());   // last in, together
            Assert.Contains(p.GuestSide, new[] { -1, 1 });
            Assert.Equal(guests.Count, p.GuestCount);
        }
    }

    [Fact]
    public void GuestsAreRandomFromTierTwo()
    {
        var plans = Enumerable.Range(1, 40).Select(s => Plan(Arenas.Yard, At(2, 2, 2), (ulong)s)).ToList();
        Assert.Contains(plans, p => p.GuestFamily == "wolves");
        Assert.Contains(plans, p => p.GuestFamily == null);
        Assert.All(plans, p => Assert.Equal(Plan(Arenas.Yard, At(2, 2, 2), 7).Total, p.Total));   // guests replace, never add
    }

    [Fact]
    public void BeastChampionsOnlyFromTierTwoInMiddleArenas()
    {
        bool seen = false;
        foreach (var (a, at, seed) in Grid())
        {
            var champ = Orders(Plan(a, at, seed)).Where(o => o.Champion).ToList();
            foreach (var c in champ.Where(c => c.Family != null && c.Boss == null))
            {
                seen = true;
                Assert.True(at.Tier >= Bestiary.ChampionMinTier && at.Round > 1 && at.Round < at.RoundsPerTier && a.Guests.Length > 0);
                Assert.True(Bestiary.ById(c.Family)!.Champion);
                Assert.Null(c.TraitId);
                // The home champion's multiplier, applied to the home champion's HP: never the beast's story HP.
                Assert.Equal(a.ChampionHpMul * Escalation.ChampionHpMul(at.Tier), c.HpMul, 4);
            }
        }
        Assert.True(seen);
    }

    [Fact]
    public void NoBestiaryMeansThePlansOfBefore()
    {
        foreach (var (a, at, seed) in Grid().Where(g => g.seed == 1))
        {
            var p = WaveRecipe.Plan(a, at, AllRoles, AllTraits, null, true, new Rng(seed));
            Assert.Null(p.GuestFamily);
        }
    }

    [Fact]
    public void GuestLineText()
    {
        Assert.Equal("2 wolves from the right", Phrases.Guests(Bestiary.ById("wolves"), 2, 1));
        Assert.Equal("a bear from the left", Phrases.Guests(Bestiary.ById("bear"), 1, -1));
        Assert.Equal("an undead from the left", Phrases.Guests(Bestiary.ById("undead"), 1, -1));
        Assert.Null(Phrases.Guests(null, 0, 0));
        // The guests are among the later ones, not a second group.
        var opening = new[] { ("warrior", -60f), ("captain", 60f) };
        Assert.Equal("4 in all. 2 here now: warrior front left, captain front right. 2 more on the way: 2 wolves from the right.",
                     Phrases.Enemies(4, opening, "2 wolves from the right", 2));
        Assert.Equal("5 in all. 2 here now: warrior front left, captain front right. 1 more on the way, then 2 wolves from the right.",
                     Phrases.Enemies(5, opening, "2 wolves from the right", 2));
        Assert.Equal("4 enemies, among them a bear from the left.", Phrases.Enemies(4, null!, "a bear from the left", 1));
        Assert.Equal("Wolves.", Phrases.Of(Cue.FamilyWolves));
        Assert.Equal("Nether bear.", Phrases.Of(Cue.FamilyNetherBear));
        Assert.Equal("This one's tough. Go heavy.", Phrases.Of(Cue.HintHeavy));
    }

    [Fact]
    public void SideLimitedBearingsStayOnTheirSide()
    {
        var rng = new Rng(3);
        foreach (bool volley in new[] { false, true })
        foreach (bool surrounded in new[] { false, true })
        for (int i = 0; i < 20; i++)
        {
            Assert.True(SpawnRing.Next(new[] { 60f }, surrounded, rng, volley, 1) > 0f);
            Assert.True(SpawnRing.Next(new[] { -60f }, surrounded, rng, volley, -1) < 0f);
            // "From the left" is never behind left: Surrounded's ±130 is not a guest bearing.
            Assert.True(Math.Abs(SpawnRing.Next(null, surrounded, rng, volley, -1)) < 115f);
        }
    }

    // MILESTONE-3 §1: the boss frame.
    [Fact]
    public void BossesEndEveryTierFromTierTwoAtTheirOwnHp()
    {
        foreach (var (a, at, seed) in Grid())
        {
            var p = Plan(a, at, seed);
            if (!Bosses.Due(at))
            {
                Assert.Null(p.Boss);
                continue;
            }
            var boss = Orders(p).First(o => o.Champion);
            BossDef def = Bosses.ById(boss.Boss)!;
            Assert.NotNull(def);
            // One champion, a staged boss's every body (Slice 8), or from Tier 3 sometimes a pair (BossPairTests).
            bool pair = Orders(p).Count(o => o.Boss != null && o.Boss != boss.Boss) > 0;
            Assert.Equal(def.Staged ? def.Stages.Length : pair ? 2 : 1, Orders(p).Count(o => o.Champion));
            if (at.Tier == 2) Assert.Equal("guardian", boss.Boss);
            Assert.Equal(boss.Boss, boss.Family);
            // Its own authored HP (the Spawner gets no home HP) times the champion scale only, never the arena's champion multiplier.
            Assert.Equal(Escalation.ChampionHpMul(at.Tier) * (pair ? WaveRecipe.PairHpMul : 1f), boss.HpMul, 4);
            Assert.Null(boss.TraitId);
            if (!def.Staged) Assert.Contains(p.GuestSide, new[] { -1, 1 });
            Assert.Equal(0, p.GuestCount);
            Assert.True(p.Total <= WaveRecipe.MaxTotal);
        }
        Assert.False(Bosses.Due(At(1, 5, 4)));
        Assert.False(Bosses.Due(At(2, 4, 4)));
        Assert.False(Bosses.Due(At(2, 5, 3)));
        Assert.True(Bosses.Due(At(2, 5, 4)));
    }

    [Fact]
    public void BossFamiliesLeaveTheMiddleChampionPool()
    {
        Assert.Equal(2, Bestiary.ChampionMinTier);
        Assert.All(Bosses.All, b => Assert.False(Bestiary.ById(b.Id)!.Champion, b.Id));
        Assert.False(Bestiary.ById("guardian")!.Champion);
        Assert.True(Bestiary.ById("bear")!.Champion);
        Assert.Equal(new[] { "bandit_leader", "darko", "bear" }, Bestiary.Champions(Arenas.Yard, At(2, 3, 4), Captured).Select(f => f.Id));
    }

    [Fact]
    public void NoBossWithoutItsTemplateAndNoRepeatUntilThePoolRunsOut()
    {
        var at = At(2, 5, 4);
        Assert.Null(WaveRecipe.Plan(Arenas.Pit, at, AllRoles, AllTraits, null, true, new Rng(1), false, new HashSet<string> { "wolves" }).Boss);
        Assert.Null(Bosses.Pick(at, new Rng(1), null, null));
        // §1.5: Tier 2 takes the Guardian, or the Nether Bear if 53 wasn't captured.
        Assert.Equal("guardian", Bosses.Pick(at, new Rng(1), new List<string>(), Captured)!.Id);
        Assert.Equal("nether_bear", Bosses.Pick(at, new Rng(1), new List<string>(), new HashSet<string> { "nether_bear" })!.Id);
        // Every boss used: the pool refills rather than leave the tier without one, never the last one fought.
        Assert.Equal("guardian", Bosses.Pick(at, new Rng(1), new List<string> { "guardian", "nether_bear", "swamp_thing", "undead_uncle", "baker" }, Captured)!.Id);
        Assert.Equal("swamp_thing", Bosses.Pick(At(3, 5, 4), new Rng(1), new List<string> { "nether_bear", "guardian", "undead_uncle", "baker" }, Captured)!.Id);
        // MILESTONE-4: the Undead Uncle joins the pool from Tier 2, then the Baker (Slice 6), last in preference order.
        Assert.Equal("undead_uncle", Bosses.Pick(at, new Rng(1), new List<string> { "guardian", "nether_bear", "swamp_thing" }, Captured)!.Id);
        Assert.Equal("undead_uncle", Bosses.Pick(at, new Rng(1), new List<string>(), new HashSet<string> { "undead_uncle" })!.Id);
        Assert.Equal("baker", Bosses.Pick(at, new Rng(1), new List<string> { "guardian", "nether_bear", "swamp_thing", "undead_uncle" }, Captured)!.Id);
        Assert.Equal("baker", Bosses.Pick(at, new Rng(1), new List<string>(), new HashSet<string> { "baker" })!.Id);
        Assert.Null(Bosses.ById("baker")!.Adds);   // a mini-boss: no Fin in an arena, nobody called
        foreach (var b in Bosses.All)
        {
            Assert.NotNull(Bestiary.ById(b.Id));
            Assert.True(PersistentEvents.Contains(Clips.Default[b.Hint]), b.Id + ": " + Clips.Default[b.Hint]);
            Assert.NotNull(Phrases.Of(b.Hint));
            if (b.Adds != null) Assert.NotNull(Bestiary.ById(b.Adds));
        }
    }

    [Fact]
    public void TierTwoTakesTheFirstBossAndARefillNeverRepeatsTheLastOne()
    {
        var a = new BossDef { Id = "a" };
        var b = new BossDef { Id = "b" };
        var pool = new List<BossDef> { a, b };
        for (ulong seed = 1; seed <= 20; seed++)
        {
            Assert.Same(a, Bosses.Choose(pool, 2, new Rng(seed), new List<string>()));
            Assert.Same(b, Bosses.Choose(pool, 2, new Rng(seed), new List<string> { "a" }));
            Assert.Same(b, Bosses.Choose(pool, 3, new Rng(seed), new List<string> { "a" }));
            Assert.Same(a, Bosses.Choose(pool, 4, new Rng(seed), new List<string> { "a", "b" }));
            Assert.Same(a, Bosses.Choose(new List<BossDef> { a }, 3, new Rng(seed), new List<string> { "a" }));
        }
    }

    [Fact]
    public void ABossPhaseTwoCallsItsAddsAndOthersOneHomeEscort()
    {
        var at = At(2, 5, 4);
        var adds = WaveRecipe.PhaseTwo(at, AllRoles, "nether_bear", Captured);
        Assert.Equal(2, adds.Length);
        Assert.All(adds, o => { Assert.Equal("nether_wolves", o.Family); Assert.False(o.Champion); Assert.Null(o.Boss); });
        Assert.Equal(WaveRecipe.Escort(at, AllRoles).HpMul, adds[0].HpMul, 4);
        // No add family captured, or a plain champion: the home escort, as before.
        Assert.Null(Assert.Single(WaveRecipe.PhaseTwo(at, AllRoles, "nether_bear", new HashSet<string> { "nether_bear" })).Family);
        Assert.Null(Assert.Single(WaveRecipe.PhaseTwo(at, AllRoles, null, Captured)).Family);
        // §1.3: the Guardian calls no one.
        Assert.Empty(WaveRecipe.PhaseTwo(at, AllRoles, "guardian", Captured));
        // MILESTONE-4: the Undead Uncle calls two undead, plain ones.
        Assert.All(WaveRecipe.PhaseTwo(at, AllRoles, "undead_uncle", Captured), o => Assert.Equal("undead", o.Family));
        Assert.Equal(2, WaveRecipe.PhaseTwo(at, AllRoles, "undead_uncle", Captured).Length);
    }

    [Theory]
    [InlineData("Weapon_Hammer_General")]
    [InlineData("Weapon_Guardian")]
    public void ASideSwipeHasTheStorysOwnSoundForEachSide(string weapon)
    {
        string left = Bosses.SwipeSound(weapon, true), right = Bosses.SwipeSound(weapon, false);
        Assert.EndsWith("left_to_right", left);
        Assert.EndsWith("right_to_left", right);
        Assert.Contains(left, PersistentEvents);   // any arena can play it, not only its story scene
        Assert.Contains(right, PersistentEvents);
        Assert.Null(Bosses.SwipeSound("Weapon_Sword_Worn", true));
    }

    [Fact]
    public void OnlyTheFullGuardianAndTheGeneralAreSideSwipers()
    {
        Assert.True(Bosses.SideSwiper("Enemy_guardian|Weapon_Guardian|Armour_Guardian"));
        Assert.True(Bosses.SideSwiper("Enemy_general|Weapon_Hammer_General|Armour_Plate"));
        Assert.False(Bosses.SideSwiper("Enemy_guardian Easy|Weapon_Guardian|Armour_Guardian"));
        Assert.False(Bosses.SideSwiper("Enemy_nether_bear|w|a"));
        Assert.False(Bosses.SideSwiper(null));
        Assert.Equal("guardian", Bestiary.ByKey("Enemy_guardian|Weapon_Guardian|Armour_Guardian")!.Id);
        // The Easy guardian is in no family, so it can never be fought as the boss (Deviation 104).
        Assert.Null(Bestiary.ByKey("Enemy_guardian Easy|Weapon_Guardian|Armour_Guardian"));
    }

    // MILESTONE-3 §1.3, §1.4b-c and Slice 8: the Swamp Thing.
    [Fact]
    public void TheSwampThingComesInThreeStagesOneAtATime()
    {
        var at = At(3, 5, 4);
        var p = WaveRecipe.Plan(Arenas.Pit, at, AllRoles, AllTraits, null, true, new Rng(1), false, Captured,
                                new List<string> { "guardian", "nether_bear", "undead_uncle", "baker" });
        Assert.Equal("swamp_thing", p.Boss);
        Assert.Equal(1, p.AliveCap);
        Assert.Equal(new[] { 0, 1, 2 }, Orders(p).Select(o => o.Stage));
        Assert.Single(p.Opening);
        Assert.All(Orders(p), o =>
        {
            Assert.True(o.Champion);
            Assert.Equal("swamp_thing", o.Boss);
            Assert.Equal("swamp_thing", o.Family);
            Assert.Equal(Escalation.ChampionHpMul(3), o.HpMul, 4);
        });
        Assert.Equal(0, p.GuestCount);
        Assert.Equal(0, p.GuestSide);
        // The stages are its phases: no adds, and the fixed stage HP stands in for its authored 15.
        Assert.Empty(WaveRecipe.PhaseTwo(at, AllRoles, "swamp_thing", Captured));
        Assert.Equal(40, Bosses.ById("swamp_thing")!.StageHp);
    }

    [Fact]
    public void OnlyTheSlowSwampBodiesAreTheSwampThing()
    {
        foreach (string stage in Bosses.ById("swamp_thing")!.Stages)
        {
            Assert.Equal("swamp_thing", Bestiary.ByKey(stage + "|Weapon_Swamp_Creature|Armour_SwampCreature")!.Id);
            // 74's 0.6 s wind-ups never (MILESTONE-3 §1.3).
            Assert.Null(Bestiary.ByKey(stage + "|Weapon_Swamp_Creature_fast|Armour_SwampCreature"));
        }
        Assert.Null(Bestiary.ByKey("Enemy_swamp_monster01|Weapon_Swamp_Creature_fast|Armour_SwampCreature"));
        Assert.Equal("swamp monster", Phrases.EnemyName("Enemy_swamp_monster_FINAL|Weapon_Swamp_Creature|Armour_SwampCreature", EnemyRole.Champion));
        Assert.False(Bestiary.ById("swamp_thing")!.Guest);
        Assert.False(Bestiary.ById("swamp_thing")!.Champion);
    }

    [Fact]
    public void TheSwampThingDivesSwimsAndSurfacesSomewhereElse()
    {
        Beat[] dive = Bosses.Dive(-60f, 2f, 60f, 2f);
        Assert.Equal(new[] { Bosses.DiveEvent, Bosses.SwimEvent }, dive.Select(b => b.Event));
        Assert.Equal(BeatSource.Point, dive[0].Source);
        Assert.Equal(BeatSource.Moving, dive[1].Source);
        Assert.Equal((-60f, 60f), (dive[1].Bearing, dive[1].ToBearing));
        // About 2.5 s with the surface (§1.4c); any interlude stays at 3 s or less (§0).
        Assert.True(dive.Max(b => b.End) <= Bosses.SurfaceAt + 0.01f);
        Assert.InRange(Bosses.SurfaceAt + 0.5f, 2f, 3f);
        Beat up = Bosses.Surface(60f, 2f);
        Assert.Equal(Bosses.SurfaceEvent, up.Event);
        foreach (string ev in new[] { Bosses.DiveEvent, Bosses.SwimEvent, Bosses.SurfaceEvent }) Assert.Contains(ev, PersistentEvents);
        for (ulong seed = 1; seed <= 20; seed++)
        for (int from = 0; from <= 3; from++)
        {
            int next = Bosses.NextSlot(from, new Rng(seed));
            Assert.InRange(next, 1, 3);
            Assert.NotEqual(from, next);
        }
    }

    [Fact]
    public void TheSwampThingNeedsEveryBody()
    {
        BossDef swamp = Bosses.ById("swamp_thing");
        string[] all = swamp.Stages.Select(s => s + "|Weapon_Swamp_Creature|-").ToArray();
        Assert.Empty(Bosses.MissingStages(swamp, all));
        // "_STAGE01" is not "_STAGE01x": the key's name ends at the bar.
        Assert.Equal(new[] { "Enemy_swamp_monster_FINAL" },
            Bosses.MissingStages(swamp, all.Take(2).Append("Enemy_swamp_monster_FINALx|Weapon_Swamp_Creature|-")));
        Assert.Empty(Bosses.MissingStages(Bosses.ById("guardian"), new string[0]));
        Assert.Empty(Bosses.MissingStages(null, new string[0]));
    }

    [Fact]
    public void BossLinesAndReward()
    {
        Assert.Equal(165, Rewards.RoundClear(2, false) + Rewards.BossBonus(2, false));
        Assert.Equal("The Nether Bear is down. 165 copper.", Phrases.BossDown(Bosses.ById("nether_bear")!.Name, 165));
        Assert.Equal("Boss next.", Phrases.Ready(4, 4, boss: true));
        Assert.Equal("The Nether Bear. Light hits won't crit it. Go heavy, and don't trust your block.", Phrases.Of(Cue.HintNetherBear));
        Assert.Equal("The Guardian. It never blocks, and heavy hits always crit. Don't block the slam.", Phrases.Of(Cue.HintGuardian));
        Assert.Equal("VO_hint_player_guardian", Clips.Default[Cue.HintGuardian]);
        Assert.Equal("The Guardian is down. 165 copper.", Phrases.BossDown(Bosses.ById("guardian")!.Name, 165));
        Assert.Equal("The Swamp Thing. Something big's in the water. It comes up three times. When it drags you under, swing to break free.",
                     Phrases.Of(Cue.HintSwampThing));
        Assert.Equal("VO_hint_player_swampthing", Clips.Default[Cue.HintSwampThing]);
        Assert.Equal("The Swamp Thing is down. 165 copper.", Phrases.BossDown(Bosses.ById("swamp_thing")!.Name, 165));
        Assert.Equal("The Undead Uncle. He always blocks. Go heavy.", Phrases.Of(Cue.HintUndead));
        Assert.Equal("VO_hint_player_undead", Clips.Default[Cue.HintUndead]);
        Assert.Equal("The Undead Uncle is down. 165 copper.", Phrases.BossDown(Bosses.ById("undead_uncle")!.Name, 165));
        for (int t = 1; t <= 12; t++) Assert.Equal(0, Rewards.BossBonus(t, t % 2 == 0) % 5);
    }

    // Deviation 132: every human the story fields, by its scene's GameObject name; the road's deserters and the trappers flee.
    [Theory]
    [InlineData("Enemy_warrior_captain01_FLEE|Weapon_Sword_Captain|Armour_Chain_FLEE", "deserters", "captain", true)]
    [InlineData("Enemy_warrior_knight _FLEE|Weapon_Sword_and_Shield|Armour_Plate_FLEE", "deserters", "knight", true)]
    [InlineData("Enemy_warrior_duel_wield_FLEE|Weapon_Sword_Worn|Armour_Leather_FLEE", "deserters", "dual-wielder", true)]
    [InlineData("Enemy_trapper02|Weapon_Sword_Worn|Armour_Leather_flee", "trappers", "trapper", true)]
    [InlineData("Enemy_warrior_captain02|Weapon_Sword_Captain|Armour_Chain_Horseback", "captains", "captain", false)]
    [InlineData("Enemy_warrior_ranged HIT|Weapon_Sword_Worn|Armour_Leather", "archers", "archer", false)]
    [InlineData("Enemy_bandit04|Weapon_Sword_Worn|Armour_Leather", "bandits", "bandit", false)]
    [InlineData("Enemy_bandit|Weapon_Sword_Worn|Armour_Leather", "bandit_leader", "bandit", false)]
    [InlineData("Enemy_streetfighter01|Weapon_Sword_Bandit_elite|Armour_Cloth", "street_fighters", "street fighter", false)]
    [InlineData("Enemy_streetfighter03_Darko|Weapon_Sword_Worn|Armour_Plate_Darko", "darko", "Darko", false)]
    [InlineData("Enemy_pirate_leader01|Weapon_Sword_Pirate|Armour_Cloth", RiverRaid.Family, "pirate leader", false)]
    public void EveryStoryHumanHasAFamily(string key, string family, string name, bool flees)
    {
        FamilyDef f = Bestiary.ByKey(key)!;
        Assert.Equal(family, f.Id);
        Assert.Equal(name, Phrases.EnemyName(key, EnemyRole.Basic));
        Assert.Equal(flees, f.Flees > 0f);
        Assert.False(f.Caster);
    }
}
