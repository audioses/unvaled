using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// NEXT-MILESTONE §1.3 step 2: beasts exist only as story-scene instances, so once per run the source scenes are
    /// loaded additively, made inert before any Start (every root inactive in sceneLoaded), their enemies copied into
    /// a bestiary held in Init, and unloaded again. Nothing here is private game state, so it needs no Game/ handle.
    /// </summary>
    internal sealed class BestiaryLoader
    {
        public readonly TemplateBank Templates = new TemplateBank(keep: true);

        private string _loading;   // the source scene in flight; the CharacterStart prefix captures its enemies too
        private Scene _loaded;
        private bool _cancelled;

        // What a source scene's Awake overwrites: PlayerSpawnPoint sets the location fields, MusicFadeOutOverride its
        // static (and clears it again in OnDestroy at the unload).
        private LocationType _location;
        private Hubs _hub;
        private bool _isHub, _characterMenu;
        private MusicFadeOutOverride _fadeOverride;

        public bool IsLoading(Scene s) => _loading != null && s.name == _loading;

        /// <summary>Loads, captures and unloads each scene in turn. Fails open: a scene that fails only leaves its families out.</summary>
        public IEnumerator Build(string[] scenes)
        {
            _cancelled = false;
            float started = Time.realtimeSinceStartup;
            foreach (string name in scenes)
            {
                if (_cancelled) yield break;
                if (!Application.CanStreamedLevelBeLoaded(name))
                {
                    Log.Warn("bestiary", name + " cannot be loaded; skipped");
                    continue;
                }
                SaveGlobals();
                _loading = name;
                SceneManager.sceneLoaded += OnLoaded;
                AsyncOperation load = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
                while (load != null && !load.isDone) yield return null;
                if (load == null)
                {
                    SceneManager.sceneLoaded -= OnLoaded;
                    _loading = null;
                }
                if (_cancelled || !_loaded.IsValid()) continue;

                Capture(_loaded);
                AsyncOperation unload = SceneManager.UnloadSceneAsync(_loaded);
                if (unload == null) Log.Warn("bestiary", name + " could not be unloaded; it stays loaded, inert");
                while (unload != null && !unload.isDone) yield return null;
                RestoreGlobals();   // MusicFadeOutOverride.OnDestroy cleared the static
                _loaded = default(Scene);
                _loading = null;
            }
            Templates.Revalidate();
            Log.Info("bestiary", "built in " + (Time.realtimeSinceStartup - started).ToString("0.0") + " s: "
                                 + string.Join(", ", Templates.Families.OrderBy(f => f).DefaultIfEmpty("no families").ToArray()));
            ISet<string> families = Templates.Families;
            foreach (BossDef b in Bosses.All)
                if (families.Contains(b.Id)) Log.Info("boss", b.Name + " is in the boss pool");
                else
                {
                    List<string> missing = Bosses.MissingStages(b, Templates.Keys);
                    Log.Warn("boss", b.Name + " is left out of the boss pool: no usable " + (missing.Count > 0 ? string.Join(", ", missing.ToArray()) : b.Id)
                                     + " template (see its source scene in Gameplay.Bestiary and the \"rejected\" line above)");
                }
        }

        // Unity raises sceneLoaded after Awake and OnEnable but before any Start, so nothing in the scene has run its
        // story, ambience or enemy start yet; an inactive root never will.
        private void OnLoaded(Scene s, LoadSceneMode mode)
        {
            if (s.name != _loading) return;
            SceneManager.sceneLoaded -= OnLoaded;
            Guard.Run("bestiary/inert", () =>
            {
                foreach (GameObject root in s.GetRootGameObjects())
                {
                    // Active ones only: an inactive one never woke, so it posts nothing. Enemies keep theirs for their clones.
                    foreach (AkEvent ev in root.GetComponentsInChildren<AkEvent>())
                        if (ev.GetComponentInParent<BaseEnemy>() == null) Silence(ev);
                    root.SetActive(false);
                }
                RestoreGlobals();
            }, trip: false);
            if (_cancelled)
            {
                SceneManager.UnloadSceneAsync(s);
                _loading = null;
                return;
            }
            _loaded = s;
        }

        // Deviation 104: a scene's Ak events also post on Disable (the SetActive above) and on Destroy (the unload),
        // and the temple's wind loop and rockslides are in the always-loaded Enviro_SFX bank. Unhook both triggers
        // without firing them, and stop what an Awake or OnEnable trigger already posted.
        private static void Silence(AkEvent ev)
        {
            ev.triggerList.RemoveAll(id => id == AkTriggerHandler.DESTROY_TRIGGER_ID);
            ev.DoDestroy();   // unhooks the Disable trigger; OnDestroy then does nothing
            if (ev.triggerList.Contains(AkTriggerHandler.AWAKE_TRIGGER_ID) || ev.triggerList.Contains(AkTriggerHandler.ON_ENABLE_TRIGGER_ID))
                ev.Stop(0);
        }

        private void Capture(Scene s)
        {
            int n = 0;
            try
            {
                foreach (GameObject root in s.GetRootGameObjects())
                    foreach (BaseEnemy e in root.GetComponentsInChildren<BaseEnemy>(true))
                    {
                        Templates.Capture(e);
                        n++;
                    }
            }
            catch (Exception ex) { Log.Error("bestiary/" + s.name, ex); }
            Log.Info("bestiary", s.name + ": " + n + " enemies looked at");
        }

        /// <summary>The run is over: the bestiary is not in any arena, so its holder is destroyed here.</summary>
        public void Destroy()
        {
            _cancelled = true;
            if (_loading != null) RestoreGlobals();
            if (_loaded.IsValid())
            {
                if (_loaded.isLoaded) SceneManager.UnloadSceneAsync(_loaded);
                _loading = null;   // still set only while a load is in flight: OnLoaded then unloads it and clears this
            }
            _loaded = default(Scene);
            Templates.Destroy();
        }

        private void SaveGlobals()
        {
            _location = GameManager.LocationType;
            _hub = GameManager.Hub;
            _isHub = GameManager.isHub;
            _characterMenu = GameManager.allowCharacterMenu;
            _fadeOverride = MusicManager.MusicFadeOutOverride;
        }

        private void RestoreGlobals()
        {
            GameManager.LocationType = _location;
            GameManager.Hub = _hub;
            GameManager.isHub = _isHub;
            GameManager.allowCharacterMenu = _characterMenu;
            MusicManager.MusicFadeOutOverride = _fadeOverride;
        }
    }
}
