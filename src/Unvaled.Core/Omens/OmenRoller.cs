using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    public static class OmenRoller
    {
        /// <summary>
        /// A seeded omen allowed in this arena: never the previous one, Volley only with a ranged role captured,
        /// Kindled only once the player owns magic. null when nothing qualifies.
        /// </summary>
        public static OmenDef Roll(ArenaDef arena, ISet<EnemyRole> roles, string lastOmen, bool hasMagic, Rng rng)
        {
            bool ranged = arena.HasRanged && roles.Contains(EnemyRole.Ranged);
            var pool = Omens.All.Where(o => o.Id != lastOmen
                                            && (!o.RequiresRanged || ranged)
                                            && (!o.RequiresMagic || hasMagic)
                                            && !arena.OmenDeny.Contains(o.Id)).ToList();
            return pool.Count == 0 ? null : rng.Pick(pool);
        }
    }
}
