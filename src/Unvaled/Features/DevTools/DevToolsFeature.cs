using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.DevTools
{
    /// <summary>
    /// In-game verification (ARCHITECTURE §14.3), off by default. F10 auditions Clips.Known one clip per press
    /// (Shift+F10 steps back), F11 logs the sound pool and melee slots, and every scene load outside a run logs
    /// each enemy as a template candidate (the M1 capture log). Log output only; nothing is changed in the game.
    /// </summary>
    internal sealed class DevToolsFeature : Feature
    {
        private readonly ModServices _s;
        private readonly string[] _clips = Clips.Known.OrderBy(c => c, System.StringComparer.Ordinal).ToArray();
        private readonly ILookup<string, Cue> _cuesByEvent = Clips.Default.ToLookup(kv => kv.Value, kv => kv.Key);
        private int _next;
        private bool _wasLoading = true;

        public DevToolsFeature(ModServices s) { _s = s; }

        public override string Id => "devtools";

        protected internal override MethodBase[] PatchedTargets => new MethodBase[0];

        protected internal override void Patch(Harmony h) { }

        // Each tool fails on its own (trip: false): a missing game member must not take the audition down with it.
        public override void Tick(float dt)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame)
                Guard.Run("devtools/audition", () => Audition(kb.shiftKey.isPressed ? -1 : 1), trip: false);
            if (kb != null && kb.f11Key.wasPressedThisFrame)
                Guard.Run("devtools/pool", ProbePool, trip: false);

            bool loading = SceneController.LevelLoading;
            if (_wasLoading && !loading && SaveGuard.Owner != GuardOwner.Gauntlet)   // during a run TemplateBank logs its own captures
                Guard.Run("devtools/templates", ScanTemplates, trip: false);
            _wasLoading = loading;
        }

        // NEXT-MILESTONE §4.5: the scenes' events come first, so a bad line can be flagged by its number. An arena's
        // own bank is loaded only in that arena, so its scene events are listed there (and the tier scene's anywhere).
        private void Audition(int step)
        {
            List<KeyValuePair<string, string>> scenes = SceneClips();
            string[] clips = scenes.Select(kv => kv.Key).Concat(_clips.Where(c => scenes.All(kv => kv.Key != c))).ToArray();
            if (clips.Length == 0) return;
            if (step < 0) _next = (_next - 2 + 2 * clips.Length) % clips.Length;   // back to the one before the last played
            int i = _next % clips.Length;
            string ev = clips[i];
            _next = (i + 1) % clips.Length;
            string cues = string.Join(", ", _cuesByEvent[ev].Select(c => c.ToString()).ToArray());
            string scene = scenes.FirstOrDefault(kv => kv.Key == ev).Value;
            Log.Info("devtools", "audition " + (i + 1) + "/" + clips.Length + ": " + ev
                + (scene != null ? " (scene " + scene + ")" : "")
                + (cues.Length > 0 ? " = " + cues : Clips.Alternates.Contains(ev) ? " (alternate)" : ""));
            _s.Announcer.SayNow(new Utterance(Channel.Narrator).Clips(new[] { ev }));
        }

        /// <summary>Event → the scenes using it, for this level: its arena's arrival and entrance, and the tier scene.</summary>
        private static List<KeyValuePair<string, string>> SceneClips()
        {
            ArenaDef arena = Arenas.ByScene(SceneController.CurrentLevel);
            var plans = new List<ScenePlan>();
            if (arena != null) plans.AddRange(Scenes.Arrivals.Where(p => p.ArenaId == arena.Id).Concat(new[] { Scenes.Return(arena.Id), Scenes.Champion(arena.Id) }).Where(p => p != null));
            plans.AddRange(Scenes.RushArrivals);
            plans.Add(Scenes.Tier(2));
            return plans.SelectMany(p => p.Events.Select(e => new KeyValuePair<string, string>(e, p.Key)))
                        .GroupBy(kv => kv.Key)
                        .Select(g => new KeyValuePair<string, string>(g.Key, string.Join(", ", g.Select(kv => kv.Value).Distinct().ToArray())))
                        .ToList();
        }

        private static void ProbePool()
        {
            AudioWrapper[] all = AudioAdapter.Wrappers();
            string[] active = all.Where(w => w && w.gameObject.activeSelf)
                .Select(w => (w.SoundEvent ? w.SoundEvent.name : "?") + "@" + w.goID).ToArray();
            Log.Info("devtools", "pool: " + AudioAdapter.FreeWrappers() + "/" + all.Length + " free; " + active.Length + " active: " + string.Join(", ", active));

            BaseEnemy[] enemies = CombatAdapter.Enemies();
            var slots = new[] { CombatManager.eSlot.Left, CombatManager.eSlot.Center, CombatManager.eSlot.Right }
                .Select(s => s + "=" + (enemies.FirstOrDefault(e => e && e.MeleeSlot == s)?.name ?? "open")).ToArray();
            Log.Info("devtools", "melee slots: " + string.Join(", ", slots) + "; registered enemies " + enemies.Count(e => e)
                + ", CombatManager.EnemyCount " + CombatManager.EnemyCount);
        }

        // Read-only: Inspect reads the scene originals; MakeArenaTemplate is never called here.
        private static void ScanTemplates()
        {
            string level = SceneController.CurrentLevel;
            Scene scene = SceneManager.GetSceneByName(level ?? "");
            List<IGrouping<string, BaseEnemy>> keys = SceneAdapter.All<BaseEnemy>(scene).GroupBy(TemplateBank.KeyOf).ToList();
            if (keys.Count == 0) return;

            ArenaDef arena = Arenas.ByScene(level);
            Log.Info("devtools", "template scan " + level + (arena != null ? " (arena " + arena.Id + ")" : "") + ": "
                + keys.Sum(g => g.Count()) + " enemies, " + keys.Count + " keys");
            foreach (IGrouping<string, BaseEnemy> g in keys)
                Guard.Run("devtools/templates", () => LogCandidate(g.Key, g.First(), g.Count(), arena), trip: false);
        }

        private static void LogCandidate(string key, BaseEnemy e, int count, ArenaDef arena)
        {
            Template t = EnemyAdapter.Inspect(e, key);
            EnemyRole? role = arena?.RoleFor(key);
            string verdict = t.Rejected != null
                ? "rejected: " + t.Rejected
                : "ok hp=" + t.Authored.Hp + " preAttack=" + t.Times.PreAttack + " rangeHit=" + e.rangeHitChance + " caps=" + t.Caps
                    + (EnemyAdapter.SideSwipeProblem(e) is string swipe ? " side swipes would be off (" + swipe + ")" : "");
            Log.Info("devtools", "  " + key + " (" + Phrases.EnemyName(key, role ?? EnemyRole.Basic) + ") x" + count + (e.gameObject.activeInHierarchy ? "" : " (inactive)")
                + " role=" + (role.HasValue ? role.Value.ToString() : "none") + " " + verdict);
        }
    }
}
