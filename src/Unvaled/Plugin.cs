using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Features.CutsceneSkip;
using Unvaled.Features.DevTools;
using Unvaled.Features.Gauntlet;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled
{
    /// <summary>The shared services, built once in Awake and handed to features through their constructors.</summary>
    internal sealed class ModServices
    {
        public ModConfig Config;
        public SoundCatalog Catalog;
        public Speech Speech;
        public Announcer Announcer;
        public MusicDirector Music;
        public PlaceDirector Places;
        public InputService Input;
        public ArenaService Arena;
        public TemplateBank Templates;
        public BestiaryLoader Bestiary;
        public Spawner Spawner;
        public Stage Stage;
        public LoadoutService Loadout;
        public RecordStore Records;
        public RunSaveStore SavedRun;
    }

    [BepInPlugin(Guid, Name, Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "unvaled", Name = "Unvaled", Version = "1.1.0";

        private ModServices _s;
        private FeatureHost _host;
        private GauntletFeature _gauntlet;

        // Nothing here touches Manager<T>.Instance: BepInEx loads before the Init scene exists (critic C3).
        private void Awake()
        {
            Log.Init(Logger);
            var cfg = new ModConfig(Config);
            Log.Verbose = cfg.VerboseLog.Value;
            foreach (string e in cfg.Validate()) Log.Error("config", e);

            var missing = GameAccess.Validate();
            var catalog = new SoundCatalog(Clips.ParseOverrides(cfg.ClipOverrides.Value, null));
            var arena = new ArenaService(() => cfg.AmbienceLoopCap.Value);
            var speech = new Speech(cfg, Path.GetDirectoryName(typeof(Plugin).Assembly.Location));
            _s = new ModServices
            {
                Config = cfg,
                Catalog = catalog,
                Speech = speech,
                Announcer = new Announcer(catalog, speech),
                Music = new MusicDirector(catalog, () => cfg.Music.Value),
                Places = new PlaceDirector(catalog),
                Input = new InputService(cfg),
                Arena = arena,
                Templates = new TemplateBank(),
                Bestiary = new BestiaryLoader(),
                Spawner = new Spawner(arena),
                Stage = new Stage(catalog, arena, () => cfg.MinFreeWrappers.Value),
                Loadout = new LoadoutService(),
                Records = new RecordStore(Path.Combine(Paths.ConfigPath, "Unvaled.records.txt")),
                SavedRun = new RunSaveStore(Path.Combine(Paths.ConfigPath, "Unvaled.run.txt")),
            };
            AudioMenu.Init(_s.Announcer, _s.Input);
            FailSafe.Init(_s.Announcer);

            _host = new FeatureHost();
            // Dependency order: saveguard → gauntlet → cutsceneskip → devtools. The save guard is not a user
            // toggle: it is on exactly when the Gauntlet is, and the Gauntlet requires it. A config with no usable
            // arena could never start a run: the Gauntlet stays off and F9 answers with the error sting.
            bool gauntlet = cfg.Gauntlet.Value && cfg.HasUsableArena;
            _host.Register(new SaveGuardFeature(), gauntlet);
            _gauntlet = new GauntletFeature(_s);
            _host.Register(_gauntlet, gauntlet);
            // No patches, so it can always go live; Features.CutsceneSkip is checked every frame instead (§10).
            _host.Register(new CutsceneSkipFeature(_s), true);
            _host.Register(new DevToolsFeature(_s), cfg.DevTools.Value);
            _host.Start(missing);

            Log.Info("plugin", Name + " " + Version + " (game " + Application.version + ", Assembly-CSharp " + GameAccess.GameAssemblyMvid() + ")");
            Log.Info("plugin", "live features: " + string.Join(", ", _host.Features.Where(f => f.Live).Select(f => f.Id).DefaultIfEmpty("none").ToArray()));
            Log.Info("plugin", missing.Count == 0 ? "all game members resolved" : "missing game members: " + string.Join(", ", missing.ToArray()));
        }

        private void Update()
        {
            if (!SceneController.Initialized) return;
            float dt = Time.deltaTime;
            Guard.Run("input", _s.Input.Tick);
            Guard.Run("menu", AudioMenu.TickAll);
            Guard.Run("announcer", () => _s.Announcer.Tick(dt));
            _host.Tick(dt, Time.realtimeSinceStartup);
            // DESIGN §4.1: an enabled Gauntlet that could not go live still answers F9, with the error sting.
            if (_s.Config.Gauntlet.Value && !_gauntlet.Live)
                Guard.Run("gauntlet/degraded", () => GauntletMenu.TickDegraded(_s), trip: false);
        }

        // Deviation 129: after every AudioWrapper.Update has set its own room's reverb.
        private void LateUpdate()
        {
            if (!SceneController.Initialized || _s == null) return;
            Guard.Run("places", _s.Places.LateTick, trip: false);
        }

        private void OnDestroy()
        {
            _host?.Shutdown();
            Guard.Run("shutdown", AudioMenu.ForceCloseAll, trip: false);
            _s?.Input.Dispose();
            _s?.Speech.Dispose();   // kills the SAPI helper
        }
    }
}
