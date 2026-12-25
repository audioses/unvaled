using System;

namespace Unvaled.Core
{
    /// <summary>The setup chain's magic step (NEXT-MILESTONE §3): earn it as spoils, train a spell, or fight without.</summary>
    public enum MagicTrack { Earn, Flame, Wall, Both, None }

    /// <summary>NEXT-MILESTONE §3.1–3.2: what a magic track starts the run with, offers as spoils and files its records under.</summary>
    public static class MagicTraining
    {
        /// <summary>Tier 1 flame is silent on impact (the fire impact needs a damage bonus above 0), so 2 is the default.</summary>
        public const int DefaultTier = 2;

        public static bool Trains(MagicTrack t) => t == MagicTrack.Flame || t == MagicTrack.Wall || t == MagicTrack.Both;

        public static bool HasFlame(MagicTrack t) => t == MagicTrack.Flame || t == MagicTrack.Both;

        public static bool HasWall(MagicTrack t) => t == MagicTrack.Wall || t == MagicTrack.Both;

        /// <summary>A spoils side offers its spell on Earn, and on a training track only for a trained spell.</summary>
        public static bool OffersFlame(MagicTrack t) => t == MagicTrack.Earn || HasFlame(t);

        public static bool OffersWall(MagicTrack t) => t == MagicTrack.Earn || HasWall(t);

        /// <summary>
        /// The spoils are a real choice only when a side offers a spell tier; with every offered spell at the top tier
        /// (or none offered) both sides would pay the same copper, so the loot is paid without asking.
        /// </summary>
        public static bool SpoilsChoice(MagicTrack t, int fireSword, int fireWall) =>
            (OffersFlame(t) && RunRules.NextMagicTier(fireSword).HasValue) || (OffersWall(t) && RunRules.NextMagicTier(fireWall).HasValue);

        /// <summary>The trained spells at <paramref name="tier"/>, and both relics (hit and block mana) at the same tier.</summary>
        public static void Apply(RunState r, MagicTrack t, int tier)
        {
            tier = Math.Max(1, Math.Min(tier, RunRules.MaxMagicTier));
            bool trains = Trains(t);
            r.Magic = t;
            r.FireSword = HasFlame(t) ? tier : 0;
            r.FireWall = HasWall(t) ? tier : 0;
            r.HitMana = r.BlockMana = trains ? tier : 0;
            r.MagicTag = Tag(t, tier);
        }

        /// <summary>The records tag: "" for Earn (every older record), "none", or the track and tier ("flame2").</summary>
        public static string Tag(MagicTrack t, int tier) =>
            t == MagicTrack.Earn ? "" : t == MagicTrack.None ? "none" : t.ToString().ToLowerInvariant() + tier;

        /// <summary>The magic a records tag was made from, its mode suffix ignored: a restart reads the last run's own best.</summary>
        public static MagicTrack Picked(string tag, out int tier)
        {
            tier = DefaultTier;
            string magic = (tag ?? "").Split('+')[0];
            foreach (MagicTrack t in new[] { MagicTrack.None, MagicTrack.Flame, MagicTrack.Wall, MagicTrack.Both })
                for (int i = 1; i <= RunRules.MaxMagicTier; i++)
                    if (Tag(t, i) == magic) { tier = i; return t; }
            return MagicTrack.Earn;
        }
    }
}
