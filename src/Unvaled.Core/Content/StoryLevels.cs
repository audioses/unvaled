using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Unvaled.Core
{
    /// <summary>One entry of the level select: a build scene played as the story plays it.</summary>
    public sealed class StoryLevel
    {
        public string Scene, Name;
        /// <summary>The game's own spoken label (its dev Jump menu or Tutorials menu), or null.</summary>
        public string Clip;
        /// <summary>1 to 7; 0 for the standalone tutorials and demos, which set up their own kit as the game's Tutorials menu does.</summary>
        public int Chapter;
        /// <summary>Its place in the story for the flag and tier rules ("CH04_03z"), parsed from the scene unless given.</summary>
        public string Key;
    }

    /// <summary>The magic tiers a level starts with at least.</summary>
    public struct MagicFloor
    {
        public int Flame, Wall, Block, Hit;
        public override string ToString() => "flame " + Flame + ", wall " + Wall + ", block mana " + Block + ", hit mana " + Hit;
    }

    /// <summary>
    /// Level select, Tier 1 (Deviation 120): the linear story levels, cutscenes, choice scenes, TUTORIAL_* and *_DEMO
    /// scenes, in build order (tools/scenes.txt). Hubs and the levels that switch much by flag are left out. A story level
    /// starts with the flags, magic tiers and gear of a main-path playthrough up to it.
    /// </summary>
    public static class StoryLevels
    {
        public const int TutorialsChapter = 0, Chapters = 7;
        /// <summary>The menu group of <see cref="Experimental"/>: listed last, its levels keep their real chapter.</summary>
        public const int ExperimentalGroup = -1;

        public static readonly StoryLevel[] All =
        {
            L(1, "CH1_01_intro", "Intro", "1_01_intro"),
            L(1, "CH1_02_tutorial_basics", "Basics tutorial", "1_02_tutorial_basic"),
            L(1, "CH1_05_combat_wolves", "Wolves", "1_05_combat_wolves"),
            L(1, "CH1_06_cine_shepherd_intro", "The Shepherd, cutscene", "1_06_cine_shepherd_intro"),
            L(1, "CH1_07_tutorial_swing_timing", "Swing timing tutorial", "1_07_tutorial_swing_timing"),
            L(1, "CH1_08_combat_warriors", "Warriors", "1_08_combat_warriors"),
            L(1, "CH1_09_cine_camp", "Camp, cutscene", "1_09_cine_camp"),
            L(1, "CH1_10_tutorial_shield", "Shield tutorial", "1_10_tutorial_shield"),
            L(1, "CH1_11_action_camp", "The camp", "1_11_action_camp"),

            L(2, "CH02_03b_quest_trappers", "Trappers quest", "2_03b_quest_trappers"),
            L(2, "CH02_03c_quest_rats", "Rats quest", "2_03c_quest_rats"),
            L(2, "CH02_03d_quest_honey", "Honey quest", "2_03d_quest_honey"),
            L(2, "CH02_04_cine_camp", "Camp, cutscene", "2_04_cinema_camp"),
            L(2, "CH02_04b_tutorial_hunting", "Hunting tutorial", "2_04b_tutorial_hunting"),
            L(2, "CH02_05_action_hunting", "The hunt", "2_05_action_hunting"),
            L(2, "CH02_06_combat_ambush", "Ambush", "2_06_combat_ambush"),
            L(2, "CH02_06_tutorial_heavy", "Heavy attack tutorial", "2_06_tutorial_heavy"),
            L(2, "CH02_06a_combat_wolves", "Wolves", "2_06a_combat_wolves"),
            L(2, "CH02_07_action_fire", "The fire", "2_07_action_fire"),
            L(2, "CH02_08_combat_rescue", "Rescue", "2_08_combat_rescue"),
            L(2, "CH02_09_cine_reward", "Reward, cutscene", "2_09_cine_reward"),
            L(2, "CH02_10_tutorial_combos", "Combos tutorial", "2_10_tutorial_combos"),

            L(3, "CH03_01_cine_gorge", "The gorge, cutscene", "3_01_cine_gorge"),
            L(3, "CH03_02_combat_ferry", "The ferry", "3_02_combat_ferry"),
            L(3, "CH03_03_hunting", "Rivertown hunt", "3_03_hunting"),
            L(3, "CH03_04a_quest_save_son", "Save the son", "3_04a_quest_save_son"),
            L(3, "CH03_04a_quest_save_son_SisterEnd", "Save the son, sister's ending", null),
            L(3, "CH03_04a_quest_save_son_UncleEnd", "Save the son, uncle's ending", null),
            L(3, "CH03_04b_quest_swamp_thing", "The swamp thing", "3_04b_quest_swamp"),
            L(3, "CH03_04c_quest_sting", "The sting", "3_04c_quest_sting"),
            L(3, "CH03_04d_quest_iron_choice", "Iron quest", "3_04d_quest_iron"),
            L(3, "CH03_04d_quest_iron_blood", "Iron quest, blood", null),
            L(3, "CH03_04d_quest_iron_cart", "Iron quest, cart", null),
            L(3, "CH03_04e_quest_horse", "Horse quest", "3_04e_quest_horse"),
            L(3, "CH03_05_cine_oldwoman", "The old woman, cutscene", "3_05_cine_oldwoman"),
            L(3, "CH03_06_action_chase", "The chase", "3_06_action_chase"),
            L(3, "CH03_07_cine_hovel", "The hovel, cutscene", "3_07_cine_hovel"),
            L(3, "CH03_08_choice", "Path choice", "3_08_path_choice"),
            L(3, "CH03_08a_combat_neather_bear", "Nether bear", "3_08a_combat_nether_bear"),
            L(3, "CH03_08b_combat_bandits", "Bandits", "3_08b_combat_bandits"),
            L(3, "CH03_09_cine_twins", "The twins, cutscene", "3_09_cine_twins"),
            L(3, "CH03_09a_tutorial_sheild_break", "Shield break tutorial", "3_09a_tutorial_shield_break"),
            L(3, "CH03_10_combat_clansman", "Clansmen", "3_10_combat_clans"),

            L(4, "CH04_01_cine_hubby", "Hubby, cutscene", "4_01_cine_hubby"),
            L(4, "CH04_03a_quest_temple_intro", "Temple, intro", null),
            L(4, "CH04_03a_quest_temple", "The temple", "4_03a_quest_temple"),
            L(4, "CH04_03d_quest_camp", "Camp quest", "4_03d_quest_camp"),
            L(4, "CH04_03d_tutorial_fire_sword", "Flame sword tutorial", "4_03d_tutorial_fire_sword"),
            L(4, "CH04_03e_quest_escort_INTRO", "Escort, intro", null),
            L(4, "CH04_03e_quest_escort", "Escort", "4_03e_quest_escort"),
            L(4, "CH04_03e_quest_escort_OUTRO", "Escort, ending", null),
            L(4, "CH04_03f_quest_mine", "The mine", "4_03f_quest_mine"),
            L(4, "CH04_03f_tutorial_fire_shield", "Fire wall tutorial", "4_03f_tutorial_fire_shield"),
            L(4, "CH04_03_GATE_vision", "Vision", null, "CH04_03z"),   // after every CH04_03 quest
            L(4, "CH04_04_path_choice", "Path choice", "4_04_path_choice"),
            L(4, "CH04_04b_magic_tutorial_ridge", "Magic tutorial, ridge", "4_04b_magic_tutorial_ridge"),
            L(4, "CH04_04a_magic_tutorial_road", "Magic tutorial, road", "4_04a_magic_tutorial_road"),
            L(4, "CH04_06_vision", "Vision 2", null),
            L(4, "CH04_06_action_bridge", "The bridge", "4_06_action_bridge"),

            L(5, "CH05_01_cine_greely", "Greely, cutscene", "5_01_cine_greely"),
            L(5, "CH05_02_hunting", "Greely hunt", "5_02_hunting"),
            L(5, "CH05_03c_quest_sister", "Sister quest", "5_03c_quest_sister"),
            L(5, "CH05_03e_quest_baker", "Baker quest", "5_03e_quest_baker"),
            L(5, "CH05_03f_quest_townrelic", "Town relic", "5_03f_quest_townrelic"),
            L(5, "CH05_03g_quest_freebird", "Freebird", "5_03g_quest_freebird"),
            L(5, "CH05_05b_path_woods", "The woods", "5_05b_path_woods"),
            L(5, "CH05_05c_path_road_dog", "The road, with the dog", null),

            L(6, "CH06_01_cine_crossroads", "Crossroads, cutscene", "6_01_cine_crossroads"),
            L(6, "CH06_04_cine_gate", "The gate, cutscene", "6_04_GATE"),
            L(6, "CH06_05_combat_shaman", "The shaman", "6_05_combat_shaman"),

            L(7, "CH07_01_combat_battle", "The battle", "7_01_combat_battle"),
            L(7, "CH07_04_prize", "The prize", "7_04_combat_prize"),
            L(7, "CH07_05_cine_finale", "Finale, cutscene", "7_05_cine_finale"),

            // The game's Tutorials menu names (and, where it has one, its clip); the demos by their scene.
            T("TUTORIAL_sword", "Sword Tutorial", "VO_menu_tutorial_sword_narrator"),
            T("TUTORIAL_shield", "Shield Tutorial", "VO_menu_tutorial_shield_narrator"),
            T("TUTORIAL_heavy", "Heavy Attack Tutorial", "VO_menu_tutorial_heavy_narrator"),
            T("TUTORIAL_hunting", "Bow Tutorial", "VO_menu_tutorial_bow_narrator"),
            T("TUTORIAL_combos", "Combo Defence Tutorial", "VO_menu_tutorial_combo_narrator"),
            T("TUTORIAL_shield_break", "Guard Break Tutorial", null),
            T("TUTORIAL_fire_shield", "Fire Shield Tutorial", null),
            T("TUTORIAL_flaming_weapon", "Flaming Weapon Tutorial", "VO_menu_tutorial_flame_weapon_narrator"),
            T("Player_Equipment_DEMO", "Equipment demo", "VO_menu_demo_equipment"),
            T("Magic_DEMO", "Magic demo", null),
            T("Swamp_DEMO", "Swamp demo", null),
            T("Open_Combat_DEMO", "Open combat demo", "VO_menu_demo_open_combat"),
        };

        /// <summary>
        /// Left out of Tier 1: the hubs (village, Rivertown, mountain, Greely, Somershire), and the levels that switch much
        /// by flag or choice, which a derived flag set may break.
        /// </summary>
        public static readonly string[] Excluded =
        {
            "CH02_01_village_PART01", "CH02_02_village_PART02", "CH03_03_hub_rivertown", "CH04_02_hub_mountain",
            "CH05_02_hub_greely", "CH06_02_hub_somershire",
            "CH02_03a_quest_cave", "CH04_03b_quest_orchard", "CH04_03c_quest_lake_intro", "CH04_03c_quest_lake",
            "CH04_05_cine_reveal", "CH05_03a_quest_treasure", "CH05_04_path_choice", "CH05_05a_path_road", "CH05_06_darkwood",
            "CH06_03_combat_stores", "CH06_06_sneak", "CH07_02_cine_promise",
        };

        /// <summary>
        /// The player's choice: the <see cref="Excluded"/> levels too, in a last group, with the same derived flags, tiers
        /// and gear (they may get stuck: a hub's quests and gates, or objects a wrong flag hides).
        /// </summary>
        public static readonly StoryLevel[] Experimental =
        {
            L(2, "CH02_01_village_PART01", "Braga village, part 1", null),
            L(2, "CH02_02_village_PART02", "Braga village, part 2", null),
            L(2, "CH02_03a_quest_cave", "Cave quest", null),
            L(3, "CH03_03_hub_rivertown", "Rivertown", null),
            L(4, "CH04_02_hub_mountain", "The mountain", null),
            L(4, "CH04_03b_quest_orchard", "Orchard quest", null),
            L(4, "CH04_03c_quest_lake_intro", "Lake quest, intro", null),
            L(4, "CH04_03c_quest_lake", "Lake quest", null),
            L(4, "CH04_05_cine_reveal", "The reveal, cutscene", null),
            L(5, "CH05_02_hub_greely", "Greely", null),
            L(5, "CH05_03a_quest_treasure", "Treasure quest", null),
            L(5, "CH05_04_path_choice", "Path choice", null),
            L(5, "CH05_05a_path_road", "The road", null),
            L(5, "CH05_06_darkwood", "Darkwood", null),
            L(6, "CH06_02_hub_somershire", "Somershire", null),
            L(6, "CH06_03_combat_stores", "The stores", null),
            L(6, "CH06_06_sneak", "The sneak", null),
            L(7, "CH07_02_cine_promise", "The promise, cutscene", null),
        };

        /// <summary>A chapter's spoken heading clip (the dev Jump menu's), the game's Tutorials label, or none.</summary>
        public static string ChapterClip(int chapter) =>
            chapter == TutorialsChapter ? "VO_menu_main_tutorials_narrator" : chapter == ExperimentalGroup ? null : "VO_debug_menu_chapter_0" + chapter;

        public static string ChapterName(int chapter) =>
            chapter == TutorialsChapter ? "Tutorials and demos" : chapter == ExperimentalGroup ? "Experimental, may get stuck" : "Chapter " + chapter;

        /// <summary>Chapters 1 to 7, the tutorials and demos, then the experimental group.</summary>
        public static int[] ChapterOrder => Enumerable.Range(1, Chapters).Concat(new[] { TutorialsChapter, ExperimentalGroup }).ToArray();

        public static StoryLevel[] InChapter(int chapter) =>
            chapter == ExperimentalGroup ? Experimental : All.Where(l => l.Chapter == chapter).ToArray();

        // ---------------------------------------------------------------- flags

        // A playthrough's "this has happened" flags. Others (_RESET, _CHOSEN, _STARTED, _WON, counters, gates) are left alone.
        private static readonly string[] ProgressSuffixes =
            { "_played", "_complete", "_completed", "_competed", "_gained", "_visited", "_entered", "_discovered", "_discoverd", "_cleared", "_hostage" };

        private sealed class Branch
        {
            public string Decided;                     // set for levels after this key
            public string[] Default, Other;            // flag names or name prefixes
            public string[] OtherScenes = new string[0];   // targets that take the other side
        }

        // The default side of each story branch the flags record.
        private static readonly Branch[] Branches =
        {
            new Branch { Decided = "CH03_04a", Default = new[] { "FLAG_CH03_04a_quest_son_to_uncle_COMPLETE" },
                         Other = new[] { "FLAG_CH03_04a_quest_son_to_pirates_COMPLETE" } },
            // The road (04a) or the ridge (04b): both play fresh; later levels follow the road.
            new Branch { Decided = "CH04_04z", Default = new[] { "FLAG_CH04_04_mainroad_COMPLETED", "FLAG_CH04_04a_" }, Other = new string[0] },
            new Branch { Decided = "CH05_04", Default = new[] { "FLAG_CH05_04_path_road_CHOSEN" },
                         Other = new[] { "FLAG_CH05_04_path_woods_CHOSEN" }, OtherScenes = new[] { "CH05_05b_path_woods" } },
        };

        /// <summary>
        /// The flags set before <paramref name="target"/> loads: every progress flag of an earlier story position (a flag
        /// with no level number, "FLAG_CH04_Festival_...", counts only for later chapters), plus each decided branch's side.
        /// None for the tutorials and demos.
        /// </summary>
        public static List<string> Flags(StoryLevel target, IEnumerable<string> all)
        {
            var set = new List<string>();
            if (target.Chapter == TutorialsChapter) return set;
            Key at = Parse(target.Key);
            foreach (string f in all)
            {
                Branch b = Branches.FirstOrDefault(x => Matches(f, x.Default) || Matches(f, x.Other));
                if (b != null)
                {
                    if (at.CompareTo(Parse(b.Decided)) <= 0) continue;
                    bool other = b.OtherScenes.Contains(target.Scene);
                    if (Matches(f, other ? b.Other : b.Default)) set.Add(f);
                }
                else if (ProgressSuffixes.Any(s => f.EndsWith(s, StringComparison.OrdinalIgnoreCase)) && Parse(f).CompareTo(at) < 0) set.Add(f);
            }
            return set;
        }

        private static bool Matches(string flag, string[] names) => names.Any(n => flag.StartsWith(n, StringComparison.Ordinal));

        // ---------------------------------------------------------------- magic

        // The scenes with EventMagicAbilityIncreaseTier or EventRelicIncreaseTier, one tier each; where the scene lets the
        // player pick (Greely's quests, Darkwood), the default branch.
        private static readonly KeyValuePair<string, MagicFloor>[] Grants =
        {
            G("CH04_03a", block: 1),   // temple relic
            G("CH04_03c", hit: 1),     // lake relic
            G("CH04_03d", flame: 1),   // flame sword tutorial
            G("CH04_03f", wall: 1),    // fire wall tutorial
            G("CH05_02", flame: 1),    // Greely hunt
            G("CH05_03a", wall: 1),    // treasure
            G("CH05_03c", flame: 1),   // sister
            G("CH05_04", hit: 1),      // path choice relic
            G("CH05_06", block: 1),    // Darkwood relic
        };

        /// <summary>The tiers a main-path playthrough holds on reaching <paramref name="target"/>; a higher campaign tier is kept.</summary>
        public static MagicFloor Magic(StoryLevel target)
        {
            var m = new MagicFloor();
            if (target.Chapter == TutorialsChapter) return m;
            Key at = Parse(target.Key);
            foreach (KeyValuePair<string, MagicFloor> g in Grants.Where(g => Parse(g.Key).CompareTo(at) < 0))
            {
                m.Flame += g.Value.Flame;
                m.Wall += g.Value.Wall;
                m.Block += g.Value.Block;
                m.Hit += g.Value.Hit;
            }
            return m;
        }

        // ---------------------------------------------------------------- gear

        // Chapter 1 levels override the kit themselves. Light armour: heavy armour is heard by the prey in the hunts.
        private static readonly Dictionary<int, Kit> GearFloors = new Dictionary<int, Kit>
        {
            { 2, new Kit("Weapon_Sword_Tier_1_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_1_PLAYER", "Weapon_Bow_Tier_1_PLAYER") },
            { 3, new Kit("Weapon_Sword_Tier_2_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER", "Weapon_Bow_Tier_1_PLAYER") },
            { 4, new Kit("Weapon_Sword_Tier_3_heavy_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_3_PLAYER", "Weapon_Bow_Tier_2_PLAYER") },
            { 5, new Kit("Weapon_Sword_Tier_4_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Metal_Tier_4_PLAYER", "Weapon_Bow_Tier_2_PLAYER") },
            { 6, new Kit("Weapon_Sword_Tier_5_PLAYER", "Armour_Light_Tier_5_PLAYER", "Shield_Wood_Tier_5_PLAYER", "Weapon_Bow_Tier_3_PLAYER") },
            { 7, new Kit("Weapon_Sword_Tier_5_PLAYER", "Armour_Light_Tier_5_PLAYER", "Shield_Wood_Tier_5_PLAYER", "Weapon_Bow_Tier_3_PLAYER") },
        };

        /// <summary>The least kit for the target's chapter, or null (chapter 1, the tutorials and demos).</summary>
        public static Kit? Gear(StoryLevel target)
        {
            Kit k;
            return GearFloors.TryGetValue(target.Chapter, out k) ? k : (Kit?)null;
        }

        /// <summary>The floor item when the held one is of a lower tier ("_Tier_N" in its name; none is 0), else null.</summary>
        public static string Raise(string held, string floor) => GearTier(held) < GearTier(floor) ? floor : null;

        /// <summary>What the level select offers: the story's first weapon and clothes, then the gear the runs use.</summary>
        public static readonly string[] Weapons = new[] { "Weapon_Sword_Tier_1_PLAYER" }.Concat(Core.Gear.Weapons.Select(g => g.Asset)).ToArray();
        public static readonly string[] Armours = new[] { "Armour_Light_Tier_0_PLAYER" }.Concat(Core.Gear.Armours.Select(g => g.Asset)).ToArray();

        public static int GearTier(string asset)
        {
            Match m = asset == null ? Match.Empty : Regex.Match(asset, @"_Tier_(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // ---------------------------------------------------------------- keys

        /// <summary>A story position: chapter, level number (99 when none) and letter, from "CH04_03d..." or "FLAG_CH04_03d_...".</summary>
        internal struct Key : IComparable<Key>
        {
            public int Chapter, Number;
            public string Letter;

            public int CompareTo(Key o)
            {
                int c = Chapter.CompareTo(o.Chapter);
                if (c == 0) c = Number.CompareTo(o.Number);
                return c != 0 ? c : string.CompareOrdinal(Letter, o.Letter);
            }
        }

        internal static Key Parse(string s)
        {
            Match m = Regex.Match(s, @"CH(\d+)_(?:(\d+)([a-z]?))?");
            if (!m.Success) throw new ArgumentException("no story position in " + s);
            return new Key
            {
                Chapter = int.Parse(m.Groups[1].Value),
                Number = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 99,
                Letter = m.Groups[3].Value,
            };
        }

        private static StoryLevel L(int chapter, string scene, string name, string jumpClip, string key = null) => new StoryLevel
        {
            Chapter = chapter, Scene = scene, Name = name, Clip = jumpClip == null ? null : "VO_debug_menu_" + jumpClip, Key = key ?? scene,
        };

        private static StoryLevel T(string scene, string name, string clip) =>
            new StoryLevel { Chapter = TutorialsChapter, Scene = scene, Name = name, Clip = clip, Key = null };

        private static KeyValuePair<string, MagicFloor> G(string key, int flame = 0, int wall = 0, int block = 0, int hit = 0) =>
            new KeyValuePair<string, MagicFloor>(key, new MagicFloor { Flame = flame, Wall = wall, Block = block, Hit = hit });
    }
}
