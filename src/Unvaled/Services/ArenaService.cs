using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// Loading arenas and making a freshly loaded one safe (ARCHITECTURE §6): story scripts off, an arena root for
    /// everything the mod spawns, ambience capped, Abandon Quest hidden.
    /// </summary>
    internal sealed class ArenaService
    {
        private readonly Func<int> _ambienceCap;

        public ArenaService(Func<int> ambienceCap) { _ambienceCap = ambienceCap; }

        /// <summary>The scene the current or last load is heading to.</summary>
        public string PendingScene { get; private set; }

        /// <summary>Parent of every clone; lives in the arena scene, so Unity's unload is the cleanup.</summary>
        public Transform Root { get; private set; }

        /// <summary>Only scenes in the compiled Arenas table, and The Hunt's forest, can ever be loaded.</summary>
        public bool IsArena(string scene) => scene != null && (Arenas.ByScene(scene) != null || scene == Hunt.Scene);

        /// <summary>false while a level is loading (the game would drop the call); the caller retries next frame.</summary>
        public bool TryLoad(string scene)
        {
            if (!IsArena(scene) || !Application.CanStreamedLevelBeLoaded(scene))
                throw new InvalidOperationException("'" + scene + "' is not a loadable arena");
            if (SceneController.LevelLoading) return false;
            Log.Info("arena", "loading " + scene);
            SceneController.LoadScene(scene);
            return true;
        }

        /// <summary>From the LoadScene/Reload prefixes. Reload passes CurrentLevel, because it bypasses LoadScene.</summary>
        internal void OnLoadStarting(string target)
        {
            if (SceneController.LevelLoading) return;   // the game drops this load; nothing changes
            PendingScene = target;
            Root = null;
        }

        /// <summary>
        /// From the PlayerManager.OnLevelLoaded postfix, while LevelLoading is still true, so before any EventManager
        /// can start (critic C3, §2.12).
        /// </summary>
        internal void OnLevelLoaded()
        {
            GameManager.DisableAbandonQuest = true;   // reset by the game on every load
            Scene s = SceneManager.GetSceneByName(SceneController.CurrentLevel);
            if (!s.IsValid() || !s.isLoaded) throw new InvalidOperationException("arena scene " + SceneController.CurrentLevel + " is not loaded");
            if (SceneController.CurrentLevel != PendingScene)
                Log.Warn("arena", "loaded " + SceneController.CurrentLevel + " but expected " + PendingScene);

            int events = SceneAdapter.DisableEventManagers(s);
            var root = new GameObject("VG_Arena");
            SceneManager.MoveGameObjectToScene(root, s);   // the active scene is always Init (critic §2.1)
            Root = root.transform;
            int stopped = SceneAdapter.CapAmbience(s, _ambienceCap(), PlayerManager.Player.transform.position);
            Log.Info("arena", s.name + " ready: " + events + " event managers off, " + stopped + " ambience loops stopped");
        }
    }
}
