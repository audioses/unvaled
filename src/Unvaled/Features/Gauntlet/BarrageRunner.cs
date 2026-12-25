using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// MILESTONE-4 §3: a Chaos wave's Arrow storm or Fireball barrage (<see cref="Barrage"/>). Each shot is a persistent
    /// draw or cast heard where it leaves from, 15 m out (a cast 10 m: <see cref="Barrage.FireDistance"/>), then the game's own projectile, under the thrown-weapon gate
    /// (<see cref="Threats.MayDrawOwn"/>; at Pressure a shot from another side may fly beside one in the air). Held while a volley opening has the bow up: Hunting control has no shield.
    /// </summary>
    internal sealed class BarrageRunner
    {
        private readonly RunController _run;
        private BarrageKind _kind;
        private Template _source;          // fired as this template: its ranged stats, and the thrower the game needs
        private WeaponRangedStats _stats;
        private float[] _volley;           // this volley's bearings, a shot each; null between volleys
        private int _shot;
        private float _volleyAt, _drawAt = -1f;
        private Vector3 _from;
        private bool _hintOwed;

        public BarrageRunner(RunController run) { _run = run; }

        /// <summary>
        /// The template a barrage fires as: for arrows any captured one holding the enemy bow (most humans and the undead
        /// do), for fire a captured fire caster, whose fireball is already the capped copy with the persistent cast.
        /// </summary>
        internal static Template Source(RunController run, BarrageKind kind)
        {
            if (kind == BarrageKind.Fire) return run.S.Bestiary.Templates.ForFamily(Bestiary.FireFamily).FirstOrDefault(t => t.Prefab);
            return run.S.Templates.All.Concat(run.S.Bestiary.Templates.All).FirstOrDefault(t =>
            {
                WeaponRangedStats w = t.Prefab ? EnemyAdapter.RangedStats(t.Prefab) : null;
                return w && w.name == Barrage.ArrowStats;
            });
        }

        /// <summary>The fight starts: the plan's barrage, if any, has its first volley <see cref="Barrage.FirstVolley"/> from now.</summary>
        public void Start(BarrageKind kind)
        {
            Stop();
            if (kind == BarrageKind.None) return;
            _source = Source(_run, kind);
            _stats = _source != null ? EnemyAdapter.RangedStats(_source.Prefab) : null;
            if (!_stats || !Barrage.Fair(_stats.Speed))
            {
                Log.Warn("wave", "barrage " + kind + " dropped: " + (!_stats ? "no template holds its projectile" : _stats.name + " is too fast to block"));
                return;
            }
            _kind = kind;
            _hintOwed = kind == BarrageKind.Arrows;
            _volleyAt = Time.time + Barrage.FirstVolley;
            Log.Info("wave", "barrage " + kind + ": " + _stats.name + " (fire " + (_stats.Fire ? _stats.Fire.name : "none") + ", flight "
                             + (_stats.Flight ? _stats.Flight.name : "none") + ", speed " + _stats.Speed.ToString("0.0") + ") as " + _source.Key);
        }

        public void Stop()
        {
            if (_drawAt >= 0f) _run.Threats.CancelOwn();
            _kind = BarrageKind.None;
            _volley = null;
            _drawAt = -1f;
        }

        /// <param name="held">The bow is up: nothing is drawn, and the next volley is a full first-volley wait away.</param>
        public void Tick(bool held)
        {
            if (_kind == BarrageKind.None) return;
            float now = Time.time;
            if (held)
            {
                _volleyAt = Mathf.Max(_volleyAt, now + Barrage.FirstVolley);
                return;
            }
            if (_drawAt >= 0f)
            {
                if (now - _drawAt < Barrage.WindUp) return;
                _drawAt = -1f;
                _run.Threats.ReleaseOwn(_source.Prefab, _stats, _from, _kind == BarrageKind.Arrows ? "arrow storm" : "fireball barrage", Barrage.WindUp);
                if (++_shot < _volley.Length) return;
                _volley = null;
                _volleyAt = now + Barrage.VolleyGap;
                return;
            }
            if (_volley == null)
            {
                if (now < _volleyAt) return;
                _volley = Barrage.Volley(_kind, _run.Rng);
                _shot = 0;
                // The Shepherd's own recorded hint, once, before the storm's first draw (a game clip, not mod speech).
                if (_hintOwed) _run.S.Announcer.Say(new Utterance(Channel.Shepherd).Clip(Cue.HintBlockArrows));
                _hintOwed = false;
            }
            if (_shot == 0 && _run.S.Announcer.Busy) return;   // a volley's first draw is never under speech
            if (!_run.Threats.MayDrawOwn(_volley[_shot])) return;
            bool arrows = _kind == BarrageKind.Arrows;
            _from = Draw(_run, arrows ? Cue.ArrowDraw : Cue.FireCast, _volley[_shot], arrows ? Barrage.Distance : Barrage.FireDistance);
            _drawAt = now;
        }

        /// <summary>
        /// A drawn own shot (after <see cref="Threats.MayDrawOwn"/>): its draw or cast heard at the bearing and distance from the
        /// player's facing; returns the world point it leaves from, for <see cref="Threats.ReleaseOwn"/> a wind-up later.
        /// </summary>
        internal static Vector3 Draw(RunController run, Cue draw, float bearing, float distance)
        {
            Transform p = PlayerManager.Player.transform;
            Vector3 forward = Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized;
            Vector3 from = p.position + Quaternion.Euler(0f, bearing, 0f) * forward * distance;
            from.y = ShotHeight;
            // Heard where it leaves from; vital: it is the shot's only warning.
            run.S.Stage.Play(new Beat
            {
                Event = run.S.Catalog.EventFor(draw), Source = BeatSource.Point, Bearing = bearing, Distance = distance, MaxSeconds = DrawHeardSeconds,
            }, vital: true);
            return from;
        }

        // WeaponProjectile.Update keeps every projectile at this height; the draw or cast may ring on past the release.
        private const float ShotHeight = 1.5f, DrawHeardSeconds = 3f;
    }
}
