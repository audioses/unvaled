using System;

namespace Unvaled.Core
{
    /// <summary>An elite trait (DESIGN §5.2).</summary>
    public sealed class TraitDef
    {
        public string Id;
        /// <summary>Sounds and data the template must have; a trait whose sounds are missing is never rolled.</summary>
        public Capability Requires;
        public float HpMul;
        /// <summary>
        /// The roll-call signature, played in order with the template's OWN sounds (one flag = one sound slot),
        /// so it is a list of capabilities rather than catalogue cues.
        /// </summary>
        public Capability[] Signature;
        public Action<EnemyTuning> Apply;
    }
}
