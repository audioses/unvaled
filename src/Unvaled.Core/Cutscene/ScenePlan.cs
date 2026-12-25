using System;
using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>Where a scene beat sounds from (NEXT-MILESTONE §4.4). Bearings are degrees from the player's facing, + = right.</summary>
    public enum BeatSource
    {
        /// <summary>The player's front-centre source, like the mod's narrator.</summary>
        Narrator,
        /// <summary>Over the player's left shoulder, like the corner-man.</summary>
        Shepherd,
        /// <summary>A fixed point at Bearing / Distance, placed when the beat starts.</summary>
        Point,
        /// <summary>Slides from Bearing / Distance to ToBearing / ToDistance over the beat's MaxSeconds.</summary>
        Moving,
        /// <summary>The walking champion's head. A null Event plays its own taunt voice.</summary>
        Champion,
    }

    /// <summary>One sound of a scene. It is stopped (whole-second fade) once MaxSeconds have passed.</summary>
    public sealed class Beat
    {
        public string Event;
        public BeatSource Source;
        public float Bearing, Distance, ToBearing, ToDistance;
        public float StartAt, MaxSeconds;

        public float End => StartAt + MaxSeconds;
    }

    public enum SceneKind { Arrival, Champion, Tier }

    /// <summary>Gameplay.Scenes: FirstPerRun (default), Always, or Off.</summary>
    public enum SceneMode { FirstPerRun, Always, Off }

    /// <summary>A short audio scene before a round or a champion. Its Text is said through live speech when it ends.</summary>
    public sealed class ScenePlan
    {
        public SceneKind Kind;
        /// <summary>The arena whose bank its arena-only events come from; null for the tier scene.</summary>
        public string ArenaId;
        /// <summary>Tier scenes only: the new tier.</summary>
        public int Tier;
        public Beat[] Beats = new Beat[0];
        public string Text;
        /// <summary>Arrivals only: the arena's name, which leads the round line ("Wolf Hollow, round 2 of 5.") before Text.</summary>
        public string Place;
        /// <summary>The player walks forward this far from WalkAt (arrival), then is put back where they stood.</summary>
        public float WalkAt, WalkMeters;

        /// <summary>When the last beat ends: the scene's planned length.</summary>
        public float Length => Beats.Length == 0 ? 0f : Beats.Max(b => b.End);

        public string Key => Kind == SceneKind.Arrival ? "arrival/" + ArenaId : Kind == SceneKind.Tier ? "tier/" + Tier : "champion";

        public IEnumerable<string> Events => Beats.Where(b => b.Event != null).Select(b => b.Event);
    }

    /// <summary>
    /// Which scenes a run has played (the HintBook pattern, reset per StartRun, not per Again). FirstPerRun plays each
    /// arena's arrival once, each new tier once and the champion entrance once per run.
    /// </summary>
    public sealed class SceneBook
    {
        private readonly HashSet<string> _played = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>true when <paramref name="plan"/> should play now; it is then marked as played.</summary>
        public bool Due(ScenePlan plan, SceneMode mode)
        {
            if (plan == null || mode == SceneMode.Off) return false;
            bool first = _played.Add(plan.Key);
            return mode == SceneMode.Always || first;
        }

        /// <summary>A plan marked by <see cref="Due"/> that did not play after all: due again next time.</summary>
        public void Forget(ScenePlan plan) { if (plan != null) _played.Remove(plan.Key); }

        public void Reset() => _played.Clear();
    }
}
