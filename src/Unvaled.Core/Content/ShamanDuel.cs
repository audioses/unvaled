using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The Shaman duel (MILESTONE-4 §1, scene 88): bow in hand, turning with the game's Hunting turn and walking with its
    /// Hunting walk. The shaman (88's fire caster, standing still, his relic sound on his body) casts from one of three
    /// bearings; an arrow during the cast stops the fireball and sends him to another bearing, and the dead rise around the
    /// player, who fights them with the sword. Hunting has no shield: a fireball let fly is dodged with a step aside.
    /// </summary>
    public static class ShamanDuel
    {
        /// <summary>The shaman's body and fireball: the captured fire caster (its fireball already carries the persistent cast).</summary>
        public const string Family = Bestiary.FireFamily;

        public static string FamilyOf(ICollection<string> captured) => captured != null && captured.Contains(Family) ? Family : null;

        /// <summary>Ahead, 45 degrees left, 45 degrees right of the facing at the start: one snap turn apart, so a straight arrow hits.</summary>
        public static readonly float[] Bearings = { -45f, 0f, 45f };

        /// <summary>Where a hit sends him: another of <see cref="Bearings"/>.</summary>
        public static float Next(float now, Rng rng) => rng.Pick(Bearings.Where(b => b != now).ToArray());

        /// <summary>Hits to win by the tier ahead: 3 before tier 2, one more a tier, at most 6.</summary>
        public static int Hits(int tier) => Math.Min(6, Math.Max(3, tier + 1));

        /// <summary>The dead that rise after each hit: 1 before tier 2, 2 before tier 3, then 3 (one per melee slot).</summary>
        public static int Risers(int tier) => Math.Min(3, Math.Max(1, tier - 1));

        /// <summary>
        /// The cast's wind-up, from its sound to the fireball leaving: 3 s before tier 2, half a second less a tier, never under
        /// 2 s: the time to turn and shoot. The fireball then flies about 1.7 s more (10 m at 6 m/s), the time to step aside.
        /// </summary>
        public static float CastWindUp(int tier) => Math.Max(MinWindUp, 4f - 0.5f * tier);

        public const float MinWindUp = 2f;

        /// <summary>Seconds from a fireball's release to the next cast (Fin's in the Bakery).</summary>
        public static float CastGap(int tier) => Bakery.CastGap(tier);

        /// <summary>The first cast this long after the bow comes up, at the start and after each rising.</summary>
        public const float FirstCast = 4f;

        /// <summary>A cap, as the Bakery's: 120 s before tier 2, 15 s more a tier, at most 180.</summary>
        public static float Seconds(int tier) => Bakery.Seconds(tier);

        /// <summary>He stands 10 m out (a fire volley's distance, where his cast is heard), inside the bow's reach (speed × lifetime; 0 = unknown).</summary>
        public static float Distance(float bowReach) =>
            bowReach > 0f ? Math.Max(Volley.MinSpawnDistance, Math.Min(Barrage.FireDistance, bowReach * Volley.ReachShare)) : Barrage.FireDistance;

        /// <summary>His HP, far above any run of hits: the duel counts hits, not damage.</summary>
        public const int CasterHp = 400;

        /// <summary>He appears, and lands after each hit, with the shaman's own relic sound (GamePlay_SFX, persistent).</summary>
        public const string TeleportEvent = "SFX_relic_shaman";

        public static Beat Teleport(float bearing, float distance) =>
            new Beat { Event = TeleportEvent, Source = BeatSource.Point, Bearing = bearing, Distance = distance, MaxSeconds = 3f };

        /// <summary>
        /// The same relic sound as a loop on his body for <paramref name="seconds"/> (the duel's length), so he is heard while
        /// he waits and moves with him: a still frozen body makes no sound of its own. Its attenuation (100 m) is the gentlest
        /// of the duel's sounds.
        /// </summary>
        public static Beat Presence(float seconds) =>
            new Beat { Event = TeleportEvent, Source = BeatSource.Champion, MaxSeconds = seconds };
    }
}
