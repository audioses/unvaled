using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>
    /// The pre-battle scenes (NEXT-MILESTONE §4.3). Events come from persistent banks or from the arena's own scene
    /// bank (loaded only while that arena is the level); story voice lines are welcome (§8.4) unless their names
    /// point at plot. The linter checks every event against banks.txt and every length against its cap.
    /// </summary>
    public static class Scenes
    {
        public const float ArrivalCap = 10f, ChampionCap = 8f, TierCap = 8f;
        /// <summary>The champion entrance spawns the champion this far ahead; it walks in to its roll-call spot.</summary>
        public const float ChampionFrom = 10f;
        private const float Walk = 0.5f, WalkMeters = 2f;

        private static Beat At(float start, float max, string ev, float bearing, float distance) =>
            new Beat { Event = ev, Source = BeatSource.Point, Bearing = bearing, Distance = distance, StartAt = start, MaxSeconds = max };

        private static Beat Slide(float start, float max, string ev, float from, float fromM, float to, float toM) =>
            new Beat { Event = ev, Source = BeatSource.Moving, Bearing = from, Distance = fromM, ToBearing = to, ToDistance = toM, StartAt = start, MaxSeconds = max };

        private static Beat Near(float start, float max, string ev) =>
            new Beat { Event = ev, Source = BeatSource.Narrator, StartAt = start, MaxSeconds = max };

        private static Beat Champ(float start, float max, string ev) =>
            new Beat { Event = ev, Source = BeatSource.Champion, StartAt = start, MaxSeconds = max };

        // Half a second of the arena's own ambience, then the walk and the arena's beats at once.
        private static ScenePlan Arrive(string arena, string place, string text, params Beat[] beats) =>
            new ScenePlan { Kind = SceneKind.Arrival, ArenaId = arena, Place = place, Text = text, WalkAt = Walk, WalkMeters = WalkMeters, Beats = beats };

        private static ScenePlan Entrance(string arena, string text, params Beat[] beats) =>
            new ScenePlan { Kind = SceneKind.Champion, ArenaId = arena, Text = text, Beats = beats };

        private const string FightMaster = "VO_story_5_02_hub_";

        // The crowd rises behind you (it comes closer) under each opening.
        private static ScenePlan Training(params Beat[] beats) =>
            Arrive("training", "The Training Grounds", "Fighters ring the yard, and the fight-master calls you in.",
                new[] { Slide(0.5f, 5.5f, "AMB_crowd_streetfight_prefight_loop", 180f, 20f, 180f, 10f) }.Concat(beats).ToArray());

        private static ScenePlan Hunted(string left, string right) =>
            Arrive(null, null, "They've found you.",
                At(0.3f, 2f, left, -75f, 15f), At(1.2f, 2.2f, right, 75f, 15f), At(2.4f, 2.6f, "VO_effort_captain02_camp_found", 0f, 15f));

        // Deviation 139: a rush is in any place, so no ring and no fight-master: they shout that they see you, from both
        // sides, then their captain. Persistent events only.
        private static readonly ScenePlan[] RushPlans =
        {
            Hunted("VO_effort_warrior06_camp_found", "VO_effort_raider01_camp_found"),
            Hunted("VO_effort_thug03_camp_found", "VO_effort_warrior05_camp_found"),
        };

        private const string Drums = "MUSIC_combat_drums_final_quiet";

        private static readonly ScenePlan[] ArrivalPlans =
        {
            // Deviation 139: every run opens here, so it has four openings, taken in turn. His barks event is out: three
            // of its five lines are the same call for bets.
            Training(At(0.5f, 7.8f, FightMaster + "fight01_intro_06_fightmaster", 0f, 8f),      // the newest challenger
                At(8.3f, 1.7f, FightMaster + "fight01_intro_07c_villager07", -60f, 7f)),      // a heckler
            Training(At(1f, 3f, FightMaster + "fights_intro_01_fightmaster", 0f, 8f),         // can you use that steel?
                At(4.1f, 2.8f, FightMaster + "fight01_intro_07d_villager07", 60f, 7f),
                At(6f, 2f, "AMB_crowd_streetfight_cheer", 180f, 10f)),
            Training(At(1f, 3.5f, FightMaster + "fight01_intro_08_fightmaster", 0f, 8f),      // the bets, answered
                At(4.6f, 1.6f, FightMaster + "fight01_intro_07c_villager07", 60f, 7f),
                At(5.5f, 2.5f, "AMB_crowd_streetfight_cheer", 180f, 10f)),
            Training(At(1f, 2.2f, FightMaster + "fight02_intro_03_fightmaster", 0f, 8f),      // this morning's winner
                At(3.4f, 4.2f, FightMaster + "fight02_intro_05_thug03", 45f, 7f)),            // and that winner's threat
            Arrive("wolves", "Wolf Hollow", "Night in the forest, and howls on both sides.",
                At(0.5f, 3f, "SFX_effort_wolf_howling", -80f, 20f),
                At(3f, 3f, "SFX_effort_wolf_howling", 80f, 20f),
                At(5.5f, 2.5f, "SFX_effort_wolf_1st_growl", 0f, 6f)),
            Arrive("yard", "The Soldiers' Yard", "The stores are burning. A column marches in from the right.",
                At(0.5f, 7f, "SFX_story_6_03_combat_stores_fire", -40f, 12f),
                Slide(1.5f, 4f, "SFX_enviro_camp_army_marching_loop", 90f, 15f, 0f, 10f),
                At(5f, 3f, "AMB_battle", 180f, 25f)),
            Arrive("ridge", "Clansman Ridge", "Rocks seal the path behind you. Raiders cry from the slopes.",
                At(0.5f, 4f, "SFX_enviro_3_10_combat_clan_rockslide_long", 180f, 10f),
                At(4f, 2f, "VO_effort_raider02_charge", -70f, 18f),
                At(6f, 2f, "VO_effort_raider03_charge", 70f, 18f)),
            Arrive("nether", "The Nether Den", "Night. Something unnatural howls on both sides and shifts ahead.",
                At(0.5f, 3f, "SFX_effort_netherwolf_howling", -80f, 20f),
                At(3f, 3f, "SFX_effort_netherwolf_howling", 80f, 20f),
                At(5.5f, 2f, "SFX_move_netherwolf_change_position", 0f, 8f)),
            Arrive("bandits", "The Bandit Camp", "A forest camp by day. Bandits jeer from the trees.",
                At(0.5f, 3f, "VO_effort_bandit01_taunt", -70f, 15f),
                At(3f, 3f, "VO_effort_bandit03_taunt", 70f, 15f),
                At(5.5f, 2.5f, "VO_effort_bandit_leader01_orders", 0f, 12f)),
            Arrive("pit", "The Pit", "A war horn, and the camp crowd presses round the ring.",
                At(0.5f, 4f, "SFX_story_7_03_prisoner_War_Horn", 0f, 25f),
                At(3.5f, 4f, "SFX_enviro_7_04_prize_Cheering_Booing", -70f, 8f),
                At(4f, 4f, "SFX_enviro_7_04_prize_Cheering_Booing", 70f, 8f)),
        };

        // The champion walks from ChampionFrom to its roll-call spot through the whole scene; its own steps are heard.
        private static readonly ScenePlan[] ChampionPlans =
        {
            Entrance("training", "Drums. Here comes the champion, a captain.",
                Near(0f, 6f, Drums), Champ(2f, 3f, "VO_effort_captain01_charge")),
            Entrance("wolves", "Drums. Here comes the alpha, howling.",
                Near(0f, 6f, Drums), Champ(1.5f, 4f, "SFX_effort_wolf_howling")),
            Entrance("yard", "Drums. Here comes the champion, a knight.",
                Near(0f, 6f, Drums), Champ(2f, 3f, null)),
            Entrance("ridge", "Drums. Here comes the clan chief.",
                Near(0f, 6f, Drums), Champ(2f, 3f, null)),
            Entrance("nether", "Drums. Here comes the pack leader, howling.",
                Near(0f, 6f, Drums), Champ(1.5f, 4f, "SFX_effort_netherwolf_howling")),
            Entrance("bandits", "Drums. Here comes the bandit leader.",
                Near(0f, 6f, Drums), Champ(2f, 3f, "VO_effort_bandit_leader01_taunt")),
            Entrance("pit", "The crowd jeers. Here's the General, dragging his hammer.",
                Near(0f, 3f, "AMB_crowd_final_fight_jeer"),
                Champ(0.5f, 3.5f, "SFX_enviro_7_04_prize_Hammer_Carry"),
                Champ(4f, 4f, "VO_story_7_04_prize_combat_03_general")),
        };

        public static IReadOnlyList<ScenePlan> Arrivals => ArrivalPlans;
        public static IReadOnlyList<ScenePlan> Champions => ChampionPlans;

        public static IReadOnlyList<ScenePlan> RushArrivals => RushPlans;

        public static ScenePlan Arrival(string arenaId) => ArrivalPlans.FirstOrDefault(p => p.ArenaId == arenaId);

        /// <summary>The <paramref name="turn"/>th opening of the arena (or of a rush), round and round.</summary>
        public static ScenePlan Arrival(string arenaId, bool rush, int turn)
        {
            ScenePlan[] all = rush ? RushPlans : ArrivalPlans.Where(p => p.ArenaId == arenaId).ToArray();
            return all.Length == 0 ? null : all[turn % all.Length];
        }

        /// <summary>Again at the Training Grounds: the fight-master knows you. No text; null elsewhere.</summary>
        public static ScenePlan Return(string arenaId) => arenaId != "training" ? null
            : new ScenePlan { Kind = SceneKind.Arrival, ArenaId = arenaId, Beats = new[] { At(0.3f, 2.5f, FightMaster + "fight02_return_01_fightmaster", 0f, 6f) } };

        /// <summary>The fight-master starts the arena's champion fight, as he starts the story's bouts; null elsewhere.</summary>
        public static string ChampionStart(string arenaId) => arenaId == "training" ? FightMaster + "fight02_intro_07_fightmaster" : null;

        /// <summary>That line's length: 2.32 s.</summary>
        public const float ChampionStartSeconds = 2.4f;

        /// <summary>He pays the winner, one of two lines in turn; null elsewhere.</summary>
        public static string[] ChampionWon(string arenaId, int turn) => arenaId != "training" ? null
            : new[] { FightMaster + (turn % 2 == 0 ? "fight01_success_02_fightmaster" : "fight02_success_02_fightmaster") };

        public static ScenePlan Champion(string arenaId) => ChampionPlans.FirstOrDefault(p => p.ArenaId == arenaId);

        private const float TierClip = 1.5f, Rift = 2.5f;

        /// <summary>A new tier: the rift, the tier clip(s), the final cheer; at most TierCap seconds.</summary>
        public static ScenePlan Tier(int tier)
        {
            var beats = new List<Beat> { Near(0f, Rift, "SFX_rift_cinema") };
            string[] clips = NumberSpeech.Tier(tier) ?? new string[0];
            for (int i = 0; i < clips.Length; i++) beats.Add(Near(Rift + i * TierClip, TierClip, clips[i]));
            float cheer = Rift + clips.Length * TierClip;
            beats.Add(Near(cheer, TierCap - cheer, "AMB_crowd_streetfight_cheer_end_final"));
            return new ScenePlan { Kind = SceneKind.Tier, Tier = tier, Text = TierText(tier), Beats = beats.ToArray() };
        }

        /// <summary>The tier scene had played its tier clip(s) to the end by <paramref name="elapsed"/> seconds.</summary>
        public static bool TierClipHeard(int tier, float elapsed) =>
            elapsed >= Rift + (NumberSpeech.Tier(tier) ?? new string[0]).Length * TierClip;

        /// <summary>
        /// What a new tier changes, read from the rules that apply it, so it never claims more than happens:
        /// "Tier 3. They're tougher now, and they hit harder. More of them at once. The champions are bigger, and they
        /// bring more friends."
        /// </summary>
        public static string TierText(int tier)
        {
            int was = tier - 1;
            string text = "Tier " + tier + ". They're tougher now"
                          + (Escalation.DamageBonus(tier) > Escalation.DamageBonus(was) ? ", and they hit harder." : ".");
            if (Escalation.AliveCap(2, tier, false) > Escalation.AliveCap(2, was, false)) text += " More of them at once.";
            bool grow = Escalation.ChampionHpMul(tier) > Escalation.ChampionHpMul(was), escorts = WaveRecipe.Escorts(tier) > WaveRecipe.Escorts(was);
            if (grow) text += " The champions are bigger" + (escorts ? ", and they bring more friends." : ".");
            else if (escorts) text += " The champions bring more friends.";
            return text;
        }
    }
}
