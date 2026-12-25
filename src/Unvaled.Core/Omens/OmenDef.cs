using System;

namespace Unvaled.Core
{
    /// <summary>A wave-3 modifier (DESIGN §5.3).</summary>
    public sealed class OmenDef
    {
        public string Id;
        public Cue Announce;
        public bool RequiresRanged, RequiresMagic;
        public int ExtraEnemies, ExtraRanged;
        /// <summary>0 = the normal spawn arc; otherwise the widened arc in degrees (Surrounded).</summary>
        public float SpreadDeg;
        /// <summary>Applied to every enemy of the wave whose template has every <see cref="Requires"/> sound; null = none.</summary>
        public Action<EnemyTuning> Apply;
        /// <summary>The sounds that make <see cref="Apply"/> audible (DESIGN §5.3: Braggarts needs a taunt voice).</summary>
        public Capability Requires;
        public bool FullManaAtStart;
    }
}
