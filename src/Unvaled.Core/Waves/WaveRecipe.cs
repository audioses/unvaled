using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>DESIGN §5.4: who fights in a wave. Deterministic for a given Rng state.</summary>
    public static class WaveRecipe
    {
        /// <summary>Keeps "enemies left" speakable with a single number clip.</summary>
        public const int MaxTotal = 10;
        /// <summary>The game has 8 arrows; more archers would starve each other.</summary>
        public const int MaxRanged = 2;

        /// <param name="roles">Roles with at least one captured template; never empty.</param>
        /// <param name="validTraits">Trait ids whose sounds this arena's templates have.</param>
        /// <param name="volleys">The setup's bow step: volley openings on (NEXT-MILESTONE §2).</param>
        /// <param name="captured">Bestiary family ids with a usable template; null or empty = no guests, no beast champions, no bosses.</param>
        /// <param name="bossesUsed">Boss ids this run has fought (the caller adds the plan's <see cref="WavePlan.Boss"/>).</param>
        /// <param name="chaos">A Chaos run's rules and this wave's events (MILESTONE-3 §3); default = Normal.</param>
        public static WavePlan Plan(ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, ISet<string> validTraits,
                                    string lastOmen, bool hasMagic, Rng rng, bool volleys = false, ISet<string> captured = null,
                                    ICollection<string> bossesUsed = null, ChaosWave chaos = default(ChaosWave))
        {
            WavePlan plan = PlanOf(arena, at, roles, validTraits, lastOmen, hasMagic, rng, captured, bossesUsed, chaos);
            // No shield and no mana in Hunting: a volley only opens a wave with no archer in its opening group.
            // Never with risers: they come up beside a player who has no shield.
            plan.Volley = ((volleys && Volley.Opens(at)) || chaos.Volley) && plan.Opening.All(o => o.Role != EnemyRole.Ranged) && !plan.Rise;
            plan.Barrage = chaos.Barrage;   // held while a volley opening has the bow up (no shield)
            return plan;
        }

        private static WavePlan PlanOf(ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, ISet<string> validTraits,
                                       string lastOmen, bool hasMagic, Rng rng, ISet<string> captured, ICollection<string> bossesUsed,
                                       ChaosWave chaos)
        {
            if (arena == null) throw new ArgumentNullException(nameof(arena));
            if (roles == null || roles.Count == 0) throw new ArgumentException("No captured roles.", nameof(roles));
            // Sorted: string hashing is randomized per process, so set order is not deterministic.
            var traits = (validTraits ?? new HashSet<string>()).Where(id => Traits.ById(id) != null)
                                                              .OrderBy(id => id, StringComparer.Ordinal).ToList();
            return at.IsChampionWave
                ? ChampionWave(arena, at, roles, traits, rng, captured, bossesUsed, chaos.Boss)
                : NormalWave(arena, at, roles, traits, lastOmen, hasMagic, rng, captured, chaos);
        }

        /// <summary>The champion's escorts at a tier (the tier scene's text reads it, so it never lies).</summary>
        public const int PairMinTier = 3;
        public const float PairChance = 0.25f, PairHpMul = 0.7f;

        public static int Escorts(int tier) => Math.Min(Math.Min(1 + (tier - 1) / 2, 3), MaxTotal - 1);

        private static WavePlan ChampionWave(ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, List<string> traits, Rng rng,
                                             ISet<string> captured, ICollection<string> bossesUsed, bool chaosBoss)
        {
            int cap = Escalation.AliveCap(at.Wave, at.Tier, true);
            int escorts = Escorts(at.Tier);
            SpawnOrder escort = Escort(at, roles);
            var champion = new SpawnOrder
            {
                Role = Resolve(EnemyRole.Champion, roles),
                TraitId = arena.ChampionTrait != null && traits.Contains(arena.ChampionTrait) ? arena.ChampionTrait : null,
                HpMul = arena.ChampionHpMul * Escalation.ChampionHpMul(at.Tier),
                DamageBonus = Escalation.DamageBonus(at.Tier),
                HitResist = RunRules.ChampionHitResist(arena.ChampionHitResist, at),
                Champion = true,
                Haste = Escalation.Haste(at.Tier),
            };
            // NEXT-MILESTONE §1.2: from Tier 2 (MILESTONE-3 §1.5) a middle arena's champion may be a beast from the bestiary; escorts stay home.
            // It keeps the home champion's HpMul: the Spawner applies it to the home champion's HP, not the beast's story HP.
            List<FamilyDef> beasts = Bestiary.Champions(arena, at, captured);
            // MILESTONE-3 §1: from Tier 2 the tier's last champion is a boss, at its own authored HP; its adds' side is set now.
            BossDef boss = Bosses.Pick(at, rng, bossesUsed, captured);
            // MILESTONE-3 §3.2: in Chaos any wave 4 from Tier 2 may be a boss, rolled at its camp (ChaosDirector.Boss) so the
            // Ready line can say so; repeats come once the pool runs out (Choose).
            if (boss == null && chaosBoss)
                boss = Bosses.Choose(Bosses.Pool(at.Tier, captured), at.Tier, rng, bossesUsed);
            int addSide = 0;
            if (boss != null)
            {
                champion.Family = champion.Boss = boss.Id;
                champion.HpMul = Escalation.ChampionHpMul(at.Tier);
                champion.TraitId = null;
                champion.HitResist = 0;
                // §1.4c: a staged boss alone, its first body in the opening and the others queued, one alive at a time.
                if (boss.Staged)
                    return new WavePlan
                    {
                        Opening = new[] { champion },
                        Queue = Enumerable.Range(1, boss.Stages.Length - 1).Select(i => { SpawnOrder s = champion; s.Stage = i; return s; }).ToArray(),
                        AliveCap = 1,
                    };
                addSide = rng.Next(2) == 0 ? -1 : 1;
                // Playtest wish: sometimes two bosses at once (Tier 3+), each lighter, with no escorts.
                if (at.Tier >= PairMinTier && rng.NextFloat() < PairChance)
                {
                    List<BossDef> others = Bosses.Pool(at.Tier, captured).Where(b => !b.Staged && b.Id != boss.Id).ToList();
                    if (others.Count > 0)
                    {
                        BossDef b2 = rng.Pick(others);
                        champion.HpMul *= PairHpMul;
                        SpawnOrder second = champion;
                        second.Family = second.Boss = b2.Id;
                        return new WavePlan { Opening = new[] { champion, second }, Queue = new SpawnOrder[0], AliveCap = 2, GuestSide = addSide };
                    }
                }
            }
            else if (beasts.Count > 0 && rng.NextFloat() < Bestiary.ChampionChance)
            {
                FamilyDef f = rng.Pick(beasts);
                champion.Family = f.Id;
                champion.TraitId = null;
                champion.HitResist = 0;
            }
            int openingEscorts = Math.Min(escorts, cap - 1);
            return new WavePlan
            {
                Opening = Enumerable.Repeat(escort, openingEscorts).Concat(new[] { champion }).ToArray(),
                Queue = Enumerable.Repeat(escort, escorts - openingEscorts).ToArray(),
                AliveCap = cap,
                GuestSide = addSide,
            };
        }

        private static WavePlan NormalWave(ArenaDef arena, RunAddress at, ISet<EnemyRole> roles, List<string> traits,
                                           string lastOmen, bool hasMagic, Rng rng, ISet<string> captured, ChaosWave chaos)
        {
            int t = at.Tier, w = at.Wave;
            // A Surprise volley's wave has no omen: the volley's ring and Hunting start would break the omen's promise.
            OmenDef omen = w == 3 && !(t == 1 && at.Round == 1) && !chaos.Volley ? OmenRoller.Roll(arena, roles, lastOmen, hasMagic, rng) : null;

            int total = w == 1 ? 2 + (t - 1) : (w == 2 ? 3 : 4) + (t - 1) + (at.Round - 1) / 2;
            if (omen != null) total += omen.ExtraEnemies + omen.ExtraRanged;
            total = Math.Min(total, MaxTotal);

            int ranged = 0, veterans = 0, elites = 0;
            if (w == 2)
            {
                if (arena.HasRanged) ranged = 1;
                if (t >= 2) { veterans = 1; elites = 1; }
            }
            else if (w == 3)
            {
                veterans = 1;
                elites = t <= 2 ? 1 : 2;
                if (omen != null) ranged += omen.ExtraRanged;
            }
            ranged = Math.Min(ranged, MaxRanged);

            var orders = new List<SpawnOrder>();
            for (int i = 0; i < veterans; i++) orders.Add(Order(Resolve(EnemyRole.Veteran, roles), null, at));
            for (int i = 0; i < elites && traits.Count > 0; i++) orders.Add(Order(Resolve(EnemyRole.Basic, roles), Traits.PickElite(traits, t, rng), at));
            for (int i = 0; i < ranged; i++) orders.Add(Order(Resolve(EnemyRole.Ranged, roles), null, at));
            if (orders.Count > total) orders.RemoveRange(total, orders.Count - total);
            while (orders.Count < total) orders.Add(Order(Resolve(EnemyRole.Basic, roles), null, at));

            // NEXT-MILESTONE §1.2, §8.3: from Tier 2, waves 2-3 roll between the home family alone and one guest family,
            // which replaces plain basics and walks in last, as a group from one side (with the replaced basic's HP: Spawner).
            // MILESTONE-3 §3.2: Chaos guests come from T1 R2, from any captured guest family; still one guest family a wave.
            var guests = new List<SpawnOrder>();
            bool guestWave = (w == 2 || w == 3) && (t >= Bestiary.GuestMinTier || at.Round > 1);   // Deviation 131: Normal too
            List<FamilyDef> families = !guestWave ? new List<FamilyDef>() : chaos.On ? ChaosDirector.Packs(arena, captured, t, chaos.Rush) : Bestiary.Guests(arena, captured, t);
            // MILESTONE-4 §2: a ranged guest (a fire caster) is one of the wave's ranged, never past MaxRanged.
            if (orders.Count(o => o.Role == EnemyRole.Ranged) >= MaxRanged) families.RemoveAll(x => x.Ranged);
            // MILESTONE-4 §3a: arrows cannot hit a shade, so none guests in a Surprise volley's wave.
            if (chaos.Volley) families.RemoveAll(x => Volley.Excluded(x.KeyPrefix));
            // §3.3 Beast pack: every plain basic becomes the pack's family, in place of the guest roll.
            // MILESTONE-4 §3 Rising dead: a pack of the rising family.
            // MILESTONE-4 §3 River ambush: one raft's pirates, boarding as risers rise.
            string packId = chaos.Rise ? Bestiary.RisingFamily : chaos.Board ? RiverRaid.Family : chaos.Pack;
            FamilyDef pack = packId != null && captured != null && captured.Contains(packId) ? Bestiary.ById(packId) : null;
            FamilyDef f = pack ?? (families.Count > 0 && rng.NextFloat() < Bestiary.GuestChance ? rng.Pick(families) : null);
            if (f != null)
            {
                int group = pack == null ? f.Group : chaos.Board ? RiverRaid.PerRaft : MaxTotal;
                EnemyRole basic = Resolve(EnemyRole.Basic, roles);
                for (int i = orders.Count - 1; i >= 0 && guests.Count < group; i--)
                {
                    if (orders[i].Role != basic || orders[i].TraitId != null) continue;
                    SpawnOrder g = Order(f.Ranged ? EnemyRole.Ranged : basic, null, at);
                    g.Family = f.Id;
                    guests.Add(g);
                    orders.RemoveAt(i);
                }
                // MILESTONE-4 §2: a group of two or more has its elite last (the undead's knight), at its own authored HP.
                if (f.Elite != null && guests.Count >= 2 && captured.Contains(f.Elite))
                {
                    SpawnOrder k = guests[guests.Count - 1];
                    k.Family = f.Elite;
                    guests[guests.Count - 1] = k;
                }
            }
            bool rise = (chaos.Rise || chaos.Board) && pack != null && guests.Count > 0;
            rng.Shuffle(orders);
            // §3.3 Surprise volley: archers stay out of the opening (a volley opens with none there); OrderBy is stable.
            if (chaos.Volley) orders = orders.OrderBy(o => o.Role == EnemyRole.Ranged ? 1 : 0).ToList();

            int cap = Escalation.AliveCap(w, t, false);
            int opening = Math.Min(w == 3 ? 3 : 2, cap);
            // Chaos guests (a Beast pack, or §3.2's from T1, before any veteran) may leave too few others to open the wave, or
            // a lone archer: guests fill the opening first, ahead of the archers a volley holds back, and stand in the roll
            // call; the rest walk in as the guest group from one side. A Normal wave always keeps enough. Risers never stand
            // in the opening: each comes up in a slot after the briefing, so a rising wave may open with a lone archer or no one.
            if (chaos.On && !rise)
            {
                int fill = Math.Min(guests.Count, Math.Max(0, opening - orders.Count(o => o.Role != EnemyRole.Ranged)));
                orders.InsertRange(0, guests.Take(fill));
                guests = guests.Skip(fill).ToList();
            }
            opening = Math.Min(opening, orders.Count);
            return new WavePlan
            {
                Opening = orders.Take(opening).ToArray(),
                Queue = orders.Skip(opening).Concat(guests).ToArray(),
                AliveCap = cap,
                OmenId = omen?.Id,
                GuestSide = guests.Count == 0 ? 0 : rng.Next(2) == 0 ? -1 : 1,
                Rise = rise,
                Board = rise && chaos.Board,
            };
        }

        private static SpawnOrder Order(EnemyRole role, string traitId, RunAddress at)
        {
            float hp = Escalation.EnemyHpMul(at);
            if (traitId != null) hp *= Traits.ById(traitId).HpMul;
            return new SpawnOrder { Role = role, TraitId = traitId, HpMul = hp, DamageBonus = Escalation.DamageBonus(at.Tier), Haste = Escalation.Haste(at.Tier) };
        }

        /// <summary>One champion escort; also the extra escort queued at the champion's phase 2 (DESIGN §6).</summary>
        public static SpawnOrder Escort(RunAddress at, ISet<EnemyRole> roles) => Order(Resolve(EnemyRole.Basic, roles), null, at);

        /// <summary>
        /// What the champion's phase 2 queues: one home escort, or a boss's adds from its add family (MILESTONE-3 §1.1),
        /// guest orders that take the home escort's HP and walk in from the plan's GuestSide.
        /// </summary>
        public static SpawnOrder[] PhaseTwo(RunAddress at, ISet<EnemyRole> roles, string boss, ISet<string> captured)
        {
            BossDef b = Bosses.ById(boss);
            SpawnOrder escort = Escort(at, roles);
            if (b != null && b.Adds == null) return new SpawnOrder[0];   // §1.3: the Guardian calls no one
            if (b == null || captured == null || !captured.Contains(b.Adds)) return new[] { escort };
            escort.Family = b.Adds;
            return Enumerable.Repeat(escort, b.AddCount).ToArray();
        }

        /// <summary>A missing role falls back to Basic, then Veteran (the Pit has no basics; Wolf Hollow is wolves only).</summary>
        public static EnemyRole Resolve(EnemyRole wanted, ISet<EnemyRole> roles)
        {
            if (roles.Contains(wanted)) return wanted;
            if (roles.Contains(EnemyRole.Basic)) return EnemyRole.Basic;
            if (roles.Contains(EnemyRole.Veteran)) return EnemyRole.Veteran;
            return roles.Min();
        }
    }
}
