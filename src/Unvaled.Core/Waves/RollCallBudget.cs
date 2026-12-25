namespace Unvaled.Core
{
    /// <summary>
    /// DESIGN §4.5: the roll call never runs longer than 8 s. Every enemy's first bark is owed; elite signatures are
    /// dropped first, then the champion's second bark. Bark lengths are learned as the roll call plays.
    /// </summary>
    public sealed class RollCallBudget
    {
        public const float Seconds = 8f, Gap = 0.5f, DefaultBark = 1f;

        private float _barkTotal;
        private int _barks;

        public float Elapsed { get; private set; }

        public bool Exhausted => Elapsed >= Seconds;

        public float AverageBark => _barks == 0 ? DefaultBark : _barkTotal / _barks;

        public void Tick(float dt) => Elapsed += dt;

        public void Barked(float seconds)
        {
            _barkTotal += seconds;
            _barks++;
        }

        /// <summary>
        /// Whether <paramref name="sounds"/> optional sounds still fit while leaving room for <paramref name="owed"/>
        /// barks (each with its gap) that rank above them.
        /// </summary>
        public bool Allows(int sounds, int owed) => Elapsed + sounds * AverageBark + owed * (AverageBark + Gap) <= Seconds;
    }
}
