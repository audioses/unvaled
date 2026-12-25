using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>DESIGN §5.2. Each trait is rolled only on a template that has every sound it needs.</summary>
    public static class Traits
    {
        public const float EliteHpMul = 1.5f;

        public static readonly TraitDef Duelist = new TraitDef
        {
            Id = "duelist", Requires = Capability.Parry | Capability.CounterVoice, HpMul = EliteHpMul,
            Signature = new[] { Capability.Parry, Capability.CounterVoice },
            Apply = t => { t.BlockChance = 1f; t.CounterChance = 0.6f; },
        };

        public static readonly TraitDef Charger = new TraitDef
        {
            Id = "charger", Requires = Capability.ChargeVoice, HpMul = EliteHpMul,
            Signature = new[] { Capability.ChargeVoice },
            Apply = t => t.ChargeIn = 1f,
        };

        public static readonly TraitDef Ironhide = new TraitDef
        {
            Id = "ironhide", Requires = Capability.ArmourImpacts, HpMul = EliteHpMul,
            Signature = new[] { Capability.ArmourImpacts },
            Apply = t => t.HitResist = 2,
        };

        public static readonly TraitDef Phantom = new TraitDef
        {
            Id = "phantom", Requires = Capability.ChangePosition, HpMul = EliteHpMul,
            Signature = new[] { Capability.ChangePosition },
            Apply = t => t.Teleport = true,
        };

        public static readonly TraitDef Frenzied = new TraitDef
        {
            Id = "frenzied", Requires = Capability.ComboPatterns | Capability.FastPreAttack | Capability.PreComboVoice, HpMul = EliteHpMul,
            Signature = new[] { Capability.PreComboVoice },
            Apply = t => t.ComboChance = 0.6f,
        };

        // Playtest wish: a crazed foe, faster on its feet, barely resting, single swings and combos mixed at random.
        // Wind-ups are locked, so every swing still telegraphs; Fairness clamps the speed and the rest (the cooldown to
        // 1.5 s, or 1.0 s at Pressure; the shared attack wait is the game's own, shorter at Pressure: CoordinatedWait).
        public static readonly TraitDef Crazed = new TraitDef
        {
            Id = "crazed", Requires = Capability.ComboPatterns | Capability.PreComboVoice, HpMul = 1.2f,
            Signature = new[] { Capability.PreComboVoice },
            Apply = t =>
            {
                t.SpeedMul = Fairness.MaxSpeedMul;
                t.ComboChance = 0.5f;
                t.CooldownMin = Math.Max(Fairness.PressureMinCooldown, t.CooldownMin * 0.5f);
                t.CooldownMax = Math.Max(t.CooldownMin, t.CooldownMax * 0.5f);
            },
        };

        /// <summary>Deviation 116: Crazed weighs this much against 1 for every other trait in the elite roll (capped at <see cref="CrazedMaxWeight"/>).</summary>
        public static int CrazedWeight(int tier) => Math.Max(1, Math.Min(tier, CrazedMaxWeight));
        public const int CrazedMaxWeight = 4;

        /// <summary>
        /// An elite's trait from <paramref name="ids"/>, Crazed weighted by tier. One Rng draw, and at Tier 1 (all weights 1)
        /// the same pick as <see cref="Rng.Pick{T}"/>, so Tier 1 seeds repeat.
        /// </summary>
        public static string PickElite(IReadOnlyList<string> ids, int tier, Rng rng)
        {
            int w = CrazedWeight(tier), total = ids.Count + (ids.Contains(Crazed.Id) ? w - 1 : 0);
            int roll = rng.Next(total);
            foreach (string id in ids)
            {
                roll -= id == Crazed.Id ? w : 1;
                if (roll < 0) return id;
            }
            return ids[ids.Count - 1];
        }

        public static readonly TraitDef Braggart = new TraitDef
        {
            Id = "braggart", Requires = Capability.TauntVoice, HpMul = EliteHpMul,
            Signature = new[] { Capability.TauntVoice, Capability.TauntVoice },
            Apply = t => { t.TauntChance = 0.6f; t.MaxTaunts = 5; },
        };

        public static readonly TraitDef[] All = { Duelist, Charger, Ironhide, Phantom, Frenzied, Crazed, Braggart };

        public static TraitDef ById(string id) => All.FirstOrDefault(t => t.Id == id);

        /// <summary>
        /// Phantom teleports announce themselves with the armour's changePosition sound. On some armour (Armour_Bear:
        /// SFX_effort_netherbear_preattack_quick) that is an attack growl, so every teleport would sound like a wind-up.
        /// </summary>
        public static bool PhantomSafe(string changePositionSound) =>
            !string.IsNullOrEmpty(changePositionSound) && changePositionSound.IndexOf("attack", StringComparison.OrdinalIgnoreCase) < 0;
    }
}
