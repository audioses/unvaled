namespace Unvaled.Core
{
    /// <summary>
    /// The SAFE/CARE enemy knobs the mod may change. Telegraph timings (LOCK) are deliberately absent:
    /// they can never be lowered, so they are not knobs.
    /// </summary>
    public sealed class EnemyTuning
    {
        public int Hp, HitResist, MaxTaunts, RangedBeforeMeleeMin, RangedBeforeMeleeMax;
        public float BlockChance, CounterChance, TauntChance, ChargeIn, ComboChance, ChargeThrow, CooldownMin, CooldownMax, PostBlock;
        public bool Teleport;
        /// <summary>Multiplies the enemy's walk, run and sneak speeds. Not read from the template: 1 is authored.</summary>
        public float SpeedMul = 1f;

        public EnemyTuning Clone() => (EnemyTuning)MemberwiseClone();
    }
}
