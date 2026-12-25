using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// Rush (Deviation 123): one endless fight in one arena. Enemies arrive in batches, each a WaveRecipe plan whose
    /// address climbs a wave per batch and a tier per four, so every batch's cap, HP, damage, guests and bosses come
    /// from the same recipe as a Normal run. The address has one round per tier: each tier's fourth batch is its
    /// champion, and from Tier 2 that champion is a boss (Bosses.Due). The score is the kills.
    /// </summary>
    public static class Rush
    {
        /// <summary>A Rush run files its records under its magic tag plus this, so its bests stay apart.</summary>
        public const string TagSuffix = "+rush";
        /// <summary>The chance a plain batch brings an Arrow storm or a Fireball barrage [G].</summary>
        public const float BarrageChance = 0.3f;
        /// <summary>Deviation 134: the chance a plain basic is a loaded family instead (one after a home basic always is).</summary>
        public const float MixChance = 0.5f;

        /// <summary>
        /// Deviation 140: a plain batch's most alive, 4 at Tier 1 to 6 from Tier 3: three fight and the rest stand ready to
        /// run in as one falls. A champion's batch keeps the usual cap, so the crowd thins for it.
        /// </summary>
        public static int AliveCap(int tier) => Math.Min(3 + tier, Escalation.HardMaxAlive);

        /// <summary>
        /// Deviation 141: how far out a long run-up starts [G]. The game's running steps fade to nothing at 30 m
        /// (SoundbanksInfo MaxAttenuation), so the farthest come out of silence.
        /// </summary>
        public const float FarNear = 18f, FarFar = 30f;
        private const float FarChance = 2f / 3f;

        /// <summary>Metres out the next plain foe starts its run, or 0 for the usual start; never two long ones in a row.</summary>
        public static float RunUp(Rng rng, bool lastWasLong) =>
            lastWasLong || rng.NextFloat() >= FarChance ? 0f : FarNear + (FarFar - FarNear) * rng.NextFloat();

        public static RunAddress Start(int tier) => new RunAddress(tier, 1, 1, 1, RunRules.WavesPerRound);

        /// <summary>The next batch's address: the next wave, or after the champion the next tier.</summary>
        public static RunAddress Next(RunAddress at) =>
            at.IsChampionWave ? new RunAddress(at.Tier + 1, 1, 1, 1, at.WavesPerRound) : RunRules.NextWave(at);

        /// <summary>
        /// One batch, every order walking in (the caller queues the opening too). No omen and no volley: both are a
        /// briefing's promise. A staged boss never comes: its dives need the arena to itself.
        /// </summary>
        /// <param name="arrows">An Arrow storm can be loosed (a captured template holds the enemy bow).</param>
        /// <param name="fire">A Fireball barrage can be loosed (a fire caster was captured).</param>
        public static WavePlan Plan(ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, ISet<string> validTraits, bool hasMagic, Rng rng,
                                    ISet<string> captured, ICollection<string> bossesUsed, bool arrows, bool fire)
        {
            var kinds = new List<BarrageKind>();
            if (arrows) kinds.Add(BarrageKind.Arrows);
            if (fire && at.Tier >= 2) kinds.Add(BarrageKind.Fire);   // as Chaos: fire casters guest from Tier 2
            // Never with a champion: its batch belongs to it, as a Chaos boss wave has no barrage.
            BarrageKind barrage = !at.IsChampionWave && kinds.Count > 0 && rng.NextFloat() < BarrageChance ? rng.Pick(kinds) : BarrageKind.None;
            ISet<string> unstaged = captured == null ? null : new HashSet<string>(captured.Where(id => Bosses.ById(id)?.Staged != true));
            // Chaos's guest rules: any captured family, not only the arena's pairings ("all kinds of enemies").
            WavePlan plan = WaveRecipe.Plan(arena, at, roles, validTraits, null, hasMagic, rng, false, unstaged, bossesUsed,
                                            new ChaosWave { On = true, Barrage = barrage, Rush = true });
            plan.OmenId = null;
            if (!at.IsChampionWave) plan.AliveCap = AliveCap(at.Tier);
            Mix(plan, arena, at, roles, rng, unstaged);
            return plan;
        }

        // Deviation 134 (playtest: "4 of the enemies the same type spawned in a row"): an arena's scene holds one plain enemy,
        // so from the first batch each plain basic may be any family the run loaded (playtest: shades and archers too, "it's
        // random"; the shade still from its MinTier, an archer as a Ranged order only under MaxRanged), never the family of the
        // order before it, and never two home basics in a row. With no guest group the mixed ones come from all around.
        private static void Mix(WavePlan plan, ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, Rng rng, ISet<string> captured)
        {
            if (captured == null) return;
            List<FamilyDef> mix = ChaosDirector.Packs(arena, captured, at.Tier, rush: true);
            if (mix.Count == 0) return;
            EnemyRole basic = WaveRecipe.Resolve(EnemyRole.Basic, roles);
            SpawnOrder[] all = plan.Opening.Concat(plan.Queue).ToArray();
            bool homeBefore = false;
            string before = null;
            for (int i = 0; i < all.Length; i++)
            {
                SpawnOrder o = all[i];
                bool plain = o.Family == null && !o.Champion && o.Boss == null && o.TraitId == null && o.Role == basic;
                if (plain && (homeBefore || rng.NextFloat() < MixChance))
                {
                    bool roomForRanged = all.Count(x => x.Role == EnemyRole.Ranged) < WaveRecipe.MaxRanged;
                    List<FamilyDef> pool = mix.Where(f => f.Id != before && (roomForRanged || !f.Ranged)).ToList();
                    if (pool.Count > 0)
                    {
                        FamilyDef f = rng.Pick(pool);
                        o.Family = f.Id;
                        if (f.Ranged) o.Role = EnemyRole.Ranged;
                    }
                    all[i] = o;
                }
                homeBefore = all[i].Family == null && all[i].Role == basic && !all[i].Champion;
                before = all[i].Family;
            }
            plan.Opening = all.Take(plan.Opening.Length).ToArray();
            plan.Queue = all.Skip(plan.Opening.Length).ToArray();
            if (plan.GuestFamily == null && !all.Any(o => o.Boss != null)) plan.GuestSide = 0;
        }

        // shortcut: the kills ride in Depth.Wave (Tier 0 never occurs in a wave run) so RecordBook needs no new field;
        // give RecordBook a score of its own if Rush ever needs a second number.
        public static Depth Score(int kills) => new Depth(0, 0, kills);

        public static int Kills(Depth d) => d.Wave;
    }
}
