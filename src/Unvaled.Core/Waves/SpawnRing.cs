using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// Spawn bearings in degrees relative to the player's facing (DESIGN §10.7). Every set below is pairwise ≥ 40°
    /// apart and inside the 145° the game expects, so any subset is too.
    /// </summary>
    public static class SpawnRing
    {
        public const float MinSeparationDeg = 40f, MaxAbsBearingDeg = 145f, SurroundedDeg = 130f;

        private static readonly float[] Normal = { -100f, -60f, 0f, 60f, 100f };
        // ±100 would sit only 30° from ±130, so Surrounded swaps them out.
        private static readonly float[] Surrounded = { -SurroundedDeg, -60f, 0f, 60f, SurroundedDeg };
        // NEXT-MILESTONE §2.2: the front half only, so a turn toward any foe stays short (deviation 86); ±10° hits at 6 m.
        private static readonly float[] Volley = { -90f, -45f, 0f, 45f, 90f };

        public static int MaxCount => Normal.Length;

        /// <summary>count distinct bearings, chosen by the seed, returned left to right.</summary>
        public static float[] Bearings(int count, bool surrounded, Rng rng, bool volley = false)
        {
            float[] set = Set(surrounded, volley);
            if (count < 0 || count > set.Length) throw new ArgumentOutOfRangeException(nameof(count));
            var pick = set.ToList();
            rng.Shuffle(pick);
            return pick.Take(count).OrderBy(b => b).ToArray();
        }

        /// <summary>
        /// One queued spawn: a seeded bearing at least <see cref="MinSeparationDeg"/> from every bearing in
        /// <paramref name="taken"/> (enemies still walking in); when none qualifies, the one farthest from them.
        /// </summary>
        /// <param name="side">-1 or 1: only that side's bearings (a guest group enters from one side); 0: all.</param>
        public static float Next(IEnumerable<float> taken, bool surrounded, Rng rng, bool volley = false, int side = 0)
        {
            // A guest side keeps ±100 under Surrounded: ±130 is "behind", and the guest line says only "left" or "right".
            return Pick(side != 0 && !volley ? Normal : Set(surrounded, volley), taken, rng, side);
        }

        // MILESTONE-4 §2: where a fire caster stands, 40 to 60 degrees off centre.
        private static readonly float[] Flanks = { -60f, -50f, -40f, 40f, 50f, 60f };

        /// <summary>A fire caster's bearing: 40 to 60 degrees off centre on <paramref name="side"/> (0: either), clear of
        /// <paramref name="taken"/> when it can be, else the farthest from them.</summary>
        public static float Flank(IEnumerable<float> taken, Rng rng, int side) => Pick(Flanks, taken, rng, side);

        private static float Pick(float[] all, IEnumerable<float> taken, Rng rng, int side)
        {
            float[] set = all.Where(b => side == 0 || Math.Sign(b) == side).ToArray();
            float[] avoid = (taken ?? Enumerable.Empty<float>()).ToArray();
            Func<float, float> clearance = b => avoid.Length == 0 ? 360f : avoid.Min(a => Gap(a, b));
            var free = set.Where(b => clearance(b) >= MinSeparationDeg).ToList();
            return free.Count > 0 ? rng.Pick(free) : set.OrderByDescending(clearance).First();
        }

        private static float[] Set(bool surrounded, bool volley) => volley ? Volley : surrounded ? Surrounded : Normal;

        private static float Gap(float a, float b)
        {
            float d = Math.Abs(a - b) % 360f;
            return Math.Min(d, 360f - d);
        }
    }
}
