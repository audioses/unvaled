using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>Deviation 143: what a rush enemy calls out while it waits or runs in from afar, and how often one does.</summary>
    public static class WarCalls
    {
        /// <summary>Only from where the player cannot strike (nearer, a taunt means Showboat's opening) and can still hear it [G].</summary>
        public const float Near = 4f, Far = 25f;
        private const float GapMin = 4f, GapMax = 9f;

        /// <summary>Seconds from the end of one call to the next.</summary>
        public static float Gap(Rng rng) => GapMin + (GapMax - GapMin) * rng.NextFloat();

        /// <summary>By the voice of the enemy's "found you" line: a call of the same voice that its VoiceSet has no field for.</summary>
        public static readonly IReadOnlyDictionary<string, string> Extra = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "SFX_effort_netherwolf_", "SFX_effort_netherwolf_howling" },   // its set has no taunt; the wolf's own taunt is a howl
            { "VO_effort_captain01_", "VO_effort_captain01_orders" },
            { "VO_effort_captain02_", "VO_effort_captain02_orders" },
            { "VO_effort_raider03_", "VO_effort_raider03_GENERIC_laugh" },
            { "VO_effort_thug01_", "VO_effort_thug01_GENERIC_laugh" },
            { "VO_effort_thug03_", "VO_effort_thug03_taunt" },   // the second street fighter's set has no taunt
            { "VO_effort_thug04_", "VO_effort_thug04_GENERIC_laugh" },
            { "VO_effort_warrior01_", "VO_effort_warrior01_GENERIC_laugh" },
            { "VO_effort_warrior02_", "VO_effort_warrior02_GENERIC_laugh" },
            { "VO_effort_warrior03_", "VO_effort_warrior03_GENERIC_laugh" },
            { "VO_effort_warrior04_", "VO_effort_warrior04_GENERIC_laugh" },
            { "VO_effort_warrior05_", "VO_effort_warrior05_GENERIC_laugh" },
            { "VO_effort_warrior06_", "VO_effort_warrior06_GENERIC_laugh" },
        };

        /// <summary>
        /// The event to call with: its taunt or the extra one, else its found line, else null (it has no voice). Never
        /// its wind-up sound, which some beasts' sets reuse as the found line.
        /// </summary>
        public static string Pick(string taunt, string found, string windUp, Rng rng)
        {
            string extra = found == null ? null : Extra.Where(x => found.StartsWith(x.Key, StringComparison.Ordinal)).Select(x => x.Value).FirstOrDefault();
            string[] calls = new[] { taunt, extra }.Where(x => x != null).Distinct().ToArray();
            if (calls.Length > 0) return rng.Pick(calls);
            return found == windUp ? null : found;
        }
    }
}
