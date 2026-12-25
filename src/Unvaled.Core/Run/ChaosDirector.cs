using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>MILESTONE-3 §3.3: the Chaos run's events, rolled at camp entry before waves 2 to 4; MILESTONE-4 §3 adds
    /// Rising dead, Arrow storm, Fireball barrage and River ambush.</summary>
    public enum ChaosEvent { BeastPack, SurpriseVolley, BrokenWeapon, Windfall, Blessing, RisingDead, ArrowStorm, FireballBarrage, RiverAmbush }

    public enum ChaosKind { Fight, Gear, Buff }

    /// <summary>A Blessing's gifts; two are offered, left and right.</summary>
    public enum Boon { Heal, SecondWind, Magic, Copper }

    /// <summary>What this camp allows, filled by the plugin from the run and the game.</summary>
    public struct ChaosCamp
    {
        public RunAddress At, Start;
        /// <summary>HP as the last wave ended, before the camp heal (Wear's mercy reads the same).</summary>
        public int HpPercent;
        /// <summary>Volley openings are on (the setup's bow step), the kit's bow is in hand and no plain role is shades only.</summary>
        public bool Bow;
        /// <summary>A guest family was captured (<see cref="ChaosDirector.Packs"/> is not empty).</summary>
        public bool Pack;
        /// <summary>The rising family (<see cref="Bestiary.RisingFamily"/>) was captured.</summary>
        public bool Rising;
        /// <summary>MILESTONE-4 §3 River ambush: the raid's boarders (<see cref="RiverRaid.Family"/>) were captured.</summary>
        public bool Boarders;
        /// <summary>MILESTONE-4 §3: an Arrow storm (a template holds the enemy bow) or a Fireball barrage (a fire caster was
        /// captured) can be loosed, and the next wave is no boss.</summary>
        public bool Arrows, Fire;
        /// <summary><see cref="ChaosDirector.WindfallPool"/> is not empty.</summary>
        public bool Windfall;
        /// <summary>Two boons to choose from (<see cref="ChaosDirector.Boons"/>).</summary>
        public bool Blessing;
        /// <summary>A wear break already happened at this camp: one gear event a camp.</summary>
        public bool GearBlocked;
    }

    /// <summary>The next wave's Chaos changes, for WaveRecipe.Plan. default = a Normal run.</summary>
    public struct ChaosWave
    {
        public bool On;
        /// <summary>Beast pack: the wave's plain basics become this family (Bestiary id), or null.</summary>
        public string Pack;
        /// <summary>Surprise volley: the wave opens with the bow, archers held out of the opening.</summary>
        public bool Volley;
        /// <summary>§3.2: this wave 4 is a boss, rolled at its camp so the Ready line says so (<see cref="ChaosDirector.Boss"/>).</summary>
        public bool Boss;
        /// <summary>MILESTONE-4 §3 Rising dead: the wave's plain basics are the rising family, and they rise in melee slots.</summary>
        public bool Rise;
        /// <summary>MILESTONE-4 §3 River ambush: one raft rows in as the wave starts, and its pirates board as risers do.</summary>
        public bool Board;
        /// <summary>MILESTONE-4 §3 Arrow storm or Fireball barrage: the mod's volleys during the wave (<see cref="Core.Barrage"/>).</summary>
        public BarrageKind Barrage;
        /// <summary>Deviation 133: a Rush batch, whose guest roll also takes pirates (Rush has no raft) and archers.</summary>
        public bool Rush;
    }

    /// <summary>
    /// MILESTONE-3 §3.3: pure and seeded (the run's Rng). One event a camp; from Tier 3 one fight and one gear event may
    /// fire together. No event fires twice in a row, and none touches a cap or a telegraph: every plan still goes
    /// through WaveRecipe.
    /// </summary>
    public static class ChaosDirector
    {
        public const float BaseChance = 0.30f, TierStep = 0.10f, RoundStep = 0.02f, MaxChance = 0.85f;
        /// <summary>Camps that must pass between two gear events.</summary>
        public const int GearGap = 2;
        public const int TwoEventsTier = 3, NoGearYet = -10;
        /// <summary>§3.1: a Chaos run files its records under its magic tag plus this, so its bests stay apart.</summary>
        public const string TagSuffix = "+chaos";

        public static readonly ChaosEvent[] All = (ChaosEvent[])Enum.GetValues(typeof(ChaosEvent));

        // §3.3's weights at T1, T2, T3 and T4+.
        private static readonly Dictionary<ChaosEvent, int[]> Weights = new Dictionary<ChaosEvent, int[]>
        {
            { ChaosEvent.BeastPack, new[] { 20, 20, 15, 12 } },
            { ChaosEvent.SurpriseVolley, new[] { 8, 6, 5, 4 } },
            { ChaosEvent.BrokenWeapon, new[] { 10, 12, 12, 12 } },
            { ChaosEvent.Windfall, new[] { 10, 8, 6, 5 } },
            { ChaosEvent.Blessing, new[] { 15, 12, 10, 8 } },
            // MILESTONE-4: no weights given; about half a Beast pack's [G].
            { ChaosEvent.RisingDead, new[] { 10, 10, 8, 6 } },
            // MILESTONE-4: none given; about a Surprise volley's [G]. Fire casters guest from Tier 2, so their barrage does too.
            { ChaosEvent.ArrowStorm, new[] { 8, 8, 6, 5 } },
            { ChaosEvent.FireballBarrage, new[] { 0, 6, 6, 5 } },
            // MILESTONE-4: none given; a little under Rising dead's, as it brings fewer foes [G].
            { ChaosEvent.RiverAmbush, new[] { 6, 6, 5, 4 } },
        };

        public static ChaosKind KindOf(ChaosEvent e) =>
            e == ChaosEvent.BeastPack || e == ChaosEvent.SurpriseVolley || e == ChaosEvent.RisingDead
            || e == ChaosEvent.ArrowStorm || e == ChaosEvent.FireballBarrage || e == ChaosEvent.RiverAmbush ? ChaosKind.Fight
            : e == ChaosEvent.Blessing ? ChaosKind.Buff : ChaosKind.Gear;

        /// <summary>p = min(0.30 + 0.10×(T−1) + 0.02×(R−1), 0.85).</summary>
        public static float Chance(RunAddress at) => Math.Min(BaseChance + TierStep * (at.Tier - 1) + RoundStep * (at.Round - 1), MaxChance);

        /// <summary>Camps before waves 2 to 4, never the run's first camp.</summary>
        public static bool Rolls(RunAddress at, RunAddress start) =>
            at.Wave >= 2 && !(at.Tier == start.Tier && at.Round == start.Round && at.Wave == start.Wave);

        /// <summary>The camp's place in the run, counting every camp: the gear cooldown's clock.</summary>
        public static int CampIndex(RunAddress at) => ((at.Tier - 1) * at.RoundsPerTier + at.Round - 1) * at.WavesPerRound + at.Wave - 1;

        /// <summary>
        /// An event's weight at this camp: 0 when gated, after the last camp's event, or (Broken weapon) under the mercy HP.
        /// Mercy doubles Blessing.
        /// </summary>
        public static int Weight(ChaosEvent e, RunState r, ChaosCamp c)
        {
            if (r.ChaosLast.Contains(e)) return 0;
            int w = Weights[e][Math.Min(Math.Max(c.At.Tier, 1), 4) - 1];
            bool early = c.At.Tier == 1 && c.At.Round == 1, mercy = c.HpPercent < Wear.MercyPercent;
            bool gearFree = !c.GearBlocked && CampIndex(c.At) - r.ChaosGearAt > GearGap;
            switch (e)
            {
                // Waves 2-3 only: a champion wave's escorts stay home, so its briefing stays the champion's (deviation 105).
                case ChaosEvent.BeastPack: return early || !c.Pack || c.At.Wave > 3 ? 0 : w;
                // A Beast pack of the undead that rises in the melee slots; the same waves.
                case ChaosEvent.RisingDead: return early || !c.Rising || c.At.Wave > 3 ? 0 : w;
                // One raft's pirates in place of plain basics, boarding as risers rise; the same waves.
                case ChaosEvent.RiverAmbush: return early || !c.Boarders || c.At.Wave > 3 ? 0 : w;
                // Any wave the camp rolls for (player's choice, 2026-12-01); the camp clears Bow before a boss wave.
                case ChaosEvent.SurpriseVolley: return !c.Bow ? 0 : w;
                // Any wave the camp rolls for but a boss's (the camp clears Arrows and Fire before one).
                case ChaosEvent.ArrowStorm: return early || !c.Arrows ? 0 : w;
                case ChaosEvent.FireballBarrage: return !c.Fire ? 0 : w;
                case ChaosEvent.BrokenWeapon: return early || mercy || !gearFree ? 0 : w;
                case ChaosEvent.Windfall: return early || !c.Windfall || !gearFree ? 0 : w;
                default: return !c.Blessing ? 0 : mercy ? 2 * w : w;
            }
        }

        /// <summary>This camp's events (none, one, or from Tier 3 a fight and a gear event); records them on the run.</summary>
        public static List<ChaosEvent> Roll(RunState r, ChaosCamp c, Rng rng)
        {
            List<ChaosEvent> fired = Draw(r, c, rng);
            Record(r, c, fired);
            return fired;
        }

        /// <summary>
        /// The events that landed (said at the camp): the next camp's "not twice in a row" and the gear cooldown read them.
        /// An event the game could not apply (no replacement, no item) is left out, so a silent camp blocks nothing.
        /// </summary>
        public static void Record(RunState r, ChaosCamp c, IList<ChaosEvent> landed)
        {
            // A wear break is this camp's gear event.
            if (c.GearBlocked || landed.Any(e => KindOf(e) == ChaosKind.Gear)) r.ChaosGearAt = CampIndex(c.At);
            if (landed.Count > 0) r.ChaosLast = landed.ToList();
        }

        /// <summary>This camp's events, unrecorded: the plugin applies them, then <see cref="Record"/>s the ones that landed.</summary>
        public static List<ChaosEvent> Draw(RunState r, ChaosCamp c, Rng rng)
        {
            var fired = new List<ChaosEvent>();
            if (!Rolls(c.At, c.Start)) return fired;
            float p = Chance(c.At);
            if (rng.NextFloat() >= p) return fired;
            ChaosEvent? first = DrawOne(All, r, c, rng);
            if (!first.HasValue) return fired;
            fired.Add(first.Value);
            ChaosKind kind = KindOf(first.Value);
            if (c.At.Tier >= TwoEventsTier && kind != ChaosKind.Buff && rng.NextFloat() < p)
            {
                ChaosKind other = kind == ChaosKind.Fight ? ChaosKind.Gear : ChaosKind.Fight;
                ChaosEvent? second = DrawOne(All.Where(e => KindOf(e) == other), r, c, rng);
                if (second.HasValue) fired.Add(second.Value);
            }
            return fired;
        }

        private static ChaosEvent? DrawOne(IEnumerable<ChaosEvent> events, RunState r, ChaosCamp c, Rng rng)
        {
            var weighted = events.Select(e => (e, w: Weight(e, r, c))).Where(x => x.w > 0).ToList();
            int total = weighted.Sum(x => x.w);
            if (total == 0) return null;
            int roll = rng.Next(total);
            foreach (var x in weighted)
            {
                if (roll < x.w) return x.e;
                roll -= x.w;
            }
            return null;
        }

        /// <summary>§3.2: a Chaos wave 4 may be a boss: 0% at T1, 30% at T2, 45% from T3 (round 5 always is from T2).</summary>
        public static float BossChance(int tier) => tier <= 1 ? 0f : tier == 2 ? 0.30f : 0.45f;

        /// <summary>At the camp before a wave 4 not already due a boss: is it one? Only with a boss of the tier captured.</summary>
        public static bool Boss(RunAddress at, ISet<string> captured, Rng rng) =>
            at.IsChampionWave && !Bosses.Due(at) && Bosses.Pool(at.Tier, captured).Count > 0 && rng.NextFloat() < BossChance(at.Tier);

        /// <summary>§3.2: the next round's arena, any configured one but the current; the current only when it is alone.</summary>
        public static string NextArena(IReadOnlyList<string> arenas, string current, Rng rng)
        {
            var others = arenas.Where(a => a != current).ToList();
            return others.Count > 0 ? rng.Pick(others) : current;
        }

        /// <summary>
        /// Beast pack families and §3.2's Chaos guests: every captured melee guest family, whatever the arena's pairings, but the
        /// arena's own (by its callout): a pack of the home family would change nothing, and its callout would play twice.
        /// A late family (the shade) only from its MinTier.
        /// </summary>
        public static List<FamilyDef> Packs(ArenaDef arena, ISet<string> captured, int tier, bool rush = false) =>
            // A ranged family (fire casters) never: a pack of them would be all casters; Chaos has the Fireball barrage instead.
            // Pirates neither: in Chaos they come only by raft (the River ambush). Deviation 133: Rush's guest roll (never a pack)
            // takes both pirates and archers; fire casters still come only as its Fireball barrage.
            Bestiary.All.Where(f => f.Guest && (rush ? !f.Caster : !f.Ranged && f.Id != RiverRaid.Family) && tier >= f.MinTier && f.Callout != arena.FamilyCallout
                                    && captured != null && captured.Contains(f.Id)).ToList();

        /// <summary>
        /// Windfall: the weapons and armour one cost band above what you hold (the next higher price in that slot);
        /// with both at the top, the next shield rung; empty with the shield at the top too.
        /// </summary>
        public static List<GearItem> WindfallPool(Kit kit)
        {
            var pool = BandUp(Gear.Weapons, kit.Weapon).Concat(BandUp(Gear.Armours, kit.Armour)).ToList();
            string shield = pool.Count == 0 ? GearRoller.NextShield(kit.Shield) : null;
            if (shield != null) pool.Add(Gear.Find(shield));
            return pool;
        }

        private static IEnumerable<GearItem> BandUp(GearItem[] slot, string held)
        {
            int cost = Gear.Find(held)?.Cost ?? 0;
            var higher = slot.Where(g => g.Cost > cost).ToList();
            if (higher.Count == 0) return higher;
            int band = higher.Min(g => g.Cost);
            return higher.Where(g => g.Cost == band);
        }

        public static GearItem Windfall(Kit kit, Rng rng)
        {
            List<GearItem> pool = WindfallPool(kit);
            return pool.Count > 0 ? rng.Pick(pool) : null;
        }

        /// <summary>The boons that would change something: a heal below full HP, a second wind when none is held, a held spell below the top tier, copper.</summary>
        public static List<Boon> Boons(int hpPercent, bool secondWind, int fireSword, int fireWall)
        {
            var boons = new List<Boon>();
            if (hpPercent < 100) boons.Add(Boon.Heal);
            if (!secondWind) boons.Add(Boon.SecondWind);
            if (MagicStep(fireSword, fireWall).HasValue) boons.Add(Boon.Magic);
            boons.Add(Boon.Copper);
            return boons;
        }

        /// <summary>Two different boons, left then right.</summary>
        public static Boon[] Blessing(IList<Boon> boons, Rng rng)
        {
            var b = boons.ToList();
            rng.Shuffle(b);
            return b.Take(2).ToArray();
        }

        /// <summary>The Magic boon: +1 tier to a spell you hold, the flame sword first; null when none can climb. Never a new spell.</summary>
        public static (bool flame, int tier)? MagicStep(int fireSword, int fireWall)
        {
            if (fireSword > 0 && fireSword < RunRules.MaxMagicTier) return (true, fireSword + 1);
            if (fireWall > 0 && fireWall < RunRules.MaxMagicTier) return (false, fireWall + 1);
            return null;
        }

        /// <summary>The Copper boon: 50 × tier, flat (never Rewards' scaling or Roulette's ×1.5), always a multiple of 5.</summary>
        public static int Copper(int tier) => 50 * tier;

        /// <summary>The sound an event leads with (all in persistent banks): the pack's callout, a weapon's or an item's sting.</summary>
        public static Cue Sound(ChaosEvent e, FamilyDef pack = null, GearItem item = null)
        {
            switch (e)
            {
                case ChaosEvent.BeastPack: return pack?.Callout ?? Cue.FamilyWolves;
                case ChaosEvent.SurpriseVolley: return Cue.BowDraw;
                case ChaosEvent.RisingDead: return Cue.RisingDead;
                case ChaosEvent.ArrowStorm: return Cue.ArrowDraw;
                case ChaosEvent.FireballBarrage: return Cue.FireCast;
                case ChaosEvent.RiverAmbush: return Cue.RaidPrompt;
                case ChaosEvent.BrokenWeapon: return Cue.GearSnap;
                case ChaosEvent.Windfall: return item?.Sting ?? Cue.StingChain;
                default: return Cue.Blessing;
            }
        }
    }
}
