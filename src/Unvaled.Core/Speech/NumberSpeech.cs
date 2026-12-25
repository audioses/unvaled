using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>
    /// DESIGN §9.4: numbers as shipped clip sequences. Returns null whenever no clip says the value exactly,
    /// so a mod-spoken number is never silently wrong; the call site has the fallback.
    /// </summary>
    public static class NumberSpeech
    {
        private static readonly string[] OfWords = { "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE", "TEN" };

        public const int MaxTier = 15;   // "tier five, again, ten"

        /// <summary>0–10, then 15..100 in steps of 5.</summary>
        public static string[] Number(int n)
        {
            return HasNumberClip(n) ? new[] { "VO_interact_stats_" + Two(n) + "_narrator" } : null;
        }

        /// <summary>0–19 exact, then rounded down to a multiple of 5, up to 100.</summary>
        public static string[] Percent(int pct)
        {
            if (pct < 0 || pct > 100) return null;
            int spoken = pct < 20 ? pct : pct - pct % 5;
            return new[] { "VO_interact_stats_" + Two(spoken) + "_PERCENT_narrator" };
        }

        /// <summary>Tiers 1–5 have their own clip; 6–15 are "tier five" + the replay sting + the tiers beyond five.</summary>
        public static string[] Tier(int tier)
        {
            if (tier >= 1 && tier <= 5) return new[] { TierClip(tier) };
            if (tier < 6 || tier > MaxTier) return null;
            string[] beyond = Number(tier - 5);
            return new[] { TierClip(5), "SFX_transition_replay", beyond[0] };
        }

        /// <summary>"of N" for 1–10 (the round and wave denominators).</summary>
        public static string OfN(int n)
        {
            return n >= 1 && n <= 10 ? "VO_interact_stats_OF_" + OfWords[n - 1] + "_narrator" : null;
        }

        /// <summary>What CoinPlayback can say correctly (critic C7).</summary>
        public static bool CoinSpeakable(int c) => c == 0 || (c % 5 == 0 && 0 < c && c <= Wallet.Cap);

        /// <summary>Every event any method above can return (feeds Clips.Known).</summary>
        internal static IEnumerable<string> AllEvents()
        {
            for (int n = 0; n <= 100; n++)
            {
                string[] num = Number(n);
                if (num != null) yield return num[0];
                yield return Percent(n)[0];
            }
            for (int t = 1; t <= MaxTier; t++)
                foreach (string e in Tier(t)) yield return e;
            for (int n = 1; n <= 10; n++) yield return OfN(n);
        }

        private static bool HasNumberClip(int n) => (n >= 0 && n <= 10) || (n >= 15 && n <= 100 && n % 5 == 0);

        private static string TierClip(int tier) => "VO_menu_character_tier_0" + tier + "_narrator";

        private static string Two(int n) => n < 10 ? "0" + n : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
