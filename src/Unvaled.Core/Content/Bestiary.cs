using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>A beast or undead family captured from a story scene into the bestiary (NEXT-MILESTONE §1.4).</summary>
    public sealed class FamilyDef
    {
        public string Id, KeyPrefix;
        /// <summary>Spoken: "2 wolves come from the right." / "A bear comes from the left."</summary>
        public string One, Many;
        /// <summary>The Shepherd's callout (GamePlay_VO, persistent).</summary>
        public Cue Callout;
        /// <summary>Joins waves 2-3 from Tier 2 as a group of up to Group.</summary>
        public bool Guest;
        public int Group = 1;
        /// <summary>Only templates holding exactly this melee weapon; null: any. Keeps 74's fast swamp monsters out.</summary>
        public string Weapon;
        /// <summary>May be a middle arena's champion from Tier 2, with the home champion's HP. Boss families are not (MILESTONE-3 §1.5).</summary>
        public bool Champion;
        /// <summary>The last of a group of two or more is this family instead, at its own authored HP (MILESTONE-4 §2: the undead's knight).</summary>
        public string Elite;
        /// <summary>Casts from out of reach on a flank, then walks in (MILESTONE-4 §2: the fire caster): its orders are
        /// Ranged, under the wave's MaxRanged, and it is never a Chaos pack.</summary>
        public bool Ranged;
        /// <summary>Guests (and Chaos packs) only from this tier; 0: the usual rules alone (MILESTONE-4 §3a: the shade is late).</summary>
        public int MinTier;
        /// <summary>
        /// Untouchable while it idles or moves (its _untouchableStates), so it is hurt only in its wind-up and swing and placed
        /// only by its sounds (MILESTONE-4 §3a: the shade). Its template needs the campaign's beacon (a breathing voice and
        /// stepping sounds) or it is rejected, and its wind-ups are raised to <see cref="Fairness.MinElusiveWindUp"/>.
        /// </summary>
        public bool Elusive;
        /// <summary>The template's GameObject name must contain this / must not contain that (Deviation 132: the road's
        /// "_FLEE" deserters; the sneak's "MISS" archers, whose arrows always miss).</summary>
        public string Marker, Except;
        /// <summary>Made a fire caster (TemplateBank: MakeCaster). A Ranged family that is not one is an archer.</summary>
        public bool Caster;
        /// <summary>Deviation 132: the chance it runs off, with the game's own escape, once a blow leaves it at half HP or less.</summary>
        public float Flees;
        /// <summary>The Shepherd's own recorded hint, after the callout in the briefing of the first wave it joins in a run.</summary>
        public Cue? Hint;
    }

    /// <summary>
    /// The families the bestiary keeps, the story scenes it may load them from, and who may guest where. Swamp monsters
    /// are only the Swamp Thing boss, which surfaces in a melee slot instead of walking in (MILESTONE-3 §1.4b).
    /// </summary>
    public static class Bestiary
    {
        public const int GuestMinTier = 2, ChampionMinTier = 2;
        public const float GuestChance = 0.5f, ChampionChance = 0.5f;

        public static readonly FamilyDef[] All =
        {
            // Longer prefixes first: "Enemy_nether_wolf" must not be read as a plain wolf, nor the nether bear as a bear.
            // Deviation 132, every human the story fields: 80's road deserters (their *_FLEE armour has an escape voice) before
            // 89's captains, 15's trappers, 89's axe raiders, captains and archers, 46's bandits and their leader, 72's street fighters and Darko.
            new FamilyDef { Id = "deserters", KeyPrefix = "Enemy_warrior_", Marker = "_FLEE", One = "deserter", Many = "deserters", Callout = Cue.FamilySoldiers, Guest = true, Group = 2, Flees = 0.5f },
            new FamilyDef { Id = "trappers", KeyPrefix = "Enemy_trapper", One = "trapper", Many = "trappers", Callout = Cue.FamilyBandits, Guest = true, Group = 2, Flees = 0.5f },
            new FamilyDef { Id = "raiders", KeyPrefix = "Enemy_raider|", Weapon = "Weapon_Battle_Axe", One = "raider", Many = "raiders", Callout = Cue.FamilyRaiders, Guest = true, Group = 2 },
            new FamilyDef { Id = "captains", KeyPrefix = "Enemy_warrior_captain0", Weapon = "Weapon_Sword_Captain", One = "captain", Many = "captains", Callout = Cue.FamilySoldiers, Guest = true },
            new FamilyDef { Id = "archers", KeyPrefix = "Enemy_warrior_ranged", Except = "MISS", One = "archer", Many = "archers", Callout = Cue.FamilySoldiers, Guest = true, Ranged = true },
            new FamilyDef { Id = "bandit_leader", KeyPrefix = "Enemy_bandit|", One = "bandit leader", Many = "bandit leaders", Callout = Cue.FamilyBandits, Champion = true },
            new FamilyDef { Id = "bandits", KeyPrefix = "Enemy_bandit0", One = "bandit", Many = "bandits", Callout = Cue.FamilyBandits, Guest = true, Group = 2 },
            new FamilyDef { Id = "darko", KeyPrefix = "Enemy_streetfighter03_Darko", One = "Darko", Many = "Darkos", Callout = Cue.FamilyBandits, Champion = true },
            new FamilyDef { Id = "street_fighters", KeyPrefix = "Enemy_streetfighter0", One = "street fighter", Many = "street fighters", Callout = Cue.FamilyBandits, Guest = true, Group = 2 },
            new FamilyDef { Id = "nether_wolves", KeyPrefix = "Enemy_nether_wolf", One = "nether wolf", Many = "nether wolves", Callout = Cue.FamilyNetherWolves, Guest = true, Group = 2 },
            new FamilyDef { Id = "nether_bear", KeyPrefix = "Enemy_nether_bear", One = "nether bear", Many = "nether bears", Callout = Cue.FamilyNetherBear },
            new FamilyDef { Id = "wolves", KeyPrefix = "Enemy_wolf", One = "wolf", Many = "wolves", Callout = Cue.FamilyWolves, Guest = true, Group = 2 },
            new FamilyDef { Id = "bear", KeyPrefix = "Enemy_bear", One = "bear", Many = "bears", Callout = Cue.FamilyBear, Guest = true, Champion = true },
            // The full Guardian only: "Enemy_guardian Easy" (75 HP) stays outside the table, so it is never the boss.
            new FamilyDef { Id = "guardian", KeyPrefix = "Enemy_guardian|", One = "guardian", Many = "guardians", Callout = Cue.FamilyGuardian },
            // MILESTONE-4 §2: the horde alone ("Enemy_undead|Weapon_Undead"); the knight is its elite, the Uncle a boss.
            new FamilyDef { Id = "undead", KeyPrefix = "Enemy_undead|", Weapon = "Weapon_Undead", One = "undead", Many = "undead", Callout = Cue.FamilyUndead, Guest = true, Group = 2, Elite = "undead_knight" },
            new FamilyDef { Id = "undead_knight", KeyPrefix = "Enemy_undead_knight|", Weapon = "Weapon_Undead_Knight", One = "undead knight", Many = "undead knights", Callout = Cue.FamilyUndead },
            new FamilyDef { Id = "undead_uncle", KeyPrefix = "Enemy_undead_uncle|", Weapon = "Weapon_Sword_Undead_uncle", One = "undead uncle", Many = "undead uncles", Callout = Cue.FamilyUndead },
            // MILESTONE-3 §1.3: STAGE01, STAGE02 and FINAL with the 1.0 s wind-up weapon (35); 74's "_fast" ones stay out.
            // MILESTONE-4 §2: 88's "FireAttack" (4 HP, a sword, Weapon_FireBall_Shaman) is a cast emitter in the story; here it
            // is made a caster (TemplateBank: CasterCasts casts, then it walks in). Its callout is its own cast: no Shepherd line names it.
            new FamilyDef { Id = FireFamily, KeyPrefix = "FireAttack|", Weapon = "Weapon_Sword_Worn", One = "fire caster", Many = "fire casters", Callout = Cue.FireCast, Guest = true, Ranged = true, Caster = true },
            // MILESTONE-4 §3a: 73's shade (54 and 62 hold the same one), one at a time as in the story, from Tier 3. Its breathing
            // voice and float steps place it (Armour_Floating; Shade_Movement's own arrays are empty), and arrows cannot hit it.
            new FamilyDef { Id = "shade", KeyPrefix = "Enemy_shade|", Weapon = "Weapon_Shade", One = "shade", Many = "shades", Callout = Cue.FamilyShade,
                            Guest = true, MinTier = 3, Elusive = true, Hint = Cue.HintShade },
            new FamilyDef { Id = "swamp_thing", KeyPrefix = "Enemy_swamp_monster_", Weapon = "Weapon_Swamp_Creature", One = "swamp monster", Many = "swamp monsters", Callout = Cue.FamilyCreatures },
            // MILESTONE-4 §1: 29's pirates (20 HP, a sword and Weapon_Bow, the bandits' voices) board the River raid's rafts, and
            // (Deviations 131, 132) guest in human arenas, never a Chaos pack; 36's two leaders join them, whatever their sword.
            new FamilyDef { Id = RiverRaid.Family, KeyPrefix = "Enemy_pirate", One = "pirate", Many = "pirates", Callout = Cue.FamilyBandits, Guest = true, Group = 2 },
            // MILESTONE-4 Slice 6: 78's Baker (100 HP, a paddle, blocks and counters; his voice is GamePlay_VO) fights only in the
            // Burning Bakery and as a boss; 89's Raider Chief (35 HP, a giant axe) only as Clansman Ridge's champion (ArenaDef.ChampionFamily).
            new FamilyDef { Id = Bakery.Family, KeyPrefix = "Enemy_baker|", Weapon = "Weapon_paddle_Baker", One = "baker", Many = "bakers", Callout = Cue.FamilyBaker },
            new FamilyDef { Id = RaiderChief, KeyPrefix = "Enemy_raider_chief|", Weapon = "Weapon_Giant_Axe", One = "raider chief", Many = "raider chiefs", Callout = Cue.FamilyRaiders },
            // MILESTONE-4 Slice 7: 89's camp warriors (25 HP, a sword, no bow, the raiders' camp voices) only sleep in the Sleeping camp.
            new FamilyDef { Id = SleepingCamp.Family, KeyPrefix = "Enemy_warrior|", Weapon = "Weapon_Sword_Worn", One = "raider", Many = "raiders", Callout = Cue.FamilyRaiders },
        };

        /// <summary>MILESTONE-4 §2: the true Clansman Ridge champion, from 89's sneak.</summary>
        public const string RaiderChief = "raider_chief";

        /// <summary>
        /// Scenes the bestiary may load, in load order. 105 is opt-in (Gameplay.Bestiary): it
        /// only repeats 74's nether wolves and holds the demo menu's narrator prompt (Menu_VO, always loaded).
        /// </summary>
        public static readonly string[] Sources =
        {
            "CH05_02_hunting", "CH05_03a_quest_treasure", "Open_Combat_DEMO", "CH06_05_combat_shaman", "CH04_03a_quest_temple", "CH03_04b_quest_swamp_thing",
            "CH03_02_combat_ferry", "CH05_03g_quest_freebird", "CH06_06_sneak",
            "CH02_03b_quest_trappers", "CH03_04c_quest_sting", "CH03_08b_combat_bandits", "CH05_02_hub_greely", "CH05_05a_path_road",
        };

        /// <summary>53 (the temple) holds the Guardian boss (MILESTONE-3 Slice 5), 35 (the swamp) the Swamp Thing (Slice 8), 88 (the
        /// shaman) the undead, their knight and the Undead Uncle (MILESTONE-4 Slice 1), 29 (the ferry) the pirates (Slice 5), 78 (the
        /// burning bakery) the Baker and 89 (the sneak) the Raider Chief (Slice 6).</summary>
        public const string DefaultSources = SneakDefaultSources + ",CH02_03b_quest_trappers,CH03_04c_quest_sting,CH03_08b_combat_bandits,CH05_02_hub_greely,CH05_05a_path_road";

        /// <summary>The default of MILESTONE-4 Slices 6 and 7, before Deviation 132's humans.</summary>
        public const string SneakDefaultSources = FerryDefaultSources + ",CH05_03g_quest_freebird,CH06_06_sneak";

        /// <summary>The default of MILESTONE-4 Slice 5, before the bakery and the sneak.</summary>
        public const string FerryDefaultSources = ShamanDefaultSources + ",CH03_02_combat_ferry";

        /// <summary>The default of MILESTONE-4 Slices 1 to 4, before the ferry.</summary>
        public const string ShamanDefaultSources = SwampDefaultSources + ",CH06_05_combat_shaman";

        /// <summary>The default of MILESTONE-3 Slice 8, before the shaman.</summary>
        public const string SwampDefaultSources = "CH05_02_hunting,CH05_03a_quest_treasure,CH04_03a_quest_temple,CH03_04b_quest_swamp_thing";

        /// <summary>The default before Slice 5; with Open_Combat_DEMO it is the one before Deviation 74.</summary>
        public const string OldDefaultSources = "CH05_02_hunting,CH05_03a_quest_treasure";

        /// <summary>The default of Slices 5 to 6, before the swamp.</summary>
        public const string TempleDefaultSources = "CH05_02_hunting,CH05_03a_quest_treasure,CH04_03a_quest_temple";

        /// <summary>An earlier default (in any order or spacing) becomes <see cref="DefaultSources"/>; a list the player edited is kept.</summary>
        public static string Migrate(string configured)
        {
            var set = new HashSet<string>((configured ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0), StringComparer.Ordinal);
            string[] old = OldDefaultSources.Split(',');
            return set.SetEquals(old) || set.SetEquals(old.Concat(new[] { "Open_Combat_DEMO" })) || set.SetEquals(TempleDefaultSources.Split(','))
                   || set.SetEquals(SwampDefaultSources.Split(',')) || set.SetEquals(ShamanDefaultSources.Split(',')) || set.SetEquals(FerryDefaultSources.Split(',')) || set.SetEquals(SneakDefaultSources.Split(','))
                ? DefaultSources : configured;
        }

        /// <summary>A family that stands in as another's elite keeps its own authored HP, not the home enemy's.</summary>
        public static bool IsElite(string id) => id != null && All.Any(f => f.Elite == id);

        /// <summary>MILESTONE-4 §3 Rising dead: the family that rises, the persistent sound where each one comes up, and the
        /// least time between two rises, so two never land at once.</summary>
        public const string RisingFamily = "undead", RiseEvent = "SFX_move_ground_spawn";
        public const float RiseGap = 2f;

        /// <summary>A riser coming up where it spawns, in or near a melee slot (its approach is not heard: it has none).</summary>
        public static Beat Rise(float bearing, float distance) =>
            new Beat { Event = RiseEvent, Source = BeatSource.Point, Bearing = bearing, Distance = distance, MaxSeconds = RiseGap };

        /// <summary>MILESTONE-4 §2: the fire caster family, and the casts it makes from out of reach before it walks in to melee
        /// (the story's emitter makes none on its own: its _rangedAttacksBeforeMoveToMelee is 0, so it only casts when scripted).</summary>
        public const string FireFamily = "fire_caster";
        public const int CasterCasts = 3;

        public static FamilyDef ById(string id) => All.FirstOrDefault(f => f.Id == id);

        /// <summary>The family of a template key, or null (not kept).</summary>
        public static FamilyDef ByKey(string key) =>
            key == null ? null : All.FirstOrDefault(f => key.StartsWith(f.KeyPrefix, StringComparison.Ordinal)
                                                         && (f.Weapon == null || key.Split('|').ElementAtOrDefault(1) == f.Weapon)
                                                         && (f.Marker == null || key.Split('|')[0].Contains(f.Marker))
                                                         && (f.Except == null || !key.Split('|')[0].Contains(f.Except)));

        /// <summary>The configured scenes that are known sources, in their table order; unknown names go to errors.</summary>
        public static string[] Scenes(IEnumerable<string> configured, IList<string> errors)
        {
            var wanted = new HashSet<string>(configured ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            foreach (string s in wanted.Where(s => !Sources.Contains(s)))
                errors?.Add("Bestiary: '" + s + "' is not a known bestiary scene");
            return Sources.Where(wanted.Contains).ToArray();
        }

        /// <summary>Guests offered in this arena at this tier whose templates were captured, in a fixed order.</summary>
        public static List<FamilyDef> Guests(ArenaDef arena, ISet<string> captured, int tier) =>
            All.Where(f => f.Guest && tier >= f.MinTier && arena.Guests.Contains(f.Id) && captured != null && captured.Contains(f.Id)).ToList();

        /// <summary>Champion families for this champion wave: Tier 2+, a middle arena that takes guests.</summary>
        public static List<FamilyDef> Champions(ArenaDef arena, RunAddress at, ISet<string> captured) =>
            at.Tier >= ChampionMinTier && at.Round > 1 && at.Round < at.RoundsPerTier && arena.Guests.Length > 0 && captured != null
                ? All.Where(f => f.Champion && captured.Contains(f.Id)).ToList()
                : new List<FamilyDef>();
    }
}
