using System;
using System.Collections.Generic;

namespace Unvaled.Core
{
    /// <summary>
    /// The Burning Bakery (MILESTONE-4 §1, scene 78's freebird): held in place in Combat control, the Baker (78's Enemy_baker,
    /// 100 HP, a paddle) fights in melee while Fin throws fire from the left and the right. Fin is the mod's own shots
    /// (<see cref="Barrage"/>): the fire caster's fireball with the persistent cast, never Fin's scene-only one.
    /// </summary>
    public static class Bakery
    {
        /// <summary>The Baker: scene 78 (Gameplay.Bestiary). No other captured family stands in for him.</summary>
        public const string Family = "baker";

        /// <summary>
        /// Fin's own scream as he throws (playtest: "doesn't include the child screaming for throwing fireballs"). It is only
        /// in scene 78's bank (and Greely's), so the Bakery borrows that bank while it runs.
        /// </summary>
        public const string FinBank = "CH05_03g_quest_freebird", FinScream = "VO_story_5_03g_quest_freebird_fin_attack";

        public static string FamilyOf(ICollection<string> captured) => captured != null && captured.Contains(Family) ? Family : null;

        /// <summary>By the tier ahead (2 or more): his story's 100 HP before tier 2, then a tenth more a tier, as a champion grows.</summary>
        public static float HpMul(int tier) => Escalation.ChampionHpMul(tier - 1);

        /// <summary>Seconds from one of Fin's casts to the next: 8 before tier 2, one less a tier, never under 4.</summary>
        public static float CastGap(int tier) => Math.Max(4f, 10f - tier);

        /// <summary>Fin's first cast this long into the fight, so the Baker walks in first.</summary>
        public const float FirstCast = 6f;

        /// <summary>A cap, so a stalled fight still ends: 120 s before tier 2, 15 s more a tier, at most 180.</summary>
        public static float Seconds(int tier) => Math.Min(180f, 90f + 15f * tier);

        /// <summary>Fin's bearing for cast <paramref name="cast"/>: left and right in turn, from <paramref name="first"/> (-1 or 1).</summary>
        public static float Flank(int cast, int first) => (cast % 2 == 0 ? first : -first) * Barrage.FlankDeg;
    }
}
