using System;

namespace Unvaled.Core
{
    /// <summary>What the fight sounds like right now, for <see cref="MusicLadder.Level"/>.</summary>
    public struct FightMood
    {
        public int Alive, Queued, Tier;
        public bool Champion, Boss;
        /// <summary>The player's health share, 0 to 1.</summary>
        public float Health;
    }

    /// <summary>
    /// Adaptive fight music (playtest: "use adaptive music, there are various high intensity loops"). The game has no
    /// music state, only loops at several intensities in the persistent COMBAT bank, so the fight picks a rung and the
    /// director crossfades loops. Each rung has two loops; a wave keeps one variant.
    /// </summary>
    public static class MusicLadder
    {
        public const int Calm = 0, Low = 1, Mid = 2, High = 3, Boss = 4;

        private static readonly Cue[][] Tracks =
        {
            new[] { Cue.MusicCalm, Cue.MusicCalmDrums },
            new[] { Cue.MusicWave, Cue.MusicDrums },
            new[] { Cue.MusicWave3, Cue.MusicDark },
            new[] { Cue.MusicChampion, Cue.MusicDrumsFinal },
            new[] { Cue.MusicBoss, Cue.MusicBoss },
        };

        public static Cue Track(int level, int variant) => Tracks[Math.Max(Calm, Math.Min(Boss, level))][variant & 1];

        /// <summary>A boss tops it; a crowd or a champion climbs; low health climbs a rung; the last foe with none to come calms it.</summary>
        public static int Level(FightMood m)
        {
            if (m.Boss) return Boss;
            int level = m.Champion || m.Alive >= 4 ? High
                      : m.Alive >= 3 || (m.Alive >= 2 && m.Queued > 0) || m.Tier >= 3 ? Mid
                      : Low;
            if (m.Alive > 0 && m.Health < LowHealth) level = Math.Min(High, level + 1);
            else if (m.Alive <= 1 && m.Queued == 0 && !m.Champion) level = Calm;
            return level;
        }

        public const float LowHealth = 0.35f;
    }

    /// <summary>Keeps the loops from flapping: a climb waits <see cref="UpGap"/> since the last change, a fall must hold <see cref="DownHold"/>.</summary>
    public sealed class MusicPacer
    {
        public const float UpGap = 4f, DownHold = 8f;
        private int _level = -1;
        private float _since, _below;

        public void Reset() { _level = -1; _since = _below = 0f; }

        /// <summary>The rung to switch to now, or null to keep the current loop.</summary>
        public int? Tick(float dt, int want)
        {
            _since += dt;
            if (_level < 0 || (want > _level && _since >= UpGap)) return Set(want);
            if (want >= _level) { _below = 0f; return null; }
            _below += dt;
            return _below >= DownHold ? Set(want) : (int?)null;
        }

        private int Set(int level)
        {
            _level = level;
            _since = _below = 0f;
            return level;
        }
    }
}
