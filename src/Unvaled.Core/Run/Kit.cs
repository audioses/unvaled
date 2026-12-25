namespace Unvaled.Core
{
    /// <summary>The player's gear as item asset names. Never null: the game NREs on an empty melee slot.</summary>
    public struct Kit
    {
        /// <summary>NEXT-MILESTONE §2: the volley openings' bow (described, so the character menu can list it).</summary>
        public const string DefaultBow = "Weapon_Bow_Tier_1_PLAYER";

        public string Weapon, Armour, Shield, Bow;

        public Kit(string weapon, string armour, string shield, string bow = DefaultBow)
        {
            Weapon = weapon; Armour = armour; Shield = shield; Bow = bow;
        }
    }
}
