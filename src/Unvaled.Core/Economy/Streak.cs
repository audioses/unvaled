namespace Unvaled.Core
{
    /// <summary>Kills without taking damage. Heard, never spoken: the tier is the number of coin clinks per kill.</summary>
    public sealed class Streak
    {
        public Streak(int kills = 0) { Kills = kills; }

        public int Kills { get; private set; }

        /// <summary>0–2 kills → 1, 3–5 → 2, 6+ → 3.</summary>
        public int Tier => Kills >= 6 ? 3 : Kills >= 3 ? 2 : 1;

        public void OnKill() => Kills++;

        public void OnDamaged() => Kills = 0;
    }
}
