using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The Pursuit (MILESTONE-4 §1, the nether-wolf chase of scenes 42 and 70): held in place in Combat control on a
    /// treadmill of persistent running and bush sounds, chasers run in from behind into a melee slot. Every treadmill
    /// sound is in GamePlay_SFX.
    /// </summary>
    public static class Pursuit
    {
        /// <summary>The chasers: the story's nether wolves when captured, else wolves.</summary>
        public static readonly string[] Families = { "nether_wolves", "wolves" };

        public static string Family(ICollection<string> captured) => captured == null ? null : Families.FirstOrDefault(captured.Contains);

        /// <summary>By the tier ahead (2 or more): 60 s before tier 2, 10 s more a tier, at most 90.</summary>
        public static float Seconds(int tier) => Math.Min(90f, 40f + 10f * tier);

        /// <summary>It also ends once this many chasers are down.</summary>
        public static int Chasers(int tier) => 2 + 2 * tier;

        /// <summary>Chasers up at once: one before tier 2, then one more a tier, at most the three melee slots.</summary>
        public static int MaxAlive(int tier) => Math.Max(1, Math.Min(3, tier - 1));

        /// <summary>Seconds after the last chaser came up or fell before the next starts its run-in.</summary>
        public const float Gap = 3f;

        /// <summary>
        /// The run-in: the chaser spawns this far behind and the game runs it into its slot (as the story's
        /// EventMoveEnemy does), its own steps and breathing moving past. None starts with less than RunIn seconds left.
        /// </summary>
        public const float RunIn = 5f, BehindMin = 8f, BehindMax = 10f;

        /// <summary>The treadmill: a running step this often, bushes sweeping past every 2 to 4 s while no one threatens.</summary>
        public const float StepEvery = 0.35f, BushMin = 2f, BushMax = 4f;

        public const string BushEvent = "SFX_move_bushes", GroundEvent = "SFX_move_runmod_dirt_PLAYER";

        /// <summary>The player's own run step when the armour has none (the armour's RunBase is used first).</summary>
        public const string StepFallback ="SFX_move_run_leather_PLAYER";

        /// <summary>
        /// Where a chaser spawns: behind on its slot's side; for the slot ahead, behind right. Never straight behind:
        /// its straight run to the slot would pass through the player.
        /// </summary>
        public static float From(float slotBearing) => slotBearing < 0f ? -150f : 150f;

        /// <summary>One running step at the player.</summary>
        public static Beat Step(string ev) => new Beat { Event = ev, Source = BeatSource.Point, MaxSeconds = 1f };

        /// <summary>A bush sweeping past on one side (-1 left, 1 right), from ahead to behind.</summary>
        public static Beat Bush(int side) =>
            new Beat { Event = BushEvent, Source = BeatSource.Moving, Bearing = side * 40f, Distance = 2.5f, ToBearing = side * 140f, ToDistance = 2.5f, MaxSeconds = 1f };
    }
}
