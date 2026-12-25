using System;

namespace Unvaled.Core
{
    public enum KillKind { Normal, Elite, Champion }

    /// <summary>DESIGN §8.1. Every result is a multiple of 5 so CoinPlayback can say it.</summary>
    public static class Rewards
    {
        public const int Showboat = 5, Riposte = 5;

        public static int Kill(KillKind k, int streakTier, int tier, bool roulette)
        {
            int baseAmount = k == KillKind.Champion ? 50 : (k == KillKind.Elite ? 10 : 5) * streakTier;
            return Scale(baseAmount, tier, roulette);
        }

        public static int WaveClear(int wave, bool perfect, int tier, bool roulette)
        {
            return Scale(10 + 5 * wave + (perfect ? 25 : 0), tier, roulette);
        }

        public static int RoundClear(int tier, bool roulette)
        {
            return Scale(50 * Math.Min(tier, 5), tier, roulette);
        }

        /// <summary>MILESTONE-3 §1.2: a boss adds this to the round clear, paid and said in the same Spoils line.</summary>
        public static int BossBonus(int tier, bool roulette) => Scale(50, tier, roulette);

        /// <summary>Showboat or Riposte (both 5 before scaling).</summary>
        public static int SkillBonus(int tier, bool roulette) => Scale(Showboat, tier, roulette);

        /// <summary>The spoils' coin purse offered in place of a maxed magic side.</summary>
        public static int Loot(int tier, bool roulette) => Scale(RunRules.LootCopper, tier, roulette);

        /// <summary>× (1 + 0.1·(T−1)), × 1.5 in Roulette, rounded to the nearest 5 — in integers, so no float drift.</summary>
        private static int Scale(int amount, int tier, bool roulette)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (tier < 1) throw new ArgumentOutOfRangeException(nameof(tier));
            long scaled = (long)amount * (9 + tier) * (roulette ? 15 : 10);   // amount × copperMul×10 × rouletteMul×10
            return (int)((scaled + 250) / 500 * 5);
        }
    }
}
