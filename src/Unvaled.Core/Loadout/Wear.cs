using System;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>How worn an item sounds on request (F3 in camp): from its break chance.</summary>
    public enum Condition { Solid, Worn, Creaking }

    /// <summary>
    /// MILESTONE-3 §6.2: weapon and armour (never the shield) may break at camp entry, by a small chance that grows with
    /// the waves held. Seeded through the run's Rng, so a seed repeats its breaks.
    /// </summary>
    public static class Wear
    {
        public const float ArmourFactor = 0.75f, WornAt = 0.05f, CreakingAt = 0.12f;
        public const int MercyPercent = 35;

        /// <summary>p = clamp(0.02 + 0.015 × (wavesHeld − 3), 0, 0.20); armour 0.75 × p.</summary>
        public static float Chance(int wavesHeld, GearSlot slot)
        {
            float p = Math.Max(0f, Math.Min(0.20f, 0.02f + 0.015f * (wavesHeld - 3)));
            return slot == GearSlot.Armour ? p * ArmourFactor : slot == GearSlot.Weapon ? p : 0f;
        }

        // The epsilon keeps exact steps (5 waves = 0.05) on their word despite float rounding.
        public static Condition ConditionOf(float p) =>
            p + 1e-5f >= CreakingAt ? Condition.Creaking : p + 1e-5f >= WornAt ? Condition.Worn : Condition.Solid;

        public static Condition ConditionOf(RunState r, GearSlot slot) => ConditionOf(Chance(Held(r, slot), slot));

        /// <summary>Waves a cleared wave adds: a champion or boss wave counts 2.</summary>
        public static int WavesFor(RunAddress cleared) => cleared.IsChampionWave ? 2 : 1;

        /// <summary>What the wave before this camp added: the camp before wave 1 follows the champion.</summary>
        public static int LastAdded(RunAddress camp) => camp.Wave == 1 ? 2 : 1;

        /// <summary>Waves cleared with the item in that slot now (RunState.Kit restarts the count for a new item).</summary>
        public static int Held(RunState r, GearSlot slot) =>
            slot == GearSlot.Weapon ? r.WeaponWaves : slot == GearSlot.Armour ? r.ArmourWaves : 0;

        /// <summary>After a wave: adds its waves to the items held.</summary>
        public static void Add(RunState r, RunAddress cleared)
        {
            int n = WavesFor(cleared);
            r.WeaponWaves += n;
            r.ArmourWaves += n;
        }

        /// <summary>The item reached "creaking" with the wave just cleared: the camp warns once.</summary>
        public static bool JustCreaked(RunState r, GearSlot slot)
        {
            int held = Held(r, slot);
            return ConditionOf(Chance(held, slot)) == Condition.Creaking
                && ConditionOf(Chance(held - LastAdded(r.At), slot)) != Condition.Creaking;
        }

        /// <summary>
        /// At camp entry: the slot that breaks, or null. Weapon rolled first, at most one break. Mercy (the run's first
        /// camp, HP under 35%) rolls nothing. A zero chance draws nothing from the Rng.
        /// </summary>
        public static GearSlot? Roll(RunState r, bool mercy, Rng rng)
        {
            if (mercy) return null;
            foreach (GearSlot slot in new[] { GearSlot.Weapon, GearSlot.Armour })
            {
                float p = Chance(Held(r, slot), slot);
                if (p > 0f && rng.NextFloat() < p) return slot;
            }
            return null;
        }

        public static bool Mercy(RunAddress at, RunAddress start, int hpPercent) =>
            (at.Tier == start.Tier && at.Round == start.Round && at.Wave == start.Wave) || hpPercent < MercyPercent;

        /// <summary>A forced replacement for a broken slot, never the broken item; null = none fits (the break waits).</summary>
        public static string Replacement(GearSlot slot, RunAddress at, Kit kit, Rng rng)
        {
            if (slot == GearSlot.Weapon) return GearRoller.Offer(at, kit, rng).weapon;
            int cap = Gear.ArmourCostCap(at);
            var armours = Gear.Armours.Where(a => a.Cost <= cap && a.Asset != kit.Armour).ToList();
            return armours.Count > 0 ? rng.Pick(armours).Asset : null;
        }
    }
}
