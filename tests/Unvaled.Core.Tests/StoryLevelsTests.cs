using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>Level select (Deviation 120): its list, and the flags, tiers and gear a story level starts with.</summary>
public class StoryLevelsTests
{
    // The game's 168 StoryFlag assets (sharedassets0), the GameSaveData._storyFlags list.
    private static readonly string[] AllFlags =
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Data", "story-flags.txt")).Where(l => l.Length > 0).ToArray();

    // Build scenes (tools/scenes.txt, levels 3 to 105).
    private static readonly string[] BuildScenes =
    {
        "CH1_01_intro", "CH1_02_tutorial_basics", "CH1_05_combat_wolves", "CH1_06_cine_shepherd_intro", "CH1_07_tutorial_swing_timing",
        "CH1_08_combat_warriors", "CH1_09_cine_camp", "CH1_10_tutorial_shield", "CH1_11_action_camp", "CH02_01_village_PART01",
        "CH02_02_village_PART02", "CH02_03a_quest_cave", "CH02_03b_quest_trappers", "CH02_03c_quest_rats", "CH02_03d_quest_honey",
        "CH02_04_cine_camp", "CH02_04b_tutorial_hunting", "CH02_05_action_hunting", "CH02_06_combat_ambush", "CH02_06_tutorial_heavy",
        "CH02_06a_combat_wolves", "CH02_07_action_fire", "CH02_08_combat_rescue", "CH02_09_cine_reward", "CH02_10_tutorial_combos",
        "CH03_01_cine_gorge", "CH03_02_combat_ferry", "CH03_03_hub_rivertown", "CH03_03_hunting", "CH03_04a_quest_save_son",
        "CH03_04a_quest_save_son_SisterEnd", "CH03_04a_quest_save_son_UncleEnd", "CH03_04b_quest_swamp_thing", "CH03_04c_quest_sting",
        "CH03_04d_quest_iron_choice", "CH03_04d_quest_iron_blood", "CH03_04d_quest_iron_cart", "CH03_04e_quest_horse",
        "CH03_05_cine_oldwoman", "CH03_06_action_chase", "CH03_07_cine_hovel", "CH03_08_choice", "CH03_08a_combat_neather_bear",
        "CH03_08b_combat_bandits", "CH03_09_cine_twins", "CH03_09a_tutorial_sheild_break", "CH03_10_combat_clansman",
        "CH04_01_cine_hubby", "CH04_02_hub_mountain", "CH04_03a_quest_temple_intro", "CH04_03a_quest_temple", "CH04_03b_quest_orchard",
        "CH04_03c_quest_lake_intro", "CH04_03c_quest_lake", "CH04_03d_quest_camp", "CH04_03d_tutorial_fire_sword",
        "CH04_03e_quest_escort_INTRO", "CH04_03e_quest_escort", "CH04_03e_quest_escort_OUTRO", "CH04_03f_quest_mine",
        "CH04_03f_tutorial_fire_shield", "CH04_03_GATE_vision", "CH04_04_path_choice", "CH04_04b_magic_tutorial_ridge",
        "CH04_04a_magic_tutorial_road", "CH04_05_cine_reveal", "CH04_06_vision", "CH04_06_action_bridge", "CH05_01_cine_greely",
        "CH05_02_hub_greely", "CH05_02_hunting", "CH05_03a_quest_treasure", "CH05_03c_quest_sister", "CH05_03e_quest_baker",
        "CH05_03f_quest_townrelic", "CH05_03g_quest_freebird", "CH05_04_path_choice", "CH05_05a_path_road", "CH05_05b_path_woods",
        "CH05_05c_path_road_dog", "CH05_06_darkwood", "CH06_01_cine_crossroads", "CH06_02_hub_somershire", "CH06_03_combat_stores",
        "CH06_04_cine_gate", "CH06_05_combat_shaman", "CH06_06_sneak", "CH07_01_combat_battle", "CH07_02_cine_promise",
        "CH07_04_prize", "CH07_05_cine_finale", "TUTORIAL_sword", "TUTORIAL_shield", "TUTORIAL_heavy", "TUTORIAL_hunting",
        "TUTORIAL_combos", "TUTORIAL_shield_break", "TUTORIAL_fire_shield", "TUTORIAL_flaming_weapon", "Player_Equipment_DEMO",
        "Magic_DEMO", "Swamp_DEMO", "Open_Combat_DEMO",
    };

    private static StoryLevel At(string scene) => StoryLevels.All.Single(l => l.Scene == scene);

    private static List<string> FlagsAt(string scene) => StoryLevels.Flags(At(scene), AllFlags);

    [Fact]
    public void TheGearPickerStartsWithTheStorysFirstItemsAndNamesEachOnce()
    {
        Assert.Equal("Weapon_Sword_Tier_1_PLAYER", StoryLevels.Weapons[0]);
        Assert.Equal("Armour_Light_Tier_0_PLAYER", StoryLevels.Armours[0]);
        Assert.Equal(Gear.Weapons.Length + 1, StoryLevels.Weapons.Distinct().Count());
        Assert.Equal(Gear.Armours.Length + 1, StoryLevels.Armours.Distinct().Count());
    }

    [Fact]
    public void EveryBuildSceneIsListedOrExcludedOnceInBuildOrder()
    {
        string[] listed = StoryLevels.All.Select(l => l.Scene).ToArray();
        Assert.Equal(BuildScenes.Length, listed.Length + StoryLevels.Excluded.Length);
        Assert.Empty(listed.Intersect(StoryLevels.Excluded));
        Assert.Equal(BuildScenes.Where(listed.Contains), listed);
        Assert.Subset(BuildScenes.ToHashSet(), StoryLevels.Excluded.ToHashSet());
    }

    [Fact]
    public void ChaptersComeInOrderAndTutorialsLast()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 0, -1 }, StoryLevels.ChapterOrder);
        // The experimental group is exactly the excluded scenes, each at its real chapter (for gear).
        Assert.Equal(StoryLevels.Excluded.OrderBy(s => s), StoryLevels.Experimental.Select(l => l.Scene).OrderBy(s => s));
        Assert.All(StoryLevels.Experimental, l => Assert.Equal(StoryLevels.Parse(l.Scene).Chapter, l.Chapter));
        Assert.All(StoryLevels.ChapterOrder, c => Assert.NotEmpty(StoryLevels.InChapter(c)));
        Assert.All(StoryLevels.InChapter(0), l => Assert.True(l.Scene.StartsWith("TUTORIAL_") || l.Scene.EndsWith("_DEMO")));
        Assert.Equal("Tutorials and demos", StoryLevels.ChapterName(0));
    }

    [Fact]
    public void EveryClipIsAPersistentEvent()
    {
        IEnumerable<string> clips = StoryLevels.All.Select(l => l.Clip).Where(c => c != null)
            .Concat(StoryLevels.ChapterOrder.Select(StoryLevels.ChapterClip).Where(c => c != null))!;
        Assert.All(clips, c => Assert.Contains(c, TestData.PersistentEvents));
    }

    [Fact]
    public void EarlierProgressFlagsAreSetButNotTheLevelsOwn()
    {
        List<string> f = FlagsAt("CH04_04a_magic_tutorial_road");
        Assert.Contains("FLAG_CH01_07_sword_tutorial_COMPLETE", f);
        Assert.Contains("FLAG_CH02_02_bow_GAINED", f);
        Assert.Contains("FLAG_CH04_03d_tutorial_fire_sword_COMPLETE", f);
        Assert.Contains("FLAG_CH04_03_all_essential_Quests_COMPETED", f);
        Assert.DoesNotContain("FLAG_CH04_04a_magic_tutorial_road_Magic_USED", f);
        Assert.DoesNotContain("FLAG_CH04_04_mainroad_COMPLETED", f);
        Assert.DoesNotContain("FLAG_CH04_any_Magic_tutorial_COMPLETED", f);   // no level number: only for later chapters
        Assert.Empty(FlagsAt("CH1_01_intro"));
        Assert.Equal(new[] { "FLAG_CH01_07_sword_tutorial_COMPLETE" }, FlagsAt("CH1_08_combat_warriors"));
    }

    [Fact]
    public void ResetsCountersAndTheEndingAreNeverSet()
    {
        List<string> f = FlagsAt("CH07_05_cine_finale");
        Assert.DoesNotContain(f, x => x.EndsWith("_RESET"));
        Assert.DoesNotContain(f, x => x.Contains("set_quest_count"));
        Assert.DoesNotContain("FLAG_CH07_game_COMPLETED", f);
        Assert.Contains("FLAG_CH06_Stores_Completed", f);
        Assert.Contains("FLAG_CH04_any_Magic_tutorial_COMPLETED", f);
    }

    [Fact]
    public void BranchesTakeTheirDefaultSideOnceDecided()
    {
        List<string> late = FlagsAt("CH06_05_combat_shaman");
        Assert.Contains("FLAG_CH03_04a_quest_son_to_uncle_COMPLETE", late);
        Assert.DoesNotContain("FLAG_CH03_04a_quest_son_to_pirates_COMPLETE", late);
        Assert.Contains("FLAG_CH04_04_mainroad_COMPLETED", late);
        Assert.Contains("FLAG_CH04_04a_magic_tutorial_road_Magic_USED", late);
        Assert.Contains("FLAG_CH05_04_path_road_CHOSEN", late);
        Assert.DoesNotContain("FLAG_CH05_04_path_woods_CHOSEN", late);

        List<string> woods = FlagsAt("CH05_05b_path_woods");
        Assert.Contains("FLAG_CH05_04_path_woods_CHOSEN", woods);
        Assert.DoesNotContain("FLAG_CH05_04_path_road_CHOSEN", woods);
        Assert.Contains("FLAG_CH05_04_path_road_CHOSEN", FlagsAt("CH05_05c_path_road_dog"));

        Assert.DoesNotContain(FlagsAt("CH03_04a_quest_save_son_UncleEnd"), x => x.Contains("son_to_"));
        Assert.DoesNotContain(FlagsAt("CH04_04b_magic_tutorial_ridge"), x => x.StartsWith("FLAG_CH04_04"));
    }

    [Fact]
    public void TheGateVisionComesAfterEveryMountainQuest()
    {
        List<string> f = FlagsAt("CH04_03_GATE_vision");
        Assert.Contains("FLAG_CH04_03f_quest_mine_COMPLETED", f);
        Assert.Contains("FLAG_CH04_03a_quest_temple_COMPLETE", f);
    }

    [Fact]
    public void TutorialsAndDemosSetNothing()
    {
        StoryLevel t = At("TUTORIAL_sword");
        Assert.Empty(StoryLevels.Flags(t, AllFlags));
        Assert.Equal(new MagicFloor(), StoryLevels.Magic(t));
        Assert.Null(StoryLevels.Gear(t));
        Assert.Null(StoryLevels.Gear(At("CH1_11_action_camp")));
    }

    [Fact]
    public void MagicTutorialsHaveTheSpellsAndRelicsTheyNeed()
    {
        Assert.Equal(new MagicFloor(), StoryLevels.Magic(At("CH04_01_cine_hubby")));
        Assert.Equal(0, StoryLevels.Magic(At("CH04_03d_tutorial_fire_sword")).Flame);
        Assert.Equal(1, StoryLevels.Magic(At("CH04_03e_quest_escort")).Flame);
        var road = new MagicFloor { Flame = 1, Wall = 1, Block = 1, Hit = 1 };
        Assert.Equal(road, StoryLevels.Magic(At("CH04_04a_magic_tutorial_road")));
        Assert.Equal(road, StoryLevels.Magic(At("CH04_04b_magic_tutorial_ridge")));
        Assert.Equal(new MagicFloor { Flame = 3, Wall = 2, Block = 2, Hit = 2 }, StoryLevels.Magic(At("CH07_04_prize")));
    }

    [Fact]
    public void GearOnlyEverRises()
    {
        Kit k = StoryLevels.Gear(At("CH06_05_combat_shaman"))!.Value;
        Assert.Equal("Weapon_Sword_Tier_5_PLAYER", StoryLevels.Raise("Weapon_Stick_PLAYER", k.Weapon));
        Assert.Equal("Weapon_Sword_Tier_5_PLAYER", StoryLevels.Raise("Weapon_Sword_Training_PLAYER", k.Weapon));
        Assert.Null(StoryLevels.Raise("Weapon_Axe_Tier_6_PLAYER", k.Weapon));
        Assert.Null(StoryLevels.Raise("Weapon_Sword_Tier_5_PLAYER", k.Weapon));
        Assert.Equal("Weapon_Bow_Tier_3_PLAYER", StoryLevels.Raise(null!, k.Bow));
        Assert.Equal(0, StoryLevels.GearTier("Shield_Empty_PLAYER"));
    }

    [Fact]
    public void GearFloorsArePlayerItemsTheInitSceneHolds()
    {
        // perlevel.txt, level 0 (Init): the player items always loaded.
        var init = new HashSet<string>
        {
            "Armour_Light_Tier_1_PLAYER", "Armour_Light_Tier_5_PLAYER", "Shield_Wood_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER",
            "Shield_Wood_Tier_3_PLAYER", "Shield_Metal_Tier_4_PLAYER", "Shield_Wood_Tier_5_PLAYER", "Weapon_Sword_Tier_1_PLAYER",
            "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_3_heavy_PLAYER", "Weapon_Sword_Tier_4_PLAYER", "Weapon_Sword_Tier_5_PLAYER",
            "Weapon_Bow_Tier_1_PLAYER", "Weapon_Bow_Tier_2_PLAYER", "Weapon_Bow_Tier_3_PLAYER",
        };
        for (int c = 2; c <= StoryLevels.Chapters; c++)
        {
            Kit k = StoryLevels.Gear(StoryLevels.InChapter(c)[0])!.Value;
            Assert.All(new[] { k.Weapon, k.Armour, k.Shield, k.Bow }, a => Assert.Contains(a, init));
        }
    }
}
