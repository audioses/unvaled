namespace Unvaled.Core
{
    /// <summary>What killed the player, recorded by the Player.NotifyHit prefix.</summary>
    public struct DeathContext
    {
        public bool Projectile, AttackerCountering, AttackerCharging;
        /// <summary>float.PositiveInfinity when the player never blocked this run.</summary>
        public float SecondsSinceLastBlock;
    }

    /// <summary>DESIGN §9.1: the game's own retry coaching, aimed at the actual mistake. First matching row wins.</summary>
    public static class DeathTips
    {
        public const float NoBlockSeconds = 15f;

        public static Cue Classify(DeathContext c)
        {
            if (c.AttackerCountering) return Cue.TipPatterns;
            if (c.Projectile) return Cue.TipAvoid;
            if (c.AttackerCharging) return Cue.TipMoveQuick;
            if (c.SecondsSinceLastBlock > NoBlockSeconds) return Cue.TipShield;
            return Cue.TipCareful;
        }
    }
}
