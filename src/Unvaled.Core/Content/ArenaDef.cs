namespace Unvaled.Core
{
    /// <summary>One arena of the rotation (DESIGN §6). Only scenes in the Arenas table can ever be loaded.</summary>
    public sealed class ArenaDef
    {
        public string Id, Scene;
        public Cue FamilyCallout, ChampionHint;
        /// <summary>Template-key prefix → role; the first match wins, so list specific prefixes first.</summary>
        public RoleRule[] Roles;
        public string ChampionKey;
        public float ChampionHpMul;
        /// <summary>The champion's hit resist is raised to at least this (0 = authored); Fairness caps it.</summary>
        public int ChampionHitResist;
        /// <summary>null = the champion keeps its authored kit.</summary>
        public string ChampionTrait;
        /// <summary>A bestiary family (Bestiary.All id) whose template is the champion when captured, at the home champion's HP and
        /// with its trait; null or not captured: <see cref="ChampionKey"/>'s template (MILESTONE-4 §2: the Ridge's Raider Chief).</summary>
        public string ChampionFamily;
        /// <summary>The arena's Ranged templates shoot at least this many times before walking in; 0 = as authored
        /// (46's bandits are scripted: only one of them shoots on its own).</summary>
        public int RangedShots;
        public bool HasRanged, CrowdBed;
        public string[] OmenDeny = new string[0];
        /// <summary>Bestiary families that may join this arena's waves (Bestiary.All ids); empty = pure home family.</summary>
        public string[] Guests = new string[0];

        /// <summary>The role of a captured template, or null when the key matches no rule (the template is unused).</summary>
        public EnemyRole? RoleFor(string templateKey)
        {
            if (templateKey == null || Roles == null) return null;
            foreach (RoleRule r in Roles)
                if (templateKey.StartsWith(r.KeyPrefix, System.StringComparison.Ordinal)) return r.Role;
            return null;
        }
    }

    public sealed class RoleRule
    {
        public string KeyPrefix;
        public EnemyRole Role;
    }
}
