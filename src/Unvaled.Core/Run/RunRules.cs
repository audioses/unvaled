using System;

namespace Unvaled.Core
{
    /// <summary>The run loop's numbers and progression (DESIGN §4, §8.3), kept here so they are tested.</summary>
    public static class RunRules
    {
        public const int WavesPerRound = 4;
        public const float CampHeal = 0.10f, TravelHeal = 0.25f, ChampionHeal = 0.5f, SecondWindHp = 0.4f;
        public const float SecondWindInvulnerableSeconds = 2f;
        public const int MaxMagicTier = 5, LootCopper = 100;

        public static RunAddress Start(int tier, int round, int rounds) => new RunAddress(tier, round, 1, rounds, WavesPerRound);

        /// <summary>HP after healing a fraction of max: never above max, never below 1.</summary>
        public static int Heal(int hp, int max, float fraction) => Math.Max(1, Math.Min(max, hp + (int)(max * fraction)));

        public static int Fraction(int max, float fraction) => Math.Max(1, (int)(max * fraction));

        /// <summary>Whole percent, rounded down, 0–100.</summary>
        public static int Percent(int hp, int max) => max <= 0 ? 0 : Math.Max(0, Math.Min(100, hp * 100 / max));

        public static RunAddress NextWave(RunAddress at) =>
            new RunAddress(at.Tier, at.Round, at.Wave + 1, at.RoundsPerTier, at.WavesPerRound);

        /// <summary>Travel: the next round, or Round 1 of the next tier after the rotation's last arena.</summary>
        public static RunAddress NextRound(RunAddress at, out bool newTier)
        {
            newTier = at.Round >= at.RoundsPerTier;
            return newTier
                ? new RunAddress(at.Tier + 1, 1, 1, at.RoundsPerTier, at.WavesPerRound)
                : new RunAddress(at.Tier, at.Round + 1, 1, at.RoundsPerTier, at.WavesPerRound);
        }

        // Playtest: the Tier 1 champions are fought with starter gear, so they get no extra hit resist (authored or phase 2).
        public static int ChampionHitResist(int authored, RunAddress at) => at.Tier >= 2 ? authored : 0;

        public static int PhaseTwoHitResist(RunAddress at) => at.Tier >= 2 ? 1 : 0;

        /// <summary>
        /// DESIGN §4.4/§7: Draft offers a set before waves 1–3 (from Tier 2, wave 1 only), Roulette forces one before every wave. Never before the
        /// run's very first wave: the player has just picked their kit. Never in Chaos (MILESTONE-3 §3.2): gear comes from events, breaks and the shop.
        /// </summary>
        public static bool OffersGear(RunAddress at, RunAddress start, bool roulette, bool chaos = false)
        {
            bool first = at.Tier == start.Tier && at.Round == start.Round && at.Wave == start.Wave;
            // Playtest: Chaos with no offers at all felt like a missing feature. One per arena, at its first camp; the
            // camps before waves 2-4 belong to Chaos events.
            if (chaos) return !first && at.Wave == 1;
            // MILESTONE-3 §6.3: from Tier 2, Draft offers only at the round's first camp (breaks and the shop do the rest).
            return !first && (roulette || (!at.IsChampionWave && (at.Tier < 2 || at.Wave == 1)));
        }


        /// <summary>The tier clip plays on the run's first round and on the first round of every new tier.</summary>
        public static bool SpeaksTier(RunAddress at, bool firstRoundOfRun) => firstRoundOfRun || at.Round == 1;

        /// <summary>A spoils side: the next tier, or null at the top (the coin purse is offered instead).</summary>
        public static int? NextMagicTier(int current) => current < MaxMagicTier ? current + 1 : (int?)null;
    }
}
