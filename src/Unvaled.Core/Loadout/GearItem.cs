namespace Unvaled.Core
{
    public enum GearSlot { Weapon, Armour, Shield }

    public enum Archetype { LightBlade, HeavyBlade, Blunt, Light, Heavy, Shield }

    /// <summary>A stock, game-described item (critic C10: undescribed items crash the character menu).</summary>
    public sealed class GearItem
    {
        public string Asset;
        public GearSlot Slot;
        public int Cost;
        public Archetype Archetype;
        public Cue Sting;
    }

    /// <summary>One side of a setup-chain choice (DESIGN §4.2).</summary>
    public sealed class SetupOption
    {
        public GearSlot Slot;
        public Cue Label, Selected;
        public string Asset;
        /// <summary>Spoken by live speech in place of the clips.</summary>
        public string Name;
        /// <summary>Deviation 136: a weapon starter's line, the weapons a Rush's step-ups climb in order (the first is Asset).</summary>
        public string[] Branch;
        /// <summary>Offered only in a Rush: it starts on another starter's weapon, so it differs only in its branch.</summary>
        public bool RushOnly;
    }
}
