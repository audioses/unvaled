using System.Collections;
using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using Object = UnityEngine.Object;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Runs one pre-battle scene (NEXT-MILESTONE §4.3) on the run's routines: its beats on the Stage, the player's
    /// walk and the champion's walk-in, never longer than MaxSeconds of real time. A beat's start is the latest it
    /// plays: when nothing sounds, the next one starts at once (Deviation 90). Skip, a phase change or the cap
    /// all end it the same way: sounds fade, the champion stands at its spot, the player is back where they stood.
    /// The caller says the plan's text afterwards.
    /// </summary>
    internal sealed class ScenePlayer
    {
        public const float MaxSeconds = 20f;

        private readonly RunController _run;
        private ScenePlan _plan;
        private bool _skip, _walked, _wasInvincible;
        private int _startFrame;
        private GameObject _walkTarget;
        private Vector3 _home;
        private Quaternion _homeRotation;
        private BaseEnemy _champion;
        private Vector3 _championSpot;

        public ScenePlayer(RunController run) { _run = run; }

        private Stage Stage => _run.S.Stage;

        public bool Playing => _plan != null;

        /// <summary>Seconds of the last scene that ran (scene time), up to its skip, cap or end.</summary>
        public float Elapsed { get; private set; }

        /// <summary>A press on the scene's first frame is not a skip (it was meant for whatever came before).</summary>
        public bool JustStarted => Time.frameCount == _startFrame;

        /// <summary>Real seconds since the last scene ended (skipped, cut or by itself).</summary>
        public float SinceEnd => Time.realtimeSinceStartup - _endedAt;

        private float _endedAt = float.NegativeInfinity;

        /// <summary>
        /// Plays <paramref name="plan"/>. An entrance walks <paramref name="champion"/> (frozen, started) to
        /// <paramref name="championSpot"/>.
        /// </summary>
        public IEnumerator Play(ScenePlan plan, BaseEnemy champion = null, Vector3 championSpot = default(Vector3))
        {
            Stop();
            _plan = plan;
            _skip = _walked = false;
            Elapsed = 0f;
            _startFrame = Time.frameCount;
            _champion = champion;
            _championSpot = championSpot;
            Log.Info("scene", plan.Key + " (" + plan.Length.ToString("0.0") + " s)");
            if (champion) EnemyAdapter.WalkTo(champion, championSpot);

            Beat[] beats = plan.Beats.OrderBy(b => b.StartAt).ToArray();
            float start = Time.realtimeSinceStartup;
            int next = 0;
            while (!_skip && Time.realtimeSinceStartup - start < MaxSeconds && Elapsed < plan.Length)
            {
                while (next < beats.Length && beats[next].StartAt <= Elapsed) Stage.Play(beats[next++], champion);
                if (plan.WalkMeters > 0f && !_walked && Elapsed >= plan.WalkAt)
                {
                    _walked = true;
                    Walk(plan.WalkMeters);
                }
                // No dead air: once a beat has played and nothing sounds, the next beat (or the end) comes now.
                // A walk under way is sound too (its steps): jumping to the end would make Stop place the walker.
                bool walking = (_walkTarget && PlayerAdapter.Walking) || EnemyAdapter.Walking(champion);
                if (next > 0 && !Stage.Busy && !walking)
                {
                    Elapsed = next < beats.Length ? beats[next].StartAt : plan.Length;
                    continue;
                }
                yield return null;
                if (!_skip) Elapsed += _run.R.Dt;
                Stage.Tick(_run.R.Dt);
            }
            if (!_skip && Elapsed < plan.Length) Log.Warn("scene", plan.Key + " cut at the " + MaxSeconds + " s cap");
            else if (!_skip) Log.Info("scene", plan.Key + " ended after " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s");
            Stop();
        }

        /// <summary>Enter, F4 / R3 tap or F8 / L3: the scene ends now; its text and the line after it are still said.</summary>
        public void Skip()
        {
            if (!Playing) return;
            Log.Info("scene", _plan.Key + " skipped");
            _skip = true;
            _run.S.Announcer.PlayOneShot(_run.S.Catalog.Get(Cue.MenuMove), Channel.Narrator);
            Stop();
        }

        /// <summary>Ends the scene (also from a phase change, which drops its routine): idempotent.</summary>
        public void Stop()
        {
            if (!Playing) return;
            _plan = null;
            _endedAt = Time.realtimeSinceStartup;
            Stage.StopAll();
            if (_walkTarget)
            {
                PlayerAdapter.StopWalk();   // before the destination goes: the walk state reads it every frame
                PlayerAdapter.Place(_home, _homeRotation);
                PlayerManager.Player.Invincible = _wasInvincible;
                Object.Destroy(_walkTarget);
            }
            _walkTarget = null;
            if (_champion && !_champion.Dead && Vector3.Distance(_champion.transform.position, _championSpot) > 0.05f)
                EnemyAdapter.Place(_champion, _championSpot);
            _champion = null;
        }

        // Straight ahead with the player's own steps; Stop puts them back, so the arena's spawn ring and ambience
        // stay where the load put them (and the walk cannot leave the arena's bounds).
        private void Walk(float meters)
        {
            if (!_run.S.Arena.Root) return;
            Transform p = PlayerManager.Player.transform;
            _home = p.position;
            _homeRotation = p.rotation;
            // A floor trigger on the path (DamageTrigger, OneShotDamageTrigger) must not hurt a walk the player did not choose.
            _wasInvincible = PlayerManager.Player.Invincible;
            PlayerManager.Player.Invincible = true;
            _walkTarget = new GameObject("VG_Walk");
            _walkTarget.transform.SetParent(_run.S.Arena.Root, false);
            _walkTarget.transform.position = p.position + Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized * meters;
            PlayerAdapter.WalkTo(_walkTarget.transform);
        }
    }
}
