using System;

namespace Unvaled.Core
{
    /// <summary>DESIGN §5.4 escalation formulas. Telegraphs are never touched: difficulty is count, HP and damage.</summary>
    public static class Escalation
    {
        public const int HardMaxAlive = 6;

        /// <summary>1 + 0.15(T−1) + 0.02·(wave index in tier). The drop at each new tier is the deliberate sawtooth.</summary>
        public static float EnemyHpMul(RunAddress a) => 1f + 0.15f * (a.Tier - 1) + 0.02f * a.WaveIndexInTier;

        public static float ChampionHpMul(int tier) => Math.Min(1f + 0.1f * (tier - 1), 2f);

        public static int DamageBonus(int tier) => (tier - 1) / 2;

        /// <summary>
        /// 2 on wave 1, 3 otherwise; +1 every second tier; never above 6. Deviation 137 (playtest: the game's last battle
        /// "really feels like a real battle"): the game holds three in melee slots, the rest wait around you, throw if they
        /// can, and charge in as a slot frees. PoolBudget still lowers the cap when sound voices run short.
        /// </summary>
        public static int AliveCap(int wave, int tier, bool champion)
        {
            int cap = (wave == 1 && !champion ? 2 : 3) + tier / 2;
            return Math.Min(cap, HardMaxAlive);
        }

        /// <summary>
        /// Deviation 137: from Tier 2 enemies move this much faster and rest this much less between their own swings
        /// (1.1 at Tier 2, up to 1.5 from Tier 6). Wind-ups are never touched; Fairness clamps speed and cooldown.
        /// </summary>
        public static float Haste(int tier) => Math.Min(1f + 0.1f * (tier - 1), 1.5f);
    }
}
