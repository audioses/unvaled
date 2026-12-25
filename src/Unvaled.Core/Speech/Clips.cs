using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Unvaled.Core
{
    /// <summary>The Wwise event behind every Cue, as written in DESIGN.md. All are in persistent banks.</summary>
    public static class Clips
    {
        public static readonly IReadOnlyDictionary<Cue, string> Default = new ReadOnlyDictionary<Cue, string>(new Dictionary<Cue, string>
        {
            { Cue.MenuMove, "SFX_menu_feedback_click" },
            { Cue.MenuEnd, "SFX_menu_end_of_list" },
            { Cue.MenuAccept, "SFX_menu_accept" },
            { Cue.GauntletTitle, "VO_menu_top_of_demo_narrator" },
            { Cue.MenuStart, "VO_menu_demo_open_combat" },
            { Cue.MenuPersonalBest, "VO_menu_character_review_stats_narrator" },
            { Cue.MenuBack, "VO_menu_back_narrator" },

            { Cue.DifficultyPrompt, "VO_menu_options_difficulty_narrator" },
            { Cue.DifficultyCasual, "VO_menu_options_difficulty_casual_narrator" },
            { Cue.DifficultyNormal, "VO_menu_options_difficulty_normal_narrator" },
            { Cue.DifficultyHard, "VO_menu_options_difficulty_hard_narrator" },
            { Cue.DifficultyCasualConfirm, "VO_menu_options_difficulty_casual_confirm_narrator" },
            { Cue.DifficultyNormalConfirm, "VO_menu_options_difficulty_normal_confirm_narrator" },
            { Cue.DifficultyHardConfirm, "VO_menu_options_difficulty_hard_confirm_narrator" },
            { Cue.WeaponPrompt, "VO_menu_demo_select_weapon" },
            { Cue.LightBlade, "VO_menu_demo_light_blade" },
            { Cue.LightBladeSelected, "VO_menu_demo_light_blade_selected" },
            { Cue.Hammer, "VO_menu_demo_hammer" },
            { Cue.HammerSelected, "VO_menu_demo_hammer_selected" },
            { Cue.ShieldPrompt, "VO_menu_character_shield_narrator" },
            { Cue.LightShield, "VO_menu_demo_light_shield" },
            { Cue.LightShieldSelected, "VO_menu_demo_light_shield_selected" },
            { Cue.HeavyShield, "VO_menu_demo_heavy_shield" },
            { Cue.HeavyShieldSelected, "VO_menu_demo_heavy_shield_selected" },
            { Cue.ArmourPrompt, "VO_menu_demo_select_armour" },
            { Cue.Leather, "VO_menu_demo_leather" },
            { Cue.LeatherSelected, "VO_menu_demo_leather_selected" },
            { Cue.Plate, "VO_menu_demo_plate" },
            { Cue.PlateSelected, "VO_menu_demo_plate_selected" },
            { Cue.ReadyPrompt, "VO_menu_demo_open_combat_start_prompt" },

            { Cue.RoundEarcon, "SFX_menu_open_map" },
            { Cue.WaveEarcon, "SFX_menu_accept" },

            { Cue.CoinExchangeMedium, "SFX_shop_coin_exchange_medium" },
            { Cue.CoinExchangeLarge, "SFX_shop_coin_exchange_large" },
            { Cue.CoinClink1, "SFX_shop_coin_single01" },
            { Cue.CoinClink2, "SFX_shop_coin_single02" },
            { Cue.CoinClink3, "SFX_shop_coin_single03" },
            { Cue.CoinClink4, "SFX_shop_coin_single04" },
            { Cue.CoinClink5, "SFX_shop_coin_single05" },
            { Cue.CopperYouHave, "VO_interact_shop_CopperCount_narrator_you_have" },

            { Cue.StingBladeLight, "SFX_shop_weapon_blade_light" },
            { Cue.StingBladeHeavy, "SFX_shop_weapon_blade_heavy" },
            { Cue.StingBlunt, "SFX_shop_weapon_blunt" },
            { Cue.StingLeather, "SFX_shop_armour_leather" },
            { Cue.StingChain, "SFX_shop_armour_chain" },
            { Cue.StingPlate, "SFX_shop_armour_plate" },
            { Cue.StingShieldWood, "SFX_shop_shield_wood" },
            { Cue.StingShieldMetal, "SFX_shop_shield_metal" },

            { Cue.FamilyWarriors, "VO_effort_shepherd_prompt_warriors" },
            { Cue.FamilyWolves, "VO_effort_shepherd_prompt_wolves" },
            { Cue.FamilySoldiers, "VO_effort_shepherd_prompt_soldiers" },
            { Cue.FamilyRaiders, "VO_effort_shepherd_prompt_raiders" },
            { Cue.FamilyBear, "VO_effort_shepherd_prompt_bear" },
            { Cue.FamilyNetherWolves, "VO_effort_shepherd_prompt_nether_wolves" },
            { Cue.FamilyNetherBear, "VO_effort_shepherd_prompt_nether_bear" },
            { Cue.FamilyGuardian, "VO_effort_shepherd_prompt_guardian" },
            { Cue.FamilyUndead, "VO_effort_shepherd_prompt_undead" },
            { Cue.HintHeavy, "VO_hint_player_use_heavy" },
            { Cue.HintAttack, "VO_effort_shepherd_prompt_attack" },
            { Cue.HintCombos, "VO_hint_player_combos" },
            { Cue.HintShield, "VO_effort_shepherd_prompt_sheild" },
            { Cue.HintAvoidArrows, "VO_hint_player_avoid_arrows" },
            { Cue.CoachSideSwipe, "VO_effort_shepherd_coach_side_swipe" },
            { Cue.HintNetherBear, "VO_hint_player_nether_bear" },
            { Cue.HintGuardian, "VO_hint_player_guardian" },
            { Cue.HintSwampThing, "VO_hint_player_swampthing" },
            { Cue.FamilyCreatures, "VO_effort_shepherd_prompt_creatures" },   // [ear] its wording is unverified

            { Cue.OmenSurrounded, "VO_hint_player_surrounded" },
            { Cue.OmenVolley, "VO_effort_shepherd_prompt_arrows" },
            { Cue.OmenBraggarts, "VO_effort_shepherd_prompt_attack" },
            { Cue.OmenIron, "VO_hint_player_use_heavy" },
            // Never VO_prompt_player_cast_flame/_cast_fire: those are the player's own cast shouts and would sound like a cast.
            { Cue.OmenKindled, "VO_effort_shepherd_magic_prompt" },

            { Cue.CrowdBed, "AMB_crowd_final_fight_loop_base" },
            { Cue.CrowdCheer, "AMB_crowd_final_fight_cheer" },
            { Cue.CrowdJeer, "AMB_crowd_final_fight_jeer" },
            { Cue.PerfectCheer, "AMB_crowd_streetfight_cheer_end" },
            { Cue.CrowdCheerFinal, "AMB_crowd_streetfight_cheer_end_final" },
            { Cue.FinalStinger, "MUSIC_combat_final_stinger" },
            { Cue.BossDefeat, "STINGER_Boss_Defeat" },

            { Cue.MusicCamp, "MUSIC_combat_quiet" },
            { Cue.MusicWave, "MUSIC_combat_warrior01" },
            { Cue.MusicWave3, "MUSIC_combat_warrior02_WO_leadin" },
            { Cue.MusicChampion, "MUSIC_combat_final" },
            { Cue.MusicChampionEnd, "MUSIC_combat_final_end" },
            { Cue.MusicNewTier, "MUSIC_theme_victory" },
            { Cue.MusicCalm, "MUSIC_combat_dark_quiet" },
            { Cue.MusicCalmDrums, "MUSIC_combat_drums_final_quiet" },
            { Cue.MusicDrums, "MUSIC_combat_drums01" },
            { Cue.MusicDark, "MUSIC_combat_dark" },
            { Cue.MusicDrumsFinal, "MUSIC_combat_drums_final_mix" },
            { Cue.MusicBoss, "MUSIC_combat_final_LOUD" },

            { Cue.SpoilsFlame, "VO_menu_character_flame_weapon_narrator" },
            { Cue.SpoilsFireWall, "VO_menu_character_fire_shield_narrator" },
            { Cue.SpoilsLoot, "VO_interact_loot_narrator" },

            { Cue.MagicPrompt, "VO_menu_demo_magic" },
            { Cue.NeedMana, "VO_prompt_player_cast_need_mana" },
            { Cue.ManaFull, "SFX_magic_mana_full" },

            { Cue.BowPrompt, "VO_menu_character_bow_narrator" },
            { Cue.BowSting, "SFX_shop_bow" },
            { Cue.VolleyCall, "VO_effort_shepherd_prompt_bow" },
            { Cue.ArrowMissLeft, "VO_effort_shepherd_hunt_prompt_miss_left" },
            { Cue.ArrowMissRight, "VO_effort_shepherd_hunt_prompt_miss_right" },
            { Cue.ArrowMissClose, "VO_effort_shepherd_hunt_prompt_miss_close" },
            { Cue.ArrowMissWide, "VO_effort_shepherd_hunt_prompt_miss_wide" },

            { Cue.HuntPrompt, "VO_menu_demo_hunting_narrator" },
            { Cue.HuntIntro, "VO_effort_shepherd_hunt_intro" },
            { Cue.HuntEnd, "VO_effort_shepherd_hunt_prompt_end" },

            { Cue.ShopEnter, "VO_interact_shop_enter_alex" },
            { Cue.ShopConfirm, "VO_interact_shop_confirm_narrator" },
            { Cue.ShopItemGained, "VO_interact_item_gained_narrator" },
            { Cue.ShopNotEnough, "VO_interact_shop_NSF_alex" },
            { Cue.ShopLeave, "VO_interact_shop_leave_alex" },
            { Cue.ShopRestoreHealth, "VO_interact_stats_100_PERCENT_narrator" },

            { Cue.TipPatterns, "VO_prompt_player_replay_patterns" },
            { Cue.TipAvoid, "VO_prompt_player_replay_avoid" },
            { Cue.TipMoveQuick, "VO_prompt_player_replay_move_quick" },
            { Cue.TipShield, "VO_prompt_player_replay_sheild" },
            { Cue.TipCareful, "VO_prompt_player_replay_careful" },
            { Cue.Replay, "SFX_transition_replay" },
            { Cue.Again, "VO_menu_main_start_game_narrator" },
            { Cue.Quit, "VO_menu_pause_quit_narrator" },

            { Cue.BreatherTenSeconds, "VO_menu_stats_duration_10_sec_narrator" },

            { Cue.GearSnap, "SFX_combat_guardbreak_blade_heavy_PLAYER" },

            { Cue.BowDraw, "SFX_combat_draw_bow_PLAYER" },
            { Cue.Blessing, "SFX_relic_cinema" },

            { Cue.HintUndead, "VO_hint_player_undead" },   // [ear] its wording is unverified
            { Cue.RisingDead, "SFX_move_ground_spawn" },

            { Cue.ArrowDraw, "SFX_combat_draw_bow" },
            { Cue.FireCast, "SFX_combat_firespell_cast" },   // never Fin's SFX_action_fin_firespell_cast: scene 78's bank only
            { Cue.HintBlockArrows, "VO_hint_player_block_arrows" },   // [ear] its wording is unverified

            { Cue.FamilyShade, "VO_effort_shepherd_prompt_shade" },
            { Cue.HintShade, "VO_hint_player_shade" },   // [ear] its wording is unverified

            { Cue.PursuitPrompt, "SFX_effort_netherwolf_howling" },

            { Cue.RaidPrompt, "SFX_action_boat_collision" },
            { Cue.FamilyBandits, "VO_effort_shepherd_prompt_bandits" },   // [ear] said for the pirates, who use the bandits' voices

            { Cue.FamilyBaker, "VO_effort_baker_taunt" },   // his own voice (GamePlay_VO): no Shepherd line names him
            { Cue.HintBaker, "VO_hint_player_use_heavy" },  // the Shepherd's go-heavy hint; the line names the Baker
            { Cue.HintFin, "VO_hint_player_fin" },          // [ear] its wording is unverified
            { Cue.HintAvoidFire, "VO_hint_player_avoid_fire" },   // [ear] its wording is unverified

            { Cue.ShamanPrompt, ShamanDuel.TeleportEvent },
            { Cue.HintShaman, "VO_hint_player_shaman" },   // [ear] its wording is unverified
            { Cue.CampPrompt, "VO_effort_raider02_GENERIC_camp_idle" },
        });

        /// <summary>The error sting: "end of list" then "replay" (DESIGN §12).</summary>
        public static readonly Cue[] ErrorSting = { Cue.MenuEnd, Cue.Replay };

        public static readonly Cue[] CoinClinks = { Cue.CoinClink1, Cue.CoinClink2, Cue.CoinClink3, Cue.CoinClink4, Cue.CoinClink5 };

        /// <summary>
        /// Remap candidates for the [ear] clips whose wording is unverified. They are auditioned with the rest
        /// (DevTools F10) so a ClipOverrides line can switch to one without a rebuild.
        /// </summary>
        public static readonly string[] Alternates =
        {
            "VO_menu_select_narrator", "VO_menu_demo_combat_narrator", "VO_menu_demo_equipment",
            "VO_menu_demo_equipment_wave01_prompt", "VO_menu_demo_equipment_wave02_prompt", "VO_menu_demo_equipment_wave03_prompt",
            "VO_menu_main_start_game_narrator_DEMO", "VO_menu_main_start_game_confirm_narrator",
            "VO_effort_shepherd_prompt_archers", "VO_effort_shepherd_coach_heavy", "VO_hint_player_block_arrows",
            "VO_prompt_player_replay_first_strike", "VO_prompt_player_replay_move_careful",
        };

        /// <summary>Every event name the mod may post: cue defaults, [ear] alternates and everything NumberSpeech returns.</summary>
        public static readonly IReadOnlyCollection<string> Known = BuildKnown();

        private static readonly HashSet<string> KnownSet = (HashSet<string>)Known;

        private static IReadOnlyCollection<string> BuildKnown()
        {
            var known = new HashSet<string>(Default.Values, StringComparer.Ordinal);
            known.UnionWith(Alternates);
            known.UnionWith(NumberSpeech.AllEvents());
            return known;
        }

        public static bool IsKnown(string wwiseEvent) => wwiseEvent != null && KnownSet.Contains(wwiseEvent);

        /// <summary>
        /// Parses Audio.ClipOverrides ("Cue=EventName;Cue=EventName"). Unknown cue names and events outside Known
        /// are skipped and reported in <paramref name="errors"/>; the rest still apply.
        /// </summary>
        public static Dictionary<Cue, string> ParseOverrides(string spec, ICollection<string> errors)
        {
            var result = new Dictionary<Cue, string>();
            if (string.IsNullOrEmpty(spec)) return result;
            foreach (string raw in spec.Split(';'))
            {
                string pair = raw.Trim();
                if (pair.Length == 0) continue;
                int eq = pair.IndexOf('=');
                string name = eq > 0 ? pair.Substring(0, eq).Trim() : null;
                string ev = eq > 0 ? pair.Substring(eq + 1).Trim() : null;
                Cue cue;
                if (name == null || !Enum.TryParse(name, false, out cue) || !Enum.IsDefined(typeof(Cue), cue))
                    errors?.Add("ClipOverrides: unknown cue in '" + pair + "'");
                else if (!IsKnown(ev))
                    errors?.Add("ClipOverrides: '" + ev + "' is not a known persistent event (" + pair + ")");
                else
                    result[cue] = ev;
            }
            return result;
        }
    }
}
