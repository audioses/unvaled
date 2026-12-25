using System;
using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>
    /// The River raid (MILESTONE-4 §1, the ferry of scenes 29 and 36): held in place on the ferry in Combat control, rafts
    /// row in from a side, their archers shoot (the mod's own shots, as <see cref="Barrage"/>), each raft hits the ferry and
    /// its pirates board into the melee slots. Every sound is persistent (Enviro_SFX and GamePlay_SFX).
    /// </summary>
    public static class RiverRaid
    {
        /// <summary>The boarders: scene 29's pirates (Gameplay.Bestiary). No other captured family fits a raft.</summary>
        public const string Family = "pirates";

        public static string FamilyOf(ICollection<string> captured) => captured != null && captured.Contains(Family) ? Family : null;

        /// <summary>By the tier ahead (2 or more): one raft after Tier 1, then one more a tier, at most three.</summary>
        public static int Rafts(int tier) => Math.Max(1, Math.Min(3, tier - 1));

        /// <summary>From this tier ahead the rafts take turns from the left and the right.</summary>
        public const int BothSidesTier = 4;

        public static int Side(int raft, int first, int tier) => tier >= BothSidesTier && raft % 2 == 1 ? -first : first;

        /// <summary>Pirates aboard each raft (the Chaos ambush's raft too).</summary>
        public const int PerRaft = 2;

        /// <summary>A cap, so a stalled raid still ends: about 40 s a raft.</summary>
        public static float Seconds(int tier) => 30f + 40f * Rafts(tier);

        /// <summary>
        /// The row: from <see cref="RowFrom"/> m out, <see cref="RowFromDeg"/> off the bow, to <see cref="HitDistance"/> m abeam,
        /// over <see cref="RowSeconds"/> (25 m at the game's Mover speed of 3 m/s), so the rowing pans and grows.
        /// </summary>
        public const float RowSeconds = 8f, RowFrom = 25f, RowFromDeg = 60f, Abeam = 90f, HitDistance = 4f;

        /// <summary>The approach sounds this long before the hit; the archers draw from this far into the row; the first
        /// pirate jumps aboard this long after the hit, the next one each <see cref="BoardGap"/>.</summary>
        public const float ApproachLead = 2f, FirstShot = 2f, BoardDelay = 0.5f, BoardGap = 1f;

        /// <summary>Seconds after a raft's last pirate fell before the next raft starts its row.</summary>
        public const float RaftGap = 3f;

        public const string Ambience = "SFX_enviro_ambient_boat_onwater_STEREO", RowEvent = "SFX_action_rowing_pirates",
                            ApproachEvent = "SFX_action_boat_approach", HitEvent = "SFX_action_boat_collision",
                            BoardEvent = "SFX_move_jump_on_boat_leather";

        /// <summary>Where a raft on <paramref name="side"/> (-1 left, 1 right) is <paramref name="t"/> seconds into its row.</summary>
        public static void At(int side, float t, out float bearing, out float distance)
        {
            float k = Math.Max(0f, Math.Min(1f, t / RowSeconds));
            bearing = side * (RowFromDeg + (Abeam - RowFromDeg) * k);
            distance = RowFrom + (HitDistance - RowFrom) * k;
        }

        /// <summary>A raft's row, its approach and its hit on the ferry, by StartAt from the row's start.</summary>
        public static Beat[] RowIn(int side)
        {
            float b, d;
            At(side, RowSeconds - ApproachLead, out b, out d);
            return new[]
            {
                new Beat
                {
                    Event = RowEvent, Source = BeatSource.Moving, Bearing = side * RowFromDeg, Distance = RowFrom,
                    ToBearing = side * Abeam, ToDistance = HitDistance, MaxSeconds = RowSeconds,
                },
                new Beat { Event = ApproachEvent, Source = BeatSource.Point, Bearing = b, Distance = d, StartAt = RowSeconds - ApproachLead, MaxSeconds = ApproachLead + 1f },
                new Beat { Event = HitEvent, Source = BeatSource.Point, Bearing = side * Abeam, Distance = HitDistance, StartAt = RowSeconds, MaxSeconds = 3f },
            };
        }

        /// <summary>A pirate jumping aboard where it then stands: its only cue before it fights.</summary>
        public static Beat Board(float bearing, float distance) =>
            new Beat { Event = BoardEvent, Source = BeatSource.Point, Bearing = bearing, Distance = distance, MaxSeconds = 2f };

        /// <summary>The river under the ferry, at the player, for the whole raid.</summary>
        public static Beat Water(float seconds) => new Beat { Event = Ambience, Source = BeatSource.Point, MaxSeconds = seconds };
    }
}
