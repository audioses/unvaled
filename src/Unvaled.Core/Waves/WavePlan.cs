using System.Linq;

namespace Unvaled.Core
{
    /// <summary>One enemy to spawn. HpMul and DamageBonus are final: escalation and trait already applied.</summary>
    public struct SpawnOrder
    {
        public EnemyRole Role;
        public string TraitId;      // null = no trait
        public float HpMul;
        public int DamageBonus;
        /// <summary>At least this hit resist (0 = authored); clamped by Fairness at spawn.</summary>
        public int HitResist;
        public bool Champion;
        /// <summary>A bestiary family id (Bestiary.All), or null for the arena's own family.</summary>
        public string Family;
        /// <summary>A boss id (Bosses.All): its family's template at its own authored HP × HpMul, not the home champion's.</summary>
        public string Boss;
        /// <summary>A staged boss's body, an index into its BossDef.Stages (MILESTONE-3 §1.4c); 0 otherwise.</summary>
        public int Stage;
        /// <summary>Escalation.Haste at its tier (0 or 1 = none): faster feet, shorter rests; applied and clamped at spawn.</summary>
        public float Haste;
    }

    public sealed class WavePlan
    {
        /// <summary>Spawned frozen for the roll call, in roll-call order (the champion last).</summary>
        public SpawnOrder[] Opening;
        /// <summary>Walks in as enemies fall, in order.</summary>
        public SpawnOrder[] Queue;
        public int AliveCap;
        public string OmenId;       // null = no omen
        /// <summary>NEXT-MILESTONE §2: opens in Hunting control (bow) from volley bearings; no ranged role in the opening.</summary>
        public bool Volley;
        /// <summary>The side the guest group, or a boss's phase-2 adds, walk in from: -1 left, 1 right, 0 neither.
        /// Nonzero does not mean guests (a boss plan sets it with none): GuestCount says whether there are any.</summary>
        public int GuestSide;
        /// <summary>MILESTONE-4 §3 Rising dead: the guests (the rising family and its elite, all queued) rise in a free melee slot, one at a time.</summary>
        public bool Rise;
        /// <summary>MILESTONE-4 §3 River ambush: with Rise, the risers are one raft's pirates, who board once it rows in and hits.</summary>
        public bool Board;
        /// <summary>MILESTONE-4 §3 Arrow storm or Fireball barrage: the mod looses volleys during the wave (<see cref="Core.Barrage"/>).</summary>
        public BarrageKind Barrage;

        public int Total => Opening.Length + Queue.Length;

        /// <summary>The wave's bestiary family (guest group, beast champion or boss), or null when it is the arena's own alone.
        /// Check Boss first: a boss plan's is the boss's own family, not a guest group.</summary>
        public string GuestFamily => Opening.Concat(Queue).Select(o => o.Family).FirstOrDefault(f => f != null);

        /// <summary>The wave's boss id, or null.</summary>
        public string Boss => Opening.Concat(Queue).Select(o => o.Boss).FirstOrDefault(b => b != null);

        /// <summary>How many of the wave's queued plain orders are guests (a beast champion is not one). A Chaos Beast pack may
        /// also fill the opening with its family; those stand in the roll call and are not counted here.</summary>
        public int GuestCount => Queue.Count(o => o.Family != null && !o.Champion);
    }
}
