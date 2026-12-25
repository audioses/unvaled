using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>The camp's weapon + armour set (DESIGN §7). The shield is never rolled.</summary>
    public static class GearRoller
    {
        public const float DifferentArchetypeChance = 0.7f;

        /// <summary>Through Tier 1, this share of offers may hold a weapon from the next price step (playtest: the same weapons every run).</summary>
        public const float StepUpChance = 0.25f;

        /// <summary>
        /// A new weapon (never the current one; 70% from a different archetype) and an independently rolled armour.
        /// null = that slot is unchanged, so the set changes 1 or 2 slots.
        /// </summary>
        public static (string weapon, string armour) Offer(RunAddress at, Kit current, Rng rng)
        {
            int weaponCap = Gear.WeaponCostCap(at), armourCap = Gear.ArmourCostCap(at);
            if (weaponCap != int.MaxValue && rng.NextFloat() < StepUpChance) weaponCap = Gear.NextWeaponCap(weaponCap);
            GearItem held = Gear.Find(current.Weapon);
            var others = Gear.Weapons.Where(w => w.Cost <= weaponCap && w.Asset != current.Weapon).ToList();
            var different = others.Where(w => held == null || w.Archetype != held.Archetype).ToList();
            var same = others.Where(w => held != null && w.Archetype == held.Archetype).ToList();

            List<GearItem> pool = rng.NextFloat() < DifferentArchetypeChance ? different : same;
            if (pool.Count == 0) pool = others;
            string weapon = pool.Count > 0 ? rng.Pick(pool).Asset : null;

            var armours = Gear.Armours.Where(a => a.Cost <= armourCap).ToList();
            string armour = rng.Pick(armours).Asset;
            return (weapon, armour == current.Armour ? null : armour);
        }

        /// <summary>
        /// MILESTONE-3 §2.3: the Quartermaster's one weapon and one armour. A slot that broke since the last shop stocks
        /// the broken item (buy-back), unless you hold it again; otherwise a seeded roll, never the held item, within the
        /// cost cap of the round it is bought for (the shop closes round <paramref name="at"/>). null = nothing fits that slot.
        /// </summary>
        public static (string weapon, string armour) Stock(RunAddress at, Kit kit, string brokeWeapon, string brokeArmour, Rng rng)
        {
            RunAddress next = RunRules.NextRound(at, out _);
            string weapon = brokeWeapon != null && brokeWeapon != kit.Weapon ? brokeWeapon : Wear.Replacement(GearSlot.Weapon, next, kit, rng);
            string armour = brokeArmour != null && brokeArmour != kit.Armour ? brokeArmour : Wear.Replacement(GearSlot.Armour, next, kit, rng);
            return (weapon, armour);
        }

        /// <summary>The next bow up the ladder; null at the top or for a bow off it.</summary>
        public static string NextBow(string current)
        {
            int i = System.Array.FindIndex(Gear.BowLadder, b => b.Asset == current);
            return i >= 0 && i + 1 < Gear.BowLadder.Length ? Gear.BowLadder[i + 1].Asset : null;
        }

        /// <summary>
        /// Rush's tier step: the weapon and armour one price step up within their own kind (a heavy sword goes on to the
        /// axes, the other heavy blades), the shield one rung up. A slot at its top stays.
        /// </summary>
        /// <param name="branch">The starter's name (Deviation 136): its weapon branch, climbed one step; null: the first branch
        /// holding the weapon, else the next dearer weapon of its archetype.</param>
        public static Kit StepUp(Kit k, string branch = null) =>
            new Kit(NextWeapon(k.Weapon, branch), Next(Gear.Armours, k.Armour) ?? k.Armour, NextShield(k.Shield) ?? k.Shield, k.Bow);

        private static string Next(GearItem[] items, string current)
        {
            GearItem held = Gear.Find(current);
            if (held == null) return null;
            return items.Where(g => g.Archetype == held.Archetype && g.Cost > held.Cost).OrderBy(g => g.Cost).FirstOrDefault()?.Asset;
        }

        private static string NextWeapon(string weapon, string branch)
        {
            string[] line = Gear.BranchOf(branch, weapon);
            if (line == null) return Next(Gear.Weapons, weapon) ?? weapon;
            int i = Array.IndexOf(line, weapon);
            return i + 1 < line.Length ? line[i + 1] : weapon;   // the top of its branch stays
        }

        /// <summary>The next shield up the ladder; the first rung for an off-ladder shield; null at the top.</summary>
        public static string NextShield(string current)
        {
            GearItem[] ladder = Gear.ShieldLadder;
            for (int i = 0; i < ladder.Length; i++)
                if (ladder[i].Asset == current) return i + 1 < ladder.Length ? ladder[i + 1].Asset : null;
            return ladder[0].Asset;
        }
    }
}
