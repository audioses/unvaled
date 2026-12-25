using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The Sleeping camp (MILESTONE-4 §1, scenes 11 and 89): raiders asleep around the player, picked off with the bow in
    /// Hunting control held in place (the volley's 45-degree turns; Shift creeps). The game's own stealth squad (Squad) does
    /// the rest: a hit, a close miss or creeping too near wakes it, it searches, then rushes, and the sword comes out.
    /// </summary>
    public static class SleepingCamp
    {
        /// <summary>89's camp warriors (Enemy_warrior, a sword, the raiders' camp voices), unaware in the story.</summary>
        public const string Family = "camp_raiders";

        public static string FamilyOf(ICollection<string> captured) => captured != null && captured.Contains(Family) ? Family : null;

        /// <summary>Sleepers by the tier ahead: 3 before tier 2, one more a tier, at most 5.</summary>
        public static int Sleepers(int tier) => Math.Min(5, Math.Max(3, tier + 1));

        /// <summary>A cap, as the Bakery's: 120 s before tier 2, 15 s more a tier, at most 180.</summary>
        public static float Seconds(int tier) => Bakery.Seconds(tier);

        /// <summary>The bearings the game's held-key aim reaches exactly: ahead, 45 and 90 degrees each side (no turning).</summary>
        public static readonly float[] Around = { 0f, 45f, -45f, 90f, -90f };

        /// <summary><paramref name="n"/> different bearings of <see cref="Around"/>, in a random order.</summary>
        public static float[] Bearings(int n, Rng rng)
        {
            float[] all = Around.ToArray();
            rng.Shuffle(all);
            return all.Take(Math.Min(n, all.Length)).ToArray();
        }

        /// <summary>The offer's sting and prompt cue: a raider muttering in his sleep (persistent).</summary>
        public const Cue Prompt = Cue.CampPrompt;
    }
}
