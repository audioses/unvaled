using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Deviation 143 (playtest: "randomly some enemies can do their commentary between rushes; wolf howls, bear roars"):
    /// one enemy at a time, waiting its turn or running in from afar, calls out in its own voice. Through the game's own
    /// Talk: the call takes the place of its breathing (no extra voice of the pool), and its next shout or hurt cuts it.
    /// Sound only, never the game's Taunt state.
    /// </summary>
    internal sealed class Calls
    {
        /// <summary>The breath it replaces may still hold its voice for a moment; below this the pool is left alone [G].</summary>
        private const int MinFree = 3;

        private readonly RunController _run;
        private readonly Rng _rng = new Rng((ulong)System.Environment.TickCount);   // its own: calls depend on timing, and a seeded run must repeat
        private BaseEnemy _caller;
        private SoundEvent _call;
        private bool _calling;
        private float _nextAt;

        public Calls(RunController run) { _run = run; }

        public void Reset()
        {
            _caller = null;
            _calling = false;
            _nextAt = _run.Clock + WarCalls.Gap(_rng);
        }

        /// <param name="quiet">Nobody is attacking (a runner still far off does not count).</param>
        public void Tick(IEnumerable<Foe> foes, bool quiet)
        {
            // Nothing calls over a wind-up, a draw, a shot in the air, a charge's scream or the game's own taunt (an opening to strike).
            bool clear = quiet && !_run.Threats.Warning && !CombatManager.CheckForTaunters();
            if (_calling)
            {
                if (_caller && SoundManager.IsSoundPlaying(_call, _caller.GetInstanceID()))
                {
                    if (clear) return;
                    // At once for its own bow draw or cast (no shout, so it would not cut the call); else it fades out.
                    SoundManager.StopSound(_call, _caller.GetInstanceID(), EnemyAdapter.IsThreatening(_caller) ? 0f : Stage.FadeSeconds);
                }
                _calling = false;
                _nextAt = _run.Clock + WarCalls.Gap(_rng);
            }
            if (!clear || _run.Clock < _nextAt) return;
            // The same one twice running only when no one else waits (Tier 1: three fight, one waits).
            List<Foe> waiting = foes.Where(f => f.Alive && !f.Fled && _run.S.Spawner.Started(f.Enemy) && Waiting(f.Enemy)).ToList();
            if (waiting.Count > 1) waiting.RemoveAll(f => f.Enemy == _caller);
            if (waiting.Count == 0 || AudioAdapter.FreeWrappers() < MinFree) return;
            Foe who = _rng.Pick(waiting);
            VoiceSet v = who.Enemy.VoiceSet;
            string call = WarCalls.Pick(Name(v.taunt), Name(v.found), Name(v.preAttack), _rng);
            _caller = who.Enemy;   // also when it has no voice: the next pick is someone else
            if (call == null) return;
            _call = _run.S.Catalog.Get(call);
            _calling = true;
            _caller.Talk(_call);
            Log.Info("wave", "call: " + who.Name + ", " + call + ", " + Distance(_caller).ToString("0") + " m");
        }

        private static bool Waiting(BaseEnemy e)
        {
            float d = Distance(e);
            return e.VoiceSet && e.MeleeSlot == CombatManager.eSlot.None && !EnemyAdapter.IsThreatening(e) && !e.IsTalking(false)
                   && d >= WarCalls.Near && d <= WarCalls.Far;
        }

        private static float Distance(BaseEnemy e) => Vector3.Distance(e.transform.position, PlayerManager.Player.transform.position);

        private static string Name(SoundEvent se) => se ? se.name : null;
    }
}
