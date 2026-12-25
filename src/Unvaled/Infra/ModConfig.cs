using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Infra
{
    internal enum ArmouryMode { Draft, Roulette }
    internal enum DeathSummaryMode { Inline, AfterReload }
    internal enum MusicMode { Full, CampOnly, Off }
    internal enum CutsceneScope { Everywhere, CineScenesOnly }   // renamed from CineScenes/AnyCinema so old cfg values reset to Everywhere

    /// <summary>Every key of BepInEx/config/unvaled.cfg (ARCHITECTURE §10).</summary>
    internal sealed class ModConfig
    {
        public const string DefaultArenas = "Player_Equipment_DEMO,CH02_06a_combat_wolves,CH06_03_combat_stores,CH03_10_combat_clansman,CH07_04_prize";

        public readonly ConfigEntry<bool> Gauntlet, CutsceneSkip, DevTools;

        public readonly ConfigEntry<ulong> Seed;
        public readonly ConfigEntry<string> Arenas;
        public readonly ConfigEntry<bool> ShuffleMiddleArenas;
        public readonly ConfigEntry<ArmouryMode> Armoury;
        public readonly ConfigEntry<bool> RollCall;
        public readonly ConfigEntry<int> BreatherSeconds;
        public readonly ConfigEntry<DeathSummaryMode> DeathSummary;
        public readonly ConfigEntry<bool> HardEventKillSwitch;
        public readonly ConfigEntry<int> MaxAlive;
        public readonly ConfigEntry<SceneMode> Scenes;
        public readonly ConfigEntry<string> Bestiary;
        public readonly ConfigEntry<bool> Hunt;
        public readonly ConfigEntry<bool> SetPieces;
        public readonly ConfigEntry<bool> Rush;
        public readonly ConfigEntry<bool> BossSideSwipes;
        public readonly ConfigEntry<PressureMode> Pressure;
        public readonly ConfigEntry<string> HintsHeard;

        public readonly ConfigEntry<MusicMode> Music;
        public readonly ConfigEntry<int> MinFreeWrappers;
        public readonly ConfigEntry<int> AmbienceLoopCap;
        public readonly ConfigEntry<string> ClipOverrides;

        public readonly ConfigEntry<SpeechOutput> SpeechOutput;
        public readonly ConfigEntry<int> SapiRate;
        public readonly ConfigEntry<bool> ReplaceVoiceClips;

        /// <summary>Control paths per mod action, separated by ';'.</summary>
        public readonly Dictionary<ModAction, ConfigEntry<string>> Bindings = new Dictionary<ModAction, ConfigEntry<string>>();
        public readonly ConfigEntry<float> HoldSeconds;

        public readonly ConfigEntry<CutsceneScope> CutsceneScopeSetting;
        public readonly ConfigEntry<float> HoldToSkipSceneSeconds;

        public readonly ConfigEntry<bool> VerboseLog;
        public readonly ConfigEntry<string> StartArena;
        public readonly ConfigEntry<int> StartTier;

        public ModConfig(ConfigFile cfg)
        {
            Gauntlet = cfg.Bind("Features", "Arena", true, "Endless arena mode. Restart required; a disabled feature applies no patches.");
            CutsceneSkip = cfg.Bind("Features", "CutsceneSkip", true, "Skip story lines (tap) or fast-forward scenes (hold). Also honoured live.");
            DevTools = cfg.Bind("Features", "DevTools", false, "F10 clip audition, F11 sound-pool probe.");

            Seed = cfg.Bind("Gameplay", "Seed", 0UL, "0 = random per run; any other value = fixed seed (the seed is always logged).");
            Arenas = cfg.Bind("Gameplay", "Arenas", DefaultArenas, "Arena rotation (scene names from the built-in arena table), comma separated. Also known: Open_Combat_DEMO (the Nether Den, nether wolves; opt-in, not yet checked in game), "
                + "CH03_08b_combat_bandits (the Bandit Camp, bandits with bows; opt-in, not yet checked in game). A sixth arena makes every tier six rounds long.");
            ShuffleMiddleArenas = cfg.Bind("Gameplay", "ShuffleMiddleArenas", true, "Shuffle every arena except the first and the last.");
            Armoury = cfg.Bind("Gameplay", "Armoury", ArmouryMode.Draft, "Draft: take or keep each offer. Roulette: the set is forced every wave, copper x1.5.");
            RollCall = cfg.Bind("Gameplay", "RollCall", true, "false = the opening group spawns already fighting.");
            BreatherSeconds = cfg.Bind("Gameplay", "BreatherSeconds", 0, new ConfigDescription("0 = wait for Ready; otherwise a spoken countdown.", new AcceptableValueRange<int>(0, 120)));
            DeathSummary = cfg.Bind("Gameplay", "DeathSummary", DeathSummaryMode.Inline, "Where the death summary plays.");
            HardEventKillSwitch = cfg.Bind("Gameplay", "HardEventKillSwitch", false, "Contingency: also stop every scene script in the arena (patch C).");
            // Deviation 137: a new key, so the old "MaxAlive = 4" (then the most allowed) does not hold the bigger crowds back.
            MaxAlive = cfg.Bind("Gameplay", "MostAlive", 6, new ConfigDescription("Most enemies alive at once (three fight in melee, the rest wait and charge in); the sound-pool budget may lower it.", new AcceptableValueRange<int>(2, 6)));
            Scenes = cfg.Bind("Gameplay", "Scenes", SceneMode.FirstPerRun, "Short sound scenes: each arena's arrival, a new tier, the champion walking in. FirstPerRun: each arena and the first champion once per run, every new tier. Always: every time. Off: none. Enter, F4 or F8 skips one.");

            Bestiary = cfg.Bind("Gameplay", "Bestiary", Core.Bestiary.DefaultSources, "Story scenes loaded once per run for beasts (guests in waves 2-3 from Tier 2, beast champions from Tier 2, "
                + "the nether bear boss from CH05_03a_quest_treasure, the Guardian boss from CH04_03a_quest_temple, the Swamp Thing boss from CH03_04b_quest_swamp_thing, "
                + "the undead, their knight, the Undead Uncle boss and the Shaman duel's shaman from CH06_05_combat_shaman, the River raid's pirates from CH03_02_combat_ferry, "
                + "the Baker (the Burning Bakery and a boss) from CH05_03g_quest_freebird, Clansman Ridge's Raider Chief and the Sleeping camp's raiders from CH06_06_sneak). "
                + "Also known: Open_Combat_DEMO (nether wolves again). Empty = home families only.");
            // MILESTONE-3 Slice 5 and MILESTONE-4 Slices 1, 5 and 6: a config written with an earlier default gains the new scenes; a list the player edited is kept.
            Bestiary.Value = Core.Bestiary.Migrate(Bestiary.Value);
            // Renamed from BossSideSwipes (default false) so a saved false does not hide the swipe the player asked for.
            BossSideSwipes = cfg.Bind("Gameplay", "SideSwipes", true, "true (default): the Guardian and the General also swing from the side, "
                + "a wind-up that moves to one side, then a swing from that side. Their swipe had no swing sound in the game, so the mod gives it their ordinary swing. "
                + "false: they only swing from the front. Read when a run starts from the Unvaled menu (Again keeps the run's value); after editing this file, restart the game.");

            Pressure = cfg.Bind("Gameplay", "Pressure", PressureMode.Auto, "Auto: from Tier 3 (Tier 2 on Hard, always in Chaos) two attacks may come at once from different sides, "
                + "two arrows or axes may fly at once from different directions, and the gap after a landing or a charge is half a second instead of one. "
                + "Off: always one attack at a time. Always: the Auto rules from the first wave. Read at each wave.");
            Hunt = cfg.Bind("Gameplay", "Hunt", true, "Keep The Hunt among the set pieces: a bow round in the hunting forest, about 90 seconds or 10 arrows, copper for every kill. "
                + "false = never offered.");
            SetPieces = cfg.Bind("Gameplay", "SetPieces", true, "A set piece as each tier ends, picked at random with no repeat until all have played: the River raid, The Pursuit, "
                + "the Burning Bakery, the Shaman duel, the Sleeping camp or The Hunt. false = none.");
            Rush = cfg.Bind("Gameplay", "Rush", false, "Written by the Unvaled menu: true when its last run pick was Rush (one endless fight, no waves), "
                + "false after Start or Chaos run. Personal best then speaks the Rush best. Read when a run starts from the menu.");
            HintsHeard = cfg.Bind("Gameplay", "HintsHeard", "", "The key hints already heard; each plays once ever. Empty this to hear them all again.");

            Music = cfg.Bind("Audio", "Music", MusicMode.Full, "Full, CampOnly (silence behind telegraphs) or Off.");
            MinFreeWrappers = cfg.Bind("Audio", "MinFreeWrappers", 8, new ConfigDescription("Spawns wait while fewer sound voices are free.", new AcceptableValueRange<int>(0, 40)));
            AmbienceLoopCap = cfg.Bind("Audio", "AmbienceLoopCap", 2, new ConfigDescription("Self-playing ambience loops kept per arena.", new AcceptableValueRange<int>(0, 20)));
            ClipOverrides = cfg.Bind("Audio", "ClipOverrides", "", "Cue=EventName;Cue=EventName, e.g. ReadyPrompt=VO_menu_select_narrator. Checked at startup.");

            SpeechOutput = cfg.Bind("Speech", "Output", Core.SpeechOutput.Auto, "Live speech for lines the game has no clip for. Auto: NVDA when it is running, else Windows SAPI. Nvda, Sapi or Off. Also honoured live.");
            SapiRate = cfg.Bind("Speech", "SapiRate", 0, new ConfigDescription("SAPI speaking rate. NVDA uses its own settings.", new AcceptableValueRange<int>(-10, 10)));
            ReplaceVoiceClips = cfg.Bind("Speech", "ReplaceVoiceClips", true, "true: a line that has text speaks the text instead of its narrator clips and coin voice, so nothing is said twice. Sound effects and stings still play. Readouts in a wave (F1, F2) keep their clips.");

            BindInput(cfg, ModAction.OpenMenu, "<Keyboard>/f9;<Gamepad>/rightStickPress", "Open the Unvaled menu (main menu only).");
            BindInput(cfg, ModAction.Status, "<Keyboard>/f1;<Gamepad>/leftStickPress", "Status: HP and enemies left. Tap.");
            BindInput(cfg, ModAction.Progress, "<Keyboard>/f2;<Gamepad>/leftStickPress", "Progress: tier, round, wave, purse. Gamepad = hold.");
            BindInput(cfg, ModAction.Details, "<Keyboard>/f3;<Gamepad>/rightStickPress", "Details, and repeat the last announcement. Gamepad = hold.");
            BindInput(cfg, ModAction.Ready, "<Keyboard>/f4;<Gamepad>/rightStickPress", "Ready / skip the briefing / Again. Gamepad = tap.");
            BindInput(cfg, ModAction.ChooseLeft, "<Keyboard>/leftArrow;<Gamepad>/dpad/left", "Pick the left option.");
            BindInput(cfg, ModAction.ChooseRight, "<Keyboard>/rightArrow;<Gamepad>/dpad/right", "Pick the right option.");
            BindInput(cfg, ModAction.SkipCutscene, SkipKeys, "Tap = skip the line, hold = fast-forward the scene. In the story Enter is left to choices, confirmations and shops.");
            // Playtest: F8 was hard to reach, so Enter joined it. An unedited old default moves to the new one.
            if (Bindings[ModAction.SkipCutscene].Value == OldSkipKeys) Bindings[ModAction.SkipCutscene].Value = SkipKeys;
            HoldSeconds = cfg.Bind("Input", "HoldSeconds", 0.6f, new ConfigDescription("Tap/hold split for shared gamepad buttons.", new AcceptableValueRange<float>(0.2f, 2f)));

            CutsceneScopeSetting = cfg.Bind("Cutscene", "Scope", CutsceneScope.Everywhere, "Everywhere: any story scene, in cutscene levels and inside levels. CineScenesOnly: only *_cine_* levels.");
            HoldToSkipSceneSeconds = cfg.Bind("Cutscene", "HoldToSkipSceneSeconds", 1.0f, new ConfigDescription("Hold time that fast-forwards the scene.", new AcceptableValueRange<float>(0.2f, 5f)));

            VerboseLog = cfg.Bind("Debug", "VerboseLog", false, "Wave plans, every spawn, free-voice samples.");
            StartArena = cfg.Bind("Debug", "StartArena", "", "Start runs in this arena (testing).");
            StartTier = cfg.Bind("Debug", "StartTier", 1, new ConfigDescription("Start runs at this tier (testing).", new AcceptableValueRange<int>(1, NumberSpeech.MaxTier)));
        }

        private const string OldSkipKeys = "<Keyboard>/f8;<Gamepad>/leftStickPress";
        private const string SkipKeys = "<Keyboard>/enter;<Keyboard>/numpadEnter;<Keyboard>/f8;<Gamepad>/leftStickPress";

        private void BindInput(ConfigFile cfg, ModAction a, string def, string desc)
        {
            Bindings[a] = cfg.Bind("Input", a.ToString(), def, desc + " Input System control paths separated by ';'.");
        }

        public IEnumerable<string> ArenaList => (Arenas.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0);

        public string[] BestiaryScenes =>
            Core.Bestiary.Scenes((Bestiary.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0), null);

        /// <summary>False when Gameplay.Arenas names no known arena: the Gauntlet then stays off (degraded menu).</summary>
        public bool HasUsableArena => ArenaRotation.Build(ArenaList, false, new Rng(1), null).Length > 0;

        /// <summary>Startup checks: unknown arenas and cues are reported and ignored (ARCHITECTURE §10).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            string[] rotation = ArenaRotation.Build(ArenaList, false, new Rng(1), errors);
            if (rotation.Length == 0) errors.Add("Arenas: no usable arena; no run can start");
            if (StartArena.Value.Length > 0 && Core.Arenas.ByScene(StartArena.Value) == null)
                errors.Add("StartArena: '" + StartArena.Value + "' is not a known arena");
            Core.Bestiary.Scenes((Bestiary.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0), errors);
            Clips.ParseOverrides(ClipOverrides.Value, errors);
            return errors;
        }
    }
}
