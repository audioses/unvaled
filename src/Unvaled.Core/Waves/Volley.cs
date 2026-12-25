using System;

namespace Unvaled.Core
{
    public enum ArrowResult { Hit, Kill, MissLeft, MissRight, MissClose, MissWide }

    /// <summary>NEXT-MILESTONE §2: the bow volley that opens some waves, in Hunting control.</summary>
    public static class Volley
    {
        /// <summary>
        /// A volley foe walks (it does not charge while the bow is up) this long before it is within CloseDistance:
        /// a turn toward it plus four draws of about 2 s each and their reloads (deviations 81, 86). Each later foe of the
        /// group walks StaggerSeconds more.
        /// </summary>
        public const float WalkInSeconds = 14f, StaggerSeconds = 3f;
        /// <summary>The sword comes out when a foe is this close (the campaign's Squad radius), or after the timeout,
        /// which only backs up the first foe's walk-in.</summary>
        public const float CloseDistance = 1.5f, TimeoutSeconds = WalkInSeconds + StaggerSeconds;
        /// <summary>Spawn distance bounds; the game's default walk speed (BaseEnemy._moveSpeeds) when a template's is unknown.</summary>
        public const float MinSpawnDistance = 5f, MaxSpawnDistance = 20f, DefaultWalkSpeed = 1f;
        /// <summary>A volley foe stands within this share of the bow's reach (arrow speed × lifetime).</summary>
        public const float ReachShare = 0.8f;
        /// <summary>A miss within the hit tolerance (about ±10° at 6 m) was close; past WideDeg it was aimed at nobody.</summary>
        public const float CloseDeg = 10f, WideDeg = 60f;

        /// <summary>§2.3: wave 1 of rounds 2 and up; the first arena of each tier stays sword only.</summary>
        public static bool Opens(RunAddress at) => at.Wave == 1 && at.Round >= 2 && !at.IsChampionWave;

        /// <summary>§2.5: shades are untouchable while they move, so arrows cannot hit them.</summary>
        public static bool Excluded(string templateKey) =>
            templateKey != null && templateKey.StartsWith("Enemy_shade", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// How far the <paramref name="index"/>-th foe (0-based, in spawn order) of a volley stands: far enough to walk
        /// WalkInSeconds plus StaggerSeconds per foe before it, at <paramref name="walkSpeed"/> m/s, before it is within
        /// CloseDistance. When the last of the <paramref name="groupSize"/> would stand past MaxSpawnDistance or the bow's
        /// reach (0 = unknown), every walk is shortened by the same share, so a fast walker's group still arrives in turn
        /// rather than all at the cap together (deviation 82). Never under MinSpawnDistance. Enemies walk in a straight
        /// line through walls (BaseEnemy MoveTowards), so no ground check limits it.
        /// </summary>
        public static float SpawnDistance(float walkSpeed, int index, int groupSize, float bowReach)
        {
            float speed = walkSpeed > 0f ? walkSpeed : DefaultWalkSpeed;
            float max = bowReach > 0f ? Math.Min(MaxSpawnDistance, bowReach * ReachShare) : MaxSpawnDistance;
            index = Math.Max(0, index);
            float longest = speed * (WalkInSeconds + Math.Max(index, groupSize - 1) * StaggerSeconds);
            float share = Math.Max(0f, Math.Min(1f, (max - CloseDistance) / longest));
            return Math.Max(MinSpawnDistance, CloseDistance + speed * (WalkInSeconds + index * StaggerSeconds) * share);
        }

        /// <summary>The Shepherd's line for an arrow: misses only (deviation 94), since a hit or kill plays the foe's own sounds.</summary>
        public static Cue? CueOf(ArrowResult r)
        {
            switch (r)
            {
                case ArrowResult.MissLeft: return Cue.ArrowMissLeft;
                case ArrowResult.MissRight: return Cue.ArrowMissRight;
                case ArrowResult.MissClose: return Cue.ArrowMissClose;
                case ArrowResult.MissWide: return Cue.ArrowMissWide;
                default: return null;
            }
        }

        /// <summary>
        /// A miss (said by CueOf, deviation 94), from the signed angle between the arrow's heading and the foe nearest it (positive: the foe stood to
        /// the arrow's right, so the arrow passed left of it); null when no foe was standing.
        /// </summary>
        public static ArrowResult Miss(float? offsetDeg)
        {
            if (!offsetDeg.HasValue) return ArrowResult.MissWide;
            float a = Math.Abs(offsetDeg.Value);
            if (a <= CloseDeg) return ArrowResult.MissClose;
            if (a > WideDeg) return ArrowResult.MissWide;
            return offsetDeg.Value > 0f ? ArrowResult.MissLeft : ArrowResult.MissRight;
        }
    }
}
