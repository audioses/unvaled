using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>DESIGN §7 and §8.3: the described stock items the mod may give, with their own costs.</summary>
    public static class Gear
    {
        public static readonly GearItem[] Weapons =
        {
            W("Weapon_Sword_Tier_2_PLAYER", 30, Archetype.LightBlade),        // sturdy sword
            W("Weapon_Sword_Tier_3_heavy_PLAYER", 50, Archetype.HeavyBlade),  // heavy sword
            W("Weapon_Axe_Tier_3_PLAYER", 50, Archetype.HeavyBlade),          // battle axe
            W("Weapon_Hammer_Tier_3_PLAYER", 50, Archetype.Blunt),            // war hammer
            W("Weapon_Sword_Tier_4_PLAYER", 100, Archetype.LightBlade),       // quality long sword
            W("Weapon_Sword_Tier_4_light_PLAYER", 120, Archetype.LightBlade), // quality short sword
            W("Weapon_Axe_Tier_5_PLAYER", 120, Archetype.HeavyBlade),         // quality battle axe
            W("Weapon_Sword_Tier_5_PLAYER", 150, Archetype.LightBlade),       // quality arming sword
            W("Weapon_Sword_Tier_6_PLAYER", 300, Archetype.LightBlade),       // refined quality arming sword
            W("Weapon_Sword_Tier_6_light_PLAYER", 300, Archetype.LightBlade), // refined quality short sword
            W("Weapon_Axe_Tier_6_PLAYER", 300, Archetype.HeavyBlade),         // refined quality battle axe
            W("Weapon_Hammer_Tier_6_PLAYER", 300, Archetype.Blunt),           // refined war hammer
        };

        public static readonly GearItem[] Armours =
        {
            A("Armour_Light_Tier_1_PLAYER", 50, Archetype.Light, Cue.StingLeather),  // padded armour
            A("Armour_Heavy_Tier_2_PLAYER", 60, Archetype.Heavy, Cue.StingPlate),    // crude halfplate armour
            A("Armour_Heavy_Tier_3_PLAYER", 150, Archetype.Heavy, Cue.StingChain),   // basic chain armour
            A("Armour_Heavy_Tier_4_PLAYER", 250, Archetype.Heavy, Cue.StingChain),   // quality chain armour
            A("Armour_Light_Tier_5_PLAYER", 400, Archetype.Light, Cue.StingLeather), // plate banded leather
            A("Armour_Heavy_Tier_5_PLAYER", 500, Archetype.Heavy, Cue.StingPlate),   // quality plate armour
        };

        /// <summary>The Quartermaster's shield ladder, cheapest first. Never randomized: raise delay is block timing.</summary>
        public static readonly GearItem[] ShieldLadder =
        {
            S("Shield_Wood_Tier_2_PLAYER", 20, Cue.StingShieldWood),   // simple oak shield
            S("Shield_Wood_Tier_3_PLAYER", 30, Cue.StingShieldWood),   // quality wooden shield
            S("Shield_Metal_Tier_4_PLAYER", 70, Cue.StingShieldMetal), // metal shield
            S("Shield_Wood_Tier_5_PLAYER", 300, Cue.StingShieldWood),  // quality banded shield
        };

        /// <summary>The game's three player bows at their own costs (hunting, military, quality long bow); the Quartermaster sells the next.</summary>
        public static readonly (string Asset, int Cost)[] BowLadder =
        {
            (Kit.DefaultBow, 15), ("Weapon_Bow_Tier_2_PLAYER", 40), ("Weapon_Bow_Tier_3_PLAYER", 100),
        };

        public static readonly SetupOption[] Setup =
        {
            // Deviation 136: each starter is a branch a Rush climbs, one step a tier. The light blade takes the long and
            // arming swords; the Rush-only short sword starts on the same sturdy sword and takes the short swords, the
            // game's fastest (0.5 s swings). The game has one heavy sword, so its branch goes on to the axes.
            W(Cue.LightBlade, Cue.LightBladeSelected, "light blade", false,
              "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_4_PLAYER", "Weapon_Sword_Tier_5_PLAYER", "Weapon_Sword_Tier_6_PLAYER"),
            W(Cue.StingBladeLight, Cue.StingBladeLight, "short sword", true,
              "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_4_light_PLAYER", "Weapon_Sword_Tier_6_light_PLAYER"),
            W(Cue.Hammer, Cue.HammerSelected, "hammer", false, "Weapon_Hammer_Tier_3_PLAYER", "Weapon_Hammer_Tier_6_PLAYER"),
            // Playtest: every run began with the same two weapons. The game recorded menu names for those two only; the
            // other starters say their offer sting, and live speech names them.
            W(Cue.StingBladeHeavy, Cue.StingBladeHeavy, "heavy sword", false, "Weapon_Sword_Tier_3_heavy_PLAYER", "Weapon_Axe_Tier_5_PLAYER", "Weapon_Axe_Tier_6_PLAYER"),
            W(Cue.StingBladeHeavy, Cue.StingBladeHeavy, "battle axe", false, "Weapon_Axe_Tier_3_PLAYER", "Weapon_Axe_Tier_5_PLAYER", "Weapon_Axe_Tier_6_PLAYER"),
            O(GearSlot.Shield, Cue.LightShield, Cue.LightShieldSelected, "Shield_Wood_Tier_2_PLAYER", "light shield"),
            O(GearSlot.Shield, Cue.HeavyShield, Cue.HeavyShieldSelected, "Shield_Wood_Tier_3_PLAYER", "heavy shield"),
            O(GearSlot.Armour, Cue.Leather, Cue.LeatherSelected, "Armour_Light_Tier_1_PLAYER", "leather armour"),
            O(GearSlot.Armour, Cue.Plate, Cue.PlateSelected, "Armour_Heavy_Tier_2_PLAYER", "plate armour"),
        };

        public static IEnumerable<GearItem> All => Weapons.Concat(Armours).Concat(ShieldLadder);

        public static GearItem Find(string asset) => All.FirstOrDefault(g => g.Asset == asset);

        /// <summary>The offer pool widens through Tier 1 and is complete from Tier 2 (DESIGN §7).</summary>
        public static int WeaponCostCap(RunAddress at)
        {
            if (at.Tier >= 2) return int.MaxValue;
            return at.Round <= 2 ? 60 : at.Round <= 4 ? 150 : 300;
        }

        /// <summary>The weapon price step after <paramref name="cap"/> (60, 150, 300, then no cap).</summary>
        public static int NextWeaponCap(int cap) => cap < 150 ? 150 : cap < 300 ? 300 : int.MaxValue;

        public static int ArmourCostCap(RunAddress at)
        {
            if (at.Tier >= 2) return int.MaxValue;
            return at.Round <= 2 ? 60 : at.Round <= 4 ? 150 : 250;
        }

        private static GearItem W(string asset, int cost, Archetype a) => new GearItem
        {
            Asset = asset, Slot = GearSlot.Weapon, Cost = cost, Archetype = a,
            Sting = a == Archetype.LightBlade ? Cue.StingBladeLight : a == Archetype.HeavyBlade ? Cue.StingBladeHeavy : Cue.StingBlunt,
        };

        private static GearItem A(string asset, int cost, Archetype a, Cue sting) =>
            new GearItem { Asset = asset, Slot = GearSlot.Armour, Cost = cost, Archetype = a, Sting = sting };

        private static GearItem S(string asset, int cost, Cue sting) =>
            new GearItem { Asset = asset, Slot = GearSlot.Shield, Cost = cost, Archetype = Archetype.Shield, Sting = sting };

        private static SetupOption O(GearSlot slot, Cue label, Cue selected, string asset, string name) =>
            new SetupOption { Slot = slot, Label = label, Selected = selected, Asset = asset, Name = name };

        private static SetupOption W(Cue label, Cue selected, string name, bool rushOnly, params string[] branch) =>
            new SetupOption { Slot = GearSlot.Weapon, Label = label, Selected = selected, Asset = branch[0], Name = name, Branch = branch, RushOnly = rushOnly };

        /// <summary>Deviation 136: the branch a weapon climbs, the named starter's when it holds the weapon, else the first that
        /// does; null when none does.</summary>
        public static string[] BranchOf(string starter, string weapon)
        {
            var weapons = Setup.Where(o => o.Branch != null && Array.IndexOf(o.Branch, weapon) >= 0).ToList();
            return (weapons.FirstOrDefault(o => o.Name == starter) ?? weapons.FirstOrDefault())?.Branch;
        }
    }
}
