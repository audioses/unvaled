using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unvaled.Services;

namespace Unvaled.Infra
{
    /// <summary>
    /// Brings features live at startup (ARCHITECTURE §2): dependency and member checks, patching, patch
    /// verification, and a per-feature tick circuit breaker. Patches are never removed at runtime.
    /// </summary>
    internal sealed class FeatureHost
    {
        public const int BreakerExceptions = 3;
        public const float BreakerWindowSeconds = 10f;

        private sealed class Entry
        {
            public Feature Feature;
            public bool Enabled;
            public readonly Queue<float> Failures = new Queue<float>();
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public IEnumerable<Feature> Features => _entries.Select(e => e.Feature);

        /// <summary>Register in dependency order (saveguard → gauntlet → cutsceneskip → devtools).</summary>
        public void Register(Feature feature, bool enabled)
        {
            if (_entries.Any(e => e.Feature.Id == feature.Id)) throw new ArgumentException("Duplicate feature " + feature.Id);
            _entries.Add(new Entry { Feature = feature, Enabled = enabled });
        }

        public void Start(ICollection<string> missingMembers)
        {
            foreach (Entry e in _entries) StartOne(e, missingMembers);
        }

        private void StartOne(Entry e, ICollection<string> missing)
        {
            Feature f = e.Feature;
            if (!e.Enabled) { Log.Info("host", f.Id + ": disabled in config"); return; }

            string[] deadDeps = f.Requires.Where(id => !_entries.Any(x => x.Feature.Id == id && x.Feature.Live)).ToArray();
            if (deadDeps.Length > 0) { Log.Error("host", f.Id + ": not live, requires " + string.Join(", ", deadDeps)); return; }

            string[] gone = f.RequiredMembers.Where(missing.Contains).ToArray();
            if (gone.Length > 0) { Log.Error("host", f.Id + ": not live, missing game members " + string.Join(", ", gone)); return; }

            var h = new Harmony("unvaled." + f.Id);
            f.Attach(h);
            try
            {
                f.Patch(h);
                MethodBase[] targets = f.PatchedTargets ?? new MethodBase[0];
                foreach (MethodBase t in targets)
                {
                    if (t == null) throw new InvalidOperationException("a patch target is null");
                    Patches info = Harmony.GetPatchInfo(t);
                    if (info == null || !info.Owners.Contains(h.Id))
                        throw new InvalidOperationException(Describe(t) + " does not carry " + h.Id);
                }
                f.Live = true;
                Log.Info("host", f.Id + ": live (" + targets.Length + " patches)");
                foreach (MethodBase t in targets)
                    Log.Info("host", "  " + Describe(t) + " owners: " + string.Join(", ", Harmony.GetPatchInfo(t).Owners.ToArray()));
            }
            catch (Exception ex)
            {
                Log.Error("host", f.Id + ": failed to go live: " + ex);
                try { h.UnpatchSelf(); } catch (Exception un) { Log.Error("host", un); }
                f.Live = false;
            }
        }

        /// <summary>Plugin Update, once SceneController is initialised.</summary>
        public void Tick(float dt, float now)
        {
            foreach (Entry e in _entries)
            {
                if (!e.Feature.Live) continue;
                try { e.Feature.Tick(dt); }
                catch (Exception ex) { OnTickFailure(e, ex, now); }
            }
        }

        private static void OnTickFailure(Entry e, Exception ex, float now)
        {
            Log.Error(e.Feature.Id, ex);
            e.Failures.Enqueue(now);
            while (e.Failures.Count > 0 && now - e.Failures.Peek() > BreakerWindowSeconds) e.Failures.Dequeue();
            if (e.Failures.Count < BreakerExceptions) return;

            // A run must be reverted before its driver stops ticking, or it is left half-applied. A level session's
            // driver is the Gauntlet feature's tick; another feature failing leaves the story level alone (Deviation 120).
            if (SaveGuard.Owner == GuardOwner.Gauntlet || (SaveGuard.Owner == GuardOwner.LevelSession && e.Feature.Id == "gauntlet"))
                FailSafe.Trip(e.Feature.Id + ": tick circuit breaker");
            e.Feature.Live = false;
            Log.Error("host", e.Feature.Id + ": " + BreakerExceptions + " tick exceptions within " + BreakerWindowSeconds + " s, off for this session");
        }

        public void Shutdown()
        {
            foreach (Entry e in _entries)
            {
                try { e.Feature.Shutdown(); }
                catch (Exception ex) { Log.Error(e.Feature.Id, ex); }
            }
        }

        private static string Describe(MethodBase m) => m.DeclaringType?.Name + "." + m.Name;
    }
}
