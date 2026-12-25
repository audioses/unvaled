using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The v1 rotation (DESIGN §6). Role prefixes are the scene rosters from the research notes; the M1 capture log
    /// confirms the exact template keys.
    /// </summary>
    public static class Arenas
    {
        public static readonly ArenaDef Training = new ArenaDef
        {
            Id = "training", Scene = "Player_Equipment_DEMO", FamilyCallout = Cue.FamilyWarriors, ChampionHint = Cue.HintAttack,
            Roles = new[] { R("Enemy_warrior_captain01", EnemyRole.Champion), R("Enemy_warrior_knight", EnemyRole.Veteran),
                            R("Enemy_streetfighter", EnemyRole.Veteran), R("Enemy_warrior", EnemyRole.Basic) },
            ChampionKey = "Enemy_warrior_captain01", ChampionHpMul = 1.75f, ChampionHitResist = 1,   // the Captain (resist from Tier 2: RunRules.ChampionHitResist)
            // Playtest: one kind of warrior all round long (Deviations 131, 132). Humans only.
            Guests = new[] { RiverRaid.Family, Bestiary.FireFamily, "raiders", "bandits", "trappers", "deserters", "archers", "street_fighters" },
        };

        public static readonly ArenaDef Wolves = new ArenaDef
        {
            Id = "wolves", Scene = "CH02_06a_combat_wolves", FamilyCallout = Cue.FamilyWolves, ChampionHint = Cue.HintCombos,
            Roles = new[] { R("Enemy_wolf", EnemyRole.Basic) },
            ChampionKey = "Enemy_wolf", ChampionHpMul = 4f, ChampionTrait = "ironhide",   // the Alpha: a wolf
            // NEXT-MILESTONE §1.4 pairings; the caster MILESTONE-4 [G]; the shade from Tier 3, as 73's woods field it with wolves.
            Guests = new[] { "bear", "nether_wolves", "undead", Bestiary.FireFamily, "shade", "trappers", "bandits" },
        };

        public static readonly ArenaDef Yard = new ArenaDef
        {
            Id = "yard", Scene = "CH06_03_combat_stores", FamilyCallout = Cue.FamilySoldiers, ChampionHint = Cue.HintShield,
            Roles = new[] { R("Enemy_warrior_knight", EnemyRole.Champion), R("Enemy_warrior_ranged", EnemyRole.Ranged),
                            R("Enemy_warrior_captain01", EnemyRole.Veteran), R("Enemy_warrior", EnemyRole.Basic) },
            ChampionKey = "Enemy_warrior_knight", ChampionHpMul = 2.5f, HasRanged = true,
            Guests = new[] { "wolves", RiverRaid.Family, "raiders", "bandits", "trappers", "street_fighters" },   // war hounds; Deviations 131, 132
        };

        public static readonly ArenaDef Ridge = new ArenaDef
        {
            Id = "ridge", Scene = "CH03_10_combat_clansman", FamilyCallout = Cue.FamilyRaiders, ChampionHint = Cue.HintAvoidArrows,
            // Thrower and melee raiders share one name; the ranged split needs the M1 capture log (ARCHITECTURE Deviations 6).
            Roles = new[] { R("Enemy_raider", EnemyRole.Basic) },
            ChampionKey = "Enemy_raider", ChampionHpMul = 3f, ChampionTrait = "charger", HasRanged = true,   // the Clan Chief
            ChampionFamily = Bestiary.RaiderChief,   // MILESTONE-4 §2: 89's Raider Chief when captured, at the raider's HP
            Guests = new[] { "bear", "wolves", Bestiary.FireFamily, "bandits", "captains", "archers", "trappers", "deserters" },   // the caster: MILESTONE-4 [G]; Deviation 132
        };

        // MILESTONE-4 §2, Slice 6: 46's five bandits (20 HP, a sword and Weapon_Bow, the bandits' voices). Opt-in (not in the
        // default Gameplay.Arenas): a sixth arena makes every tier six rounds long, and its templates are checked only in the game.
        public static readonly ArenaDef Bandits = new ArenaDef
        {
            Id = "bandits", Scene = "CH03_08b_combat_bandits", FamilyCallout = Cue.FamilyBandits, ChampionHint = Cue.HintShield,
            // The leader is the plain "Enemy_bandit"; "Enemy_bandit03" is the one the story lets shoot, the archer.
            Roles = new[] { R("Enemy_bandit|", EnemyRole.Champion), R("Enemy_bandit03", EnemyRole.Ranged), R("Enemy_bandit", EnemyRole.Basic) },
            ChampionKey = "Enemy_bandit|", ChampionHpMul = 3.5f, HasRanged = true, RangedShots = 2,   // the bandit leader: 70 HP
            Guests = new[] { "raiders", "captains", "trappers", "deserters", "street_fighters" },   // Deviation 132
        };

        // NEXT-MILESTONE §5: the developers' open-combat demo, nether wolves only. Opt-in (not in the default Gameplay.Arenas):
        // its templates pass EnemyAdapter's checks only in the game, and a scene with none would trip the fail-safe.
        public static readonly ArenaDef Nether = new ArenaDef
        {
            Id = "nether", Scene = "Open_Combat_DEMO", FamilyCallout = Cue.FamilyNetherWolves, ChampionHint = Cue.HintCombos,
            Roles = new[] { R("Enemy_nether_wolf", EnemyRole.Basic) },
            ChampionKey = "Enemy_nether_wolf", ChampionHpMul = 3f,   // the pack leader: a nether wolf (hp20)
        };

        public static readonly ArenaDef Pit = new ArenaDef
        {
            Id = "pit", Scene = "CH07_04_prize", FamilyCallout = Cue.FamilySoldiers, ChampionHint = Cue.HintCombos,
            Roles = new[] { R("Enemy_general", EnemyRole.Champion), R("Enemy_warrior_knight", EnemyRole.Veteran),
                            R("Enemy_warrior_captain", EnemyRole.Veteran) },
            // The General's authored side swipe has a silent swing (Weapon_Hammer_General BossCombo sound is null), so
            // EnemyAdapter switches it off and the hint names his combos instead (ARCHITECTURE Deviation 66). The test
            // option Gameplay.SideSwipes gives it his Single swing (Deviation 103); the hint stays (Deviation 104).
            ChampionKey = "Enemy_general", ChampionHpMul = 1f, CrowdBed = true,
        };

        public static readonly ArenaDef[] All = { Training, Wolves, Yard, Ridge, Nether, Bandits, Pit };

        public static ArenaDef ByScene(string scene) => All.FirstOrDefault(a => a.Scene == scene);

        private static RoleRule R(string prefix, EnemyRole role) => new RoleRule { KeyPrefix = prefix, Role = role };
    }
}
