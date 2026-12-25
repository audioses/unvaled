using System;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>DESIGN §5.3.</summary>
    public static class Omens
    {
        public static readonly OmenDef Surrounded = new OmenDef
        {
            Id = "surrounded", Announce = Cue.OmenSurrounded, ExtraEnemies = 1, SpreadDeg = SpawnRing.SurroundedDeg,
        };

        public static readonly OmenDef Volley = new OmenDef
        {
            Id = "volley", Announce = Cue.OmenVolley, RequiresRanged = true, ExtraRanged = 1,
        };

        public static readonly OmenDef Braggarts = new OmenDef
        {
            Id = "braggarts", Announce = Cue.OmenBraggarts, Apply = Traits.Braggart.Apply, Requires = Traits.Braggart.Requires,
        };

        public static readonly OmenDef Iron = new OmenDef
        {
            Id = "iron", Announce = Cue.OmenIron, Apply = t => t.HitResist = Math.Min(t.HitResist + 1, Fairness.MaxHitResist),
        };

        public static readonly OmenDef Kindled = new OmenDef
        {
            Id = "kindled", Announce = Cue.OmenKindled, RequiresMagic = true, FullManaAtStart = true,
        };

        public static readonly OmenDef[] All = { Surrounded, Volley, Braggarts, Iron, Kindled };

        public static OmenDef ById(string id) => All.FirstOrDefault(o => o.Id == id);
    }
}
