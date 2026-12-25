using System.Linq;

namespace Unvaled.Core
{
    /// <summary>MILESTONE-4 §3: a Chaos wave's projectile event.</summary>
    public enum BarrageKind { None, Arrows, Fire }

    /// <summary>
    /// MILESTONE-4 §3 Arrow storm and Fireball barrage: volleys the mod looses at the player during one wave, through the
    /// game's ProjectileManager. Each shot is drawn (or cast) where it leaves from, heard there for <see cref="WindUp"/>,
    /// and goes through the thrown-weapon gate like an enemy's throw: at Learning two never fly at once and the next waits
    /// for the last one's landing plus <see cref="Fairness.Gap"/>; at Pressure a fire volley's other flank may fly beside it.
    /// </summary>
    public static class Barrage
    {
        /// <summary>Metres out the shots leave from, and seconds from a shot's draw or cast to its release.</summary>
        public const float Distance = 15f, WindUp = 1f;
        /// <summary>
        /// Metres out the mod's fireballs (a fire volley, Fin, the shaman) are cast from. Their cast and release sit on
        /// GamePlay_SFX's NPC magic attenuation (about -0.7 of its range at 15 m, -0.6 at 10 m) and their flight loop on a
        /// steeper one that is near its floor beyond 9 m, so at 15 m the playtest heard none of it.
        /// </summary>
        public const float FireDistance = 10f;
        /// <summary>Seconds from the fight's start to the first volley, and from a volley's last shot to the next volley.</summary>
        public const float FirstVolley = 6f, VolleyGap = 10f;
        public const int MinShots = 3, MaxShots = 5;
        /// <summary>A fire volley alternates between the two flanks, this far off centre.</summary>
        public const float FlankDeg = 50f;
        /// <summary>The enemy bow (sharedassets21, held by most human templates and the undead); its sounds are persistent.</summary>
        public const string ArrowStats = "Weapon_Bow";

        // The front half only, as a volley opening's: a turn to block stays short.
        private static readonly float[] ArrowBearings = { -90f, -45f, 0f, 45f, 90f };

        /// <summary>One volley's bearings, a shot each: an arrow volley from one bearing, a fire volley alternating flanks.</summary>
        public static float[] Volley(BarrageKind kind, Rng rng)
        {
            int shots = MinShots + rng.Next(MaxShots - MinShots + 1);
            if (kind == BarrageKind.Arrows)
                return Enumerable.Repeat(rng.Pick(ArrowBearings), shots).ToArray();
            float side = rng.Next(2) == 0 ? -1f : 1f;
            return Enumerable.Range(0, shots).Select(i => (i % 2 == 0 ? side : -side) * FlankDeg).ToArray();
        }

        /// <summary>A shot at this speed gives the full projectile warning (wind-up plus flight).</summary>
        public static bool Fair(float speed) =>
            Fairness.AtRelease(PressureLevel.Learning, 0f, default(Threat), new Threat[0], true, WindUp, Distance, speed) == ProjectileCall.Release;
    }
}
