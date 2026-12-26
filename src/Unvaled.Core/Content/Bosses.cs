using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>A bestiary template fought as a tier's last champion (MILESTONE-3 §1).</summary>
    public sealed class BossDef
    {
        /// <summary>Also its bestiary family id (Bestiary.All), whose template it spawns with its own authored HP.</summary>
        public string Id;
        /// <summary>Spoken as written: "The Nether Bear's down!"</summary>
        public string Name;
        /// <summary>Its own hint clip in the briefing's champion slot; Phrases.Of gives the line said with it.</summary>
        public Cue Hint;
        /// <summary>The bestiary family its phase 2 calls, from one side; the home escort when it was not captured; null: none.</summary>
        public string Adds;
        public int AddCount;
        public int MinTier = 2;
        /// <summary>
        /// A staged boss (MILESTONE-3 §1.4c): the template names of its bodies, fought one at a time (SpawnOrder.Stage),
        /// each surfacing in a melee slot; null: one body. The stages are its phases, so it has no phase 2.
        /// </summary>
        public string[] Stages;
        /// <summary>Each stage's HP before the tier's champion scale, in place of the authored HP; 0: authored.</summary>
        public int StageHp;

        public bool Staged => Stages != null;
    }

    /// <summary>MILESTONE-3 §1.5: from Tier 2 the last round's champion is a boss, no repeat until the pool runs out.</summary>
    public static class Bosses
    {
        /// <summary>In preference order: Tier 2 takes the first one available, the Guardian, else the Nether Bear.</summary>
        public static readonly BossDef[] All =
        {
            // §1.3: the full Guardian (the guardian family holds no "Enemy_guardian Easy": Bestiary); no adds.
            new BossDef { Id = "guardian", Name = "The Guardian", Hint = Cue.HintGuardian },
            new BossDef { Id = "nether_bear", Name = "The Nether Bear", Hint = Cue.HintNetherBear, Adds = "nether_wolves", AddCount = 2 },
            // §1.3 and §6.1: the lake monster. Its authored 15 HP is too short and the home 150 too long: 40 a stage [G].
            new BossDef
            {
                Id = "swamp_thing", Name = "The Swamp Thing", Hint = Cue.HintSwampThing, StageHp = 40,
                Stages = new[] { "Enemy_swamp_monster_STAGE01", "Enemy_swamp_monster_STAGE02", "Enemy_swamp_monster_FINAL" },
            },
            // MILESTONE-4 §2: 88's Uncle at his authored 90 HP, always blocking; his voice lines are in GamePlay_VO. Undead adds.
            new BossDef { Id = "undead_uncle", Name = "The Undead Uncle", Hint = Cue.HintUndead, Adds = "undead", AddCount = 2 },
            // MILESTONE-4 §3: 78's Baker as a mini-boss, at his authored 100 HP, alone (no Fin in an arena), last in preference order.
            new BossDef { Id = Bakery.Family, Name = "The Baker", Hint = Cue.HintBaker },
        };

        /// <summary>§1.4c: between stages, about 2.5 s and no speech: the dive where the last went down, the swim, the surface.</summary>
        public const string DiveEvent = "SFX_move_swamp_creature_dive", SwimEvent = "SFX_move_swamp_creature_swim",
                            SurfaceEvent = "SFX_move_swamp_creature_surface";
        /// <summary>Struggle: its grab, a swing landing on it, and the player's gasp coming up (all GamePlay banks).</summary>
        public const string PullUnderEvent = "SFX_move_swamp_creature_pull_under", HeldHitEvent = "SFX_effort_swamp_creature_hitreact",
                            ResurfaceEvent = "VO_effort_player_resurface";

        public static Beat PullUnder() => new Beat { Event = PullUnderEvent, Source = BeatSource.Narrator, MaxSeconds = 3f };

        /// <summary>A swing lands on what holds the player, just ahead.</summary>
        public static Beat HeldHit() => new Beat { Event = HeldHitEvent, Source = BeatSource.Point, Bearing = 0f, Distance = 0.8f, MaxSeconds = 2f };

        public static Beat Resurface() => new Beat { Event = ResurfaceEvent, Source = BeatSource.Narrator, MaxSeconds = 3f };

        /// <summary>Seconds from the dive to the swim, and to the next stage surfacing [G].</summary>
        public const float SwimAt = 0.8f, SurfaceAt = 2f;
        private const float SurfaceSeconds = 2f;

        /// <summary>The dive at the last stage, then the swim to where the next surfaces. Bearings from the player's facing.</summary>
        public static Beat[] Dive(float fromBearing, float fromDistance, float toBearing, float toDistance) => new[]
        {
            new Beat { Event = DiveEvent, Source = BeatSource.Point, Bearing = fromBearing, Distance = fromDistance, MaxSeconds = SwimAt + 0.5f },
            new Beat
            {
                Event = SwimEvent, Source = BeatSource.Moving, Bearing = fromBearing, Distance = fromDistance,
                ToBearing = toBearing, ToDistance = toDistance, StartAt = SwimAt, MaxSeconds = SurfaceAt - SwimAt,
            },
        };

        /// <summary>A stage coming up where it spawns (its approach is silent, §1.4b).</summary>
        public static Beat Surface(float bearing, float distance) =>
            new Beat { Event = SurfaceEvent, Source = BeatSource.Point, Bearing = bearing, Distance = distance, MaxSeconds = SurfaceSeconds };

        /// <summary>The melee slot (CombatManager.eSlot: 1 left, 2 centre, 3 right) the next stage surfaces in: never <paramref name="from"/>.</summary>
        public static int NextSlot(int from, Rng rng)
        {
            var slots = new List<int> { 1, 2, 3 };
            slots.Remove(from);
            return rng.Pick(slots);
        }

        public static BossDef ById(string id) => All.FirstOrDefault(b => b.Id == id);

        /// <summary>
        /// The stages of <paramref name="b"/> with no template among <paramref name="keys"/> ("name|weapon|armour"): a staged
        /// boss is captured only with none missing, so a lost body never becomes a copy of another. Empty for a one-body boss.
        /// </summary>
        public static List<string> MissingStages(BossDef b, IEnumerable<string> keys) =>
            b?.Staged == true ? b.Stages.Where(s => !keys.Any(k => k.StartsWith(s + "|", StringComparison.Ordinal))).ToList() : new List<string>();

        /// <summary>
        /// The enemies whose authored side swipes have no swing sound of their own (the BossCombo slot is empty), by
        /// template name: they swipe with <see cref="SwipeSound"/>, and only with Gameplay.SideSwipes.
        /// </summary>
        public static readonly string[] SideSwipers = { "Enemy_guardian", "Enemy_general" };

        /// <summary>A template key ("name|weapon|armour") of a side swiper; the Easy guardian is not one.</summary>
        public static bool SideSwiper(string key) => key != null && SideSwipers.Contains(key.Split('|')[0]);

        /// <summary>
        /// Deviation 147: the sound the story plays over a side-swipe combo, by the swiper's weapon; null: none. One event
        /// holds the wind-ups and the swings, each from its side: the Guardian's swing 1.0 s in, the General's two 1.0 and
        /// 2.7 s in. That is the game's own timing (wind-up 1.0 s, swing 0.8 s), so the wind-up must stay as authored.
        /// </summary>
        public static string SwipeSound(string weapon, bool fromLeft) =>
            weapon == "Weapon_Hammer_General" ? "SFX_combat_attack_swipe_plate_" + (fromLeft ? "left_to_right" : "right_to_left")
            : weapon == "Weapon_Guardian" ? "SFX_effort_guardian_attack_swipe_" + (fromLeft ? "left_to_right" : "right_to_left")
            : null;

        /// <summary>The tier's last champion wave, from Tier 2.</summary>
        public static bool Due(RunAddress at) => at.Tier >= 2 && at.IsChampionWave && at.Round == at.RoundsPerTier;

        /// <summary>The bosses this wave may take: due, of its tier and captured. Empty: the arena's own champion.</summary>
        public static List<BossDef> Available(RunAddress at, ISet<string> captured) =>
            Due(at) ? Pool(at.Tier, captured) : new List<BossDef>();

        /// <summary>The bosses of a tier that were captured, due or not (a Chaos wave 4 may take one: MILESTONE-3 §3.2).</summary>
        public static List<BossDef> Pool(int tier, ISet<string> captured) =>
            captured != null ? All.Where(b => tier >= b.MinTier && captured.Contains(b.Id)).ToList() : new List<BossDef>();

        /// <summary>One not used this run; once all are used, any but the last one fought. null when none is available.</summary>
        public static BossDef Pick(RunAddress at, Rng rng, ICollection<string> used, ISet<string> captured) =>
            Choose(Available(at, captured), at.Tier, rng, used);

        /// <summary>§1.5: Tier 2 takes the first fresh boss in All's order (the Guardian, else the Nether Bear).
        /// Always draws one Rng value, so seeds do not shift with the pool.</summary>
        internal static BossDef Choose(List<BossDef> pool, int tier, Rng rng, ICollection<string> used)
        {
            if (pool.Count == 0) return null;
            List<BossDef> fresh = pool.Where(b => used == null || !used.Contains(b.Id)).ToList();
            if (fresh.Count == 0) fresh = pool.Where(b => b.Id != used.LastOrDefault()).ToList();   // refilled: no back-to-back
            if (fresh.Count == 0) fresh = pool;
            if (tier == 2) fresh = fresh.Take(1).ToList();
            return rng.Pick(fresh);
        }
    }
}
