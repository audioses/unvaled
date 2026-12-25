namespace Unvaled.Core
{
    /// <summary>
    /// The Swamp Thing's pull-under (playtest: "it doesn't pull me underwater"). As at the swamp (scene 35), between
    /// stages it drags the player under, where swings at it break free; held too long, the player starts to drown.
    /// </summary>
    public sealed class Struggle
    {
        /// <summary>Swings that break its hold [G].</summary>
        public const int Swings = 4;
        /// <summary>Seconds under before the first drowning hit, and between the next ones [G].</summary>
        public const float DrownAfter = 6f, DrownEvery = 2f;
        public const int DrownDamage = 4;

        private float _held, _nextDrown = DrownAfter;

        public int Landed { get; private set; }

        public bool Free => Landed >= Swings;

        public void Swing()
        {
            if (!Free) Landed++;
        }

        /// <summary>Time passes under water; returns how many drowning hits fall due.</summary>
        public int Tick(float dt)
        {
            if (Free) return 0;
            _held += dt;
            int due = 0;
            for (; _held >= _nextDrown; _nextDrown += DrownEvery) due++;
            return due;
        }
    }
}
