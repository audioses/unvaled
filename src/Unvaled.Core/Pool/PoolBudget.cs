using System;

namespace Unvaled.Core
{
    /// <summary>
    /// DESIGN §10.3: the game has 40 AudioWrappers and a full pool silently drops sounds. A dropped wind-up is an
    /// invisible attack, so spawning yields to free voices.
    /// </summary>
    public static class PoolBudget
    {
        public const int ComfortableFree = 14, FreePerStep = 4;

        /// <summary>≥14 free → configuredMax; one fewer per 4 (or part of 4) wrappers below that; never below 1.</summary>
        public static int AliveCap(int freeWrappers, int configuredMax)
        {
            int deficit = Math.Max(0, ComfortableFree - freeWrappers);
            int steps = (deficit + FreePerStep - 1) / FreePerStep;
            return Math.Max(1, configuredMax - steps);
        }

        /// <summary>True when spawning (which adds <paramref name="extraVoices"/>) still leaves at least minFree wrappers.</summary>
        public static bool CanSpawn(int freeWrappers, int minFree, int extraVoices) => freeWrappers - extraVoices >= minFree;
    }
}
