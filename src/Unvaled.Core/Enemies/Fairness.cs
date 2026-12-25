using System;
using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>What happens to a thrown weapon as it leaves the hand (<see cref="Fairness.AtRelease"/>).</summary>
    public enum ProjectileCall { Release, Crowded, TooClose }

    /// <summary>Deviation 116: Learning keeps one threat at a time; Pressure lets two share a moment from different sides.</summary>
    public enum PressureLevel { Learning, Pressure }

    /// <summary>Gameplay.Pressure: Auto by tier, difficulty and Chaos; Off = always Learning; Always = Pressure everywhere.</summary>
    public enum PressureMode { Auto, Off, Always }

    /// <summary>
    /// One live or recent attack, by where it comes from: the game's melee slot (0 = none) and its world bearing from the
    /// player in degrees. It counts until <see cref="Until"/> (a thrown weapon's landing plus the gap, a wind-up's settle).
    /// </summary>
    public struct Threat
    {
        public int Slot;
        public float Bearing, Until;

        public Threat(float bearing, int slot = 0, float until = float.PositiveInfinity)
        {
            Bearing = bearing;
            Slot = slot;
            Until = until;
        }
    }

    /// <summary>DESIGN §10: mod-set values have limits; authored values are kept as shipped.</summary>
    public static class Fairness
    {
        public const float Margin = 0.5f, MaxCounter = 0.6f, MinCooldown = 1.5f, MinPostBlock = 0.6f;
        public const int MaxHitResist = 2;
        public const float MaxSpeedMul = 1.5f;

        /// <summary>
        /// MILESTONE-4 §3a: an elusive enemy's (the shade's) single and combo wind-ups are raised to at least this, never
        /// lowered. Its wind-up is the only time it can be hurt, and its authored 0.5 s is under any other foe's single.
        /// </summary>
        public const float MinElusiveWindUp = 1f;

        /// <summary>An elusive enemy's wind-up: the authored one, or the minimum when that is shorter.</summary>
        public static float ElusiveWindUp(float authored) => Math.Max(authored, MinElusiveWindUp);

        /// <summary>
        /// Playtest: the General's side swipe (1.0 s authored, a hammer that crits) came almost without warning. A boss side
        /// swipe winds up at least this long (raised, never lowered), long enough to hear its side and block it.
        /// </summary>
        public const float MinSideSwipeWindUp = 2f;

        public static float SideSwipeWindUp(float authored) => Math.Max(authored, MinSideSwipeWindUp);

        /// <summary>
        /// The warning a thrown weapon (arrow, axe) must give before it lands, its wind-up plus its flight: one margin to
        /// hear and place it, one to turn and raise the shield (the slowest shield blocks 0.2 s after it is raised).
        /// </summary>
        public const float ProjectileWarning = 2 * Margin;

        /// <summary>The quiet after a thrown weapon lands before the next may start its wind-up: room to turn and raise the shield again.</summary>
        public const float ProjectileGap = 1f;

        /// <summary>
        /// Deviation 116, at Pressure: the projectile and charge gap (one turn and raise of the shield, not two), the
        /// widest bearing apart that still counts as one side, and Crazed's cooldown floor (one telegraph still comes first,
        /// through <see cref="CoordinatedWait"/>).
        /// </summary>
        public const float PressureGap = 0.5f, SideAngle = 60f, PressureMinCooldown = 1f;

        /// <summary>From this tier every run is at Pressure; on Hard from <see cref="PressureHardTier"/>; Chaos always.</summary>
        public const int PressureTier = 3, PressureHardTier = 2;

        /// <summary>The pressure level of a wave: <see cref="PressureMode"/> first, then tier, difficulty (the game's) and Chaos.</summary>
        public static PressureLevel PressureAt(int tier, int difficulty, bool chaos, PressureMode mode)
        {
            if (mode == PressureMode.Off) return PressureLevel.Learning;
            bool on = mode == PressureMode.Always || chaos || tier >= PressureTier || (tier >= PressureHardTier && difficulty == RecordBook.Hard);
            return on ? PressureLevel.Pressure : PressureLevel.Learning;
        }

        /// <summary>The gap after a landing or a charge's end: <see cref="ProjectileGap"/>, or <see cref="PressureGap"/> at Pressure.</summary>
        public static float Gap(PressureLevel level) => level == PressureLevel.Pressure ? PressureGap : ProjectileGap;

        /// <summary>The floor of a cooldown the mod changed (Crazed): <see cref="MinCooldown"/>, or <see cref="PressureMinCooldown"/> at Pressure.</summary>
        public static float MinCooldownAt(PressureLevel level) => level == PressureLevel.Pressure ? PressureMinCooldown : MinCooldown;

        /// <summary>Two threats from the same melee slot, or (when either has none) bearings under <see cref="SideAngle"/> apart.</summary>
        public static bool SameSide(Threat a, Threat b)
        {
            if (a.Slot != 0 && b.Slot != 0) return a.Slot == b.Slot;
            float d = Math.Abs(((a.Bearing - b.Bearing) % 360f + 540f) % 360f - 180f);
            return d < SideAngle;
        }

        /// <summary>
        /// May <paramref name="self"/> start (or release) beside <paramref name="others"/> (those past their
        /// <see cref="Threat.Until"/> no longer count)? Learning: only with nothing else live. Pressure: beside at most one
        /// other, and never one from the same side.
        /// </summary>
        public static bool Crowded(PressureLevel level, float now, Threat self, IEnumerable<Threat> others)
        {
            int live = 0;
            foreach (Threat o in others)
            {
                if (o.Until <= now) continue;
                if (level == PressureLevel.Learning || SameSide(self, o) || ++live >= 2) return true;
            }
            return false;
        }

        /// <summary>Seconds a thrown weapon takes to cover <paramref name="distance"/>; endless when it does not move.</summary>
        public static float Flight(float distance, float speed) => speed > 0f ? distance / speed : float.PositiveInfinity;

        /// <summary>Until when a released thrown weapon counts as a threat: its landing plus the level's gap.</summary>
        public static float NextProjectileAt(PressureLevel level, float releasedAt, float distance, float speed) =>
            releasedAt + Flight(distance, speed) + Gap(level);

        /// <summary>The closest release that still gives the full warning after <paramref name="windUp"/> seconds of wind-up.</summary>
        public static float MinReleaseDistance(float speed, float windUp) => Math.Max(0f, (ProjectileWarning - windUp) * speed);

        /// <summary>
        /// Seconds a wind-up or charge just let start counts as a threat (a <see cref="Threat"/> until then): the game applies
        /// its new state a frame later, so until then it does not look threatening.
        /// </summary>
        public const float WindUpSettle = 0.25f;

        /// <summary>
        /// May an enemy start a ranged wind-up beside <paramref name="others"/>: everyone winding up, swinging, charging or
        /// drawing, every wind-up just let start, every thrown weapon until its landing plus the gap (<see cref="Crowded"/>).
        /// </summary>
        public static bool MayWindUp(PressureLevel level, float now, Threat self, IEnumerable<Threat> others) =>
            !Crowded(level, now, self, others);

        /// <summary>
        /// May an enemy start a charge: everything <see cref="MayWindUp"/> asks, and the last charge's attack ended (landed,
        /// blocked or cut short) at least the level's <see cref="Gap"/> ago, the same room to turn and raise the shield as
        /// after a throw. Charges stay one at a time at every level (but in a rush: <see cref="MayJoinCharges"/>).
        /// </summary>
        public static bool MayCharge(PressureLevel level, float now, Threat self, IEnumerable<Threat> others, float lastChargeEndAt) =>
            MayWindUp(level, now, self, others) && now - lastChargeEndAt >= Gap(level);

        /// <summary>Deviation 140: in a rush charges run together, but land at least this far apart: the shield covers one side [G].</summary>
        public const float RushChargeGap = 0.8f;

        /// <summary>May a rush's charge that lands at <paramref name="landsAt"/> join the ones running (their landing times)?</summary>
        public static bool MayJoinCharges(float landsAt, IEnumerable<float> running)
        {
            foreach (float r in running)
                if (Math.Abs(landsAt - r) < RushChargeGap) return false;
            return true;
        }

        /// <summary>
        /// The moment a thrown weapon leaves the hand. One whose wind-up <see cref="MayWindUp"/> let start is
        /// <paramref name="promised"/>: its draw was heard, so it is never crowded. One without (mid-charge) is crowded under
        /// the same rule as a wind-up. Too close to react to (wind-up plus flight under <see cref="ProjectileWarning"/>), or
        /// never landing, drops it for good, at every level.
        /// </summary>
        public static ProjectileCall AtRelease(PressureLevel level, float now, Threat self, IEnumerable<Threat> others, bool promised,
                                               float windUp, float distance, float speed)
        {
            if (!(speed > 0f)) return ProjectileCall.TooClose;
            if (!promised && !MayWindUp(level, now, self, others)) return ProjectileCall.Crowded;
            return windUp + Flight(distance, speed) >= ProjectileWarning - 1e-4f ? ProjectileCall.Release : ProjectileCall.TooClose;
        }

        /// <summary>
        /// The wait after anyone's attack start before this enemy may start its own (the game's attack clock is shared):
        /// the game's own (authored, times the difficulty's multiplier), a share of it at Pressure. Fixed at spawn, so a mid-run difficulty change
        /// cannot shrink it.
        /// </summary>
        public static float CoordinatedWait(TelegraphTimes t, float difficultyMul, PressureLevel level = PressureLevel.Learning)
        {
            // Playtest: the default is the game's own wait (each enemy waits its own time since anyone's last attack, shorter
            // on Hard), so two may swing at once as in the story; Pressure goes past the game. Wind-ups are never shortened.
            float game = t.AuthoredCoordinatedWait * difficultyMul;
            return level == PressureLevel.Learning ? game : game * PressureWaitMul;
        }

        /// <summary>At Pressure the shared attack wait is this share of the game's: enemies beside you come again sooner.</summary>
        public const float PressureWaitMul = 0.6f;

        /// <summary>
        /// Every knob equal to the authored value passes untouched; every knob the mod changed is clamped (a changed cooldown
        /// to <see cref="MinCooldownAt"/> the level).
        /// </summary>
        public static EnemyTuning Clamp(EnemyTuning authored, EnemyTuning requested, PressureLevel level = PressureLevel.Learning)
        {
            if (authored == null) throw new ArgumentNullException(nameof(authored));
            if (requested == null) throw new ArgumentNullException(nameof(requested));
            var r = requested.Clone();
            if (r.Hp != authored.Hp) r.Hp = Math.Max(1, r.Hp);
            if (r.HitResist != authored.HitResist) r.HitResist = Clamp(r.HitResist, 0, MaxHitResist);
            if (r.MaxTaunts != authored.MaxTaunts) r.MaxTaunts = Math.Max(0, r.MaxTaunts);
            if (r.RangedBeforeMeleeMin != authored.RangedBeforeMeleeMin) r.RangedBeforeMeleeMin = Math.Max(0, r.RangedBeforeMeleeMin);
            if (r.RangedBeforeMeleeMax != authored.RangedBeforeMeleeMax) r.RangedBeforeMeleeMax = Math.Max(r.RangedBeforeMeleeMin, r.RangedBeforeMeleeMax);
            r.BlockChance = Chance(authored.BlockChance, r.BlockChance, 1f);
            r.CounterChance = Chance(authored.CounterChance, r.CounterChance, MaxCounter);
            r.TauntChance = Chance(authored.TauntChance, r.TauntChance, 1f);
            r.ChargeIn = Chance(authored.ChargeIn, r.ChargeIn, 1f);
            r.ComboChance = Chance(authored.ComboChance, r.ComboChance, 1f);
            r.ChargeThrow = Chance(authored.ChargeThrow, r.ChargeThrow, 1f);
            float minCooldown = MinCooldownAt(level);
            if (r.CooldownMin != authored.CooldownMin) r.CooldownMin = Math.Max(minCooldown, r.CooldownMin);
            if (r.CooldownMax != authored.CooldownMax) r.CooldownMax = Math.Max(minCooldown, r.CooldownMax);
            bool cooldownChanged = r.CooldownMin != authored.CooldownMin || r.CooldownMax != authored.CooldownMax;
            if (cooldownChanged && r.CooldownMax < r.CooldownMin) r.CooldownMax = r.CooldownMin;
            if (r.PostBlock != authored.PostBlock) r.PostBlock = Math.Max(MinPostBlock, r.PostBlock);
            // Faster feet only: footsteps speed up with it, and wind-ups are untouched (charges stay one at a time).
            if (r.SpeedMul != authored.SpeedMul) r.SpeedMul = Math.Max(1f, Math.Min(MaxSpeedMul, r.SpeedMul));
            return r;
        }

        private static float Chance(float authored, float requested, float max)
        {
            return requested == authored ? requested : Math.Max(0f, Math.Min(max, requested));
        }

        private static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
    }
}
