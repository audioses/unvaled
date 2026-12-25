using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    internal static class SceneAdapter
    {
        /// <summary>
        /// Stops the arena's story scripts before any can start (they start only once LevelLoading is false).
        /// The GameObjects stay active because they may parent ambience (critic §2.12).
        /// </summary>
        public static int DisableEventManagers(Scene s)
        {
            int n = 0;
            foreach (EventManager m in All<EventManager>(s))
            {
                m.enabled = false;
                n++;
            }
            return n;
        }

        /// <summary>
        /// Keeps the <paramref name="keep"/> self-playing ambience loops nearest the listener and stops the rest,
        /// leaving sound-pool room for telegraphs. Returns how many were stopped.
        /// </summary>
        public static int CapAmbience(Scene s, int keep, Vector3 listener)
        {
            List<EnvironmentSound> loops = All<EnvironmentSound>(s)
                .Where(e => e.isActiveAndEnabled && G.Get<bool>(G.EnvironmentPlayOnStart, e))
                .OrderBy(e => (e.transform.position - listener).sqrMagnitude)
                .ToList();
            for (int i = keep; i < loops.Count; i++) loops[i].StopSound();
            return Mathf.Max(0, loops.Count - keep);
        }

        /// <summary>A prey spawner's live spawns: its tracked slots, active ones only (deviation 91).</summary>
        public static IEnumerable<GameObject> Spawned(Reinforcements r) =>
            (G.Get<GameObject[]>(G.ReinforcementsCharacters, r) ?? new GameObject[0]).Where(c => c && c.activeInHierarchy);

        /// <summary>At most <paramref name="n"/> spawns alive from this spawner (its Update spawns up to that in one frame).</summary>
        public static void LimitAlive(Reinforcements r, int n) => G.Set(G.ReinforcementsMaxAlive, r, n);

        public static IEnumerable<T> All<T>(Scene s) where T : Component
        {
            if (!s.IsValid() || !s.isLoaded) yield break;
            foreach (GameObject root in s.GetRootGameObjects())
                foreach (T c in root.GetComponentsInChildren<T>(true))
                    yield return c;
        }
    }
}
