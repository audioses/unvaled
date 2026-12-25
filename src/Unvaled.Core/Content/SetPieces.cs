using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>A round offered between tiers (MILESTONE-4 §1, §3a). Each runs in RunPhase.Hunt, in the hunting forest.</summary>
    public enum SetPiece { Pursuit, Hunt, RiverRaid, Bakery, Shaman, SleepingCamp }

    /// <summary>MILESTONE-4 §3a: one set piece is offered as a tier's last shop closes (<see cref="Hunt.Offered"/>), in turn.</summary>
    public static class SetPieces
    {
        /// <summary>The spec's order: River raid, Pursuit, Bakery, Shaman duel, Sleeping camp, Hunt.</summary>
        public static readonly SetPiece[] Rotation =
            { SetPiece.RiverRaid, SetPiece.Pursuit, SetPiece.Bakery, SetPiece.Shaman, SetPiece.SleepingCamp, SetPiece.Hunt };

        /// <summary>
        /// The next piece to offer, recorded in <paramref name="offered"/>: the first of the rotation not offered yet in
        /// this lap, among the <paramref name="available"/> ones; once all have been offered, a new lap starts. A skipped
        /// offer counts, so the next tier brings the next piece. Null when none is available.
        /// </summary>
        /// With <paramref name="rng"/> (playtest: the story picks it, no offer), a random one of those not played in this lap.
        public static SetPiece? Next(List<SetPiece> offered, ICollection<SetPiece> available, Rng rng = null)
        {
            SetPiece[] open = Rotation.Where(available.Contains).ToArray();
            if (open.Length == 0) return null;
            if (open.All(offered.Contains)) offered.Clear();
            SetPiece[] fresh = open.Where(p => !offered.Contains(p)).ToArray();
            SetPiece next = rng != null ? rng.Pick(fresh) : fresh[0];
            offered.Add(next);
            return next;
        }
    }
}
