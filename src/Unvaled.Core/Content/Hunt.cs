using System;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The Hunt (NEXT-MILESTONE §5): an opt-in bow round in the hunting forest between tiers. The scene's own prey
    /// spawner runs only while the round is on; the game counts what each arrow did (PlayerManager reaction counts).
    /// </summary>
    public static class Hunt
    {
        public const string Scene = "CH05_02_hunting";
        public const float Seconds = 90f, WarnAt = 30f;
        public const int Arrows = 10;

        /// <summary>Offered as the shop of a tier's last round closes: the next arena opens a new tier.</summary>
        public static bool Offered(RunAddress at) => at.Round >= at.RoundsPerTier;

        /// <summary>Prey never appear closer than this (deviation 91).</summary>
        public const float PreyMinDistance = 6f, PreySpread = 4f;

        // Front, side and behind on each side; one pick in four is behind (Phrases.Direction: 35 front, 70 and 100 the side, 140 behind).
        private static readonly float[] PreyAngles = { 35f, 70f, 100f, 140f };

        /// <summary>
        /// Deviation 91: bearings for the next prey, relative to the player's facing, best first. Every one is a turn off
        /// dead ahead; the first four are on the side opposite <paramref name="last"/> (the previous prey's bearing, 0 for
        /// none), so each prey asks for a turn across; the other side's four follow, for when walls block a whole side.
        /// </summary>
        public static float[] PreyBearings(float last, Rng rng)
        {
            int side = last > 0f ? -1 : last < 0f ? 1 : rng.Next(2) == 0 ? -1 : 1;
            float[] first = PreyAngles.ToArray(), then = PreyAngles.ToArray();
            rng.Shuffle(first);
            rng.Shuffle(then);
            return first.Select(a => side * a).Concat(then.Select(a => -side * a)).ToArray();
        }

        /// <summary>
        /// How far out a prey is placed: outside its near radius (where it bolts) by 2 m, never under
        /// <see cref="PreyMinDistance"/>, up to <see cref="PreySpread"/> farther, and kept 2 m inside the bow's reach.
        /// The game measures that radius from the player's distance less their armour's noise (Character.UpdateAwarenessForPlayer).
        /// </summary>
        public static float PreyDistance(float nearRadius, float noise, float bowReach, Rng rng)
        {
            float min = Math.Max(PreyMinDistance, nearRadius + noise + 2f), d = min + PreySpread * rng.NextFloat();
            return bowReach > 0f ? Math.Max(min, Math.Min(d, bowReach - 2f)) : d;
        }

        /// <summary>A missed prey that wanders off would hold every later spawn: after this long it is placed again.</summary>
        public const float PreyLinger = 20f;

        /// <summary>Deviation 92: placed again once it has lingered and wandered farther out than it was placed.</summary>
        public static bool PreyLingers(float age, float distance, float placed) => age >= PreyLinger && distance > placed;

        /// <summary>
        /// What one arrow did, from the game's counters over its flight: a kill or a hit, else a near miss (it passed
        /// within a creature's near radius), else the side it passed a creature on, else wide.
        /// </summary>
        public static ArrowResult Judge(int kills, int injuries, int near, int passedLeft, int passedRight)
        {
            if (kills > 0) return ArrowResult.Kill;
            if (injuries > 0) return ArrowResult.Hit;
            if (near > 0) return ArrowResult.MissClose;
            if (passedLeft > 0 || passedRight > 0) return passedLeft >= passedRight ? ArrowResult.MissLeft : ArrowResult.MissRight;
            return ArrowResult.MissWide;
        }
    }
}
