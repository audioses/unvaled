using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using E = PlayerManager.eReactEvent;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// The Hunt (NEXT-MILESTONE §5): an opt-in bow round in the hunting forest between tiers. Hunting control with free
    /// movement; the scene's own prey spawners run only while the clock runs (patch 11), one prey at a time, each moved
    /// to a bearing around the player (deviation 91); each arrow is judged from the game's own counters, a miss is called
    /// and a hit or kill left to the game's own sounds (deviations 93, 94); every kill pays. Nothing here can kill the player: a lethal blow ends the round.
    /// </summary>
    internal sealed class HuntRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the round
        private const float TurnWait = 3f;     // a spawner that spawns nothing for this long passes its turn on

        private readonly RunController _run;
        private readonly List<Reinforcements> _spawners = new List<Reinforcements>();
        private readonly List<Squad> _squads = new List<Squad>();
        private readonly HashSet<GameObject> _seen = new HashSet<GameObject>();   // prey already placed
        private Stage _stage;
        private HuntingPlayerState _bow;
        private bool _latched, _warned, _moveHeld;
        private float _left, _stopLeft, _waited, _lastBearing, _liveAge, _livePlaced, _heldAt;
        private GameObject _live;   // the prey placed last
        private int _shot, _kills, _copper, _killBase, _escapes, _turn, _prey;
        private ControlType _control;
        private WeaponProjectile _arrow;
        private int[] _from;   // the game's counters as the arrow left the bow
        private Utterance _intro, _arrowLine;

        public HuntRound(RunController run) { _run = run; }

        /// <summary>The clock runs: patch 11 lets this scene's prey spawners through.</summary>
        public bool On => _stage == Stage.On;

        /// <summary>F1 and F2.</summary>
        public string Status => Phrases.HuntStatus(_left, Math.Max(0, Hunt.Arrows - _shot), _kills);

        private Announcer Say => _run.S.Announcer;

        /// <summary>A kill's copper, the plain kill reward of the tier ahead (the offer quotes the same).</summary>
        public static int Pay(int tier, bool roulette) => Rewards.Kill(KillKind.Normal, 1, tier, roulette);

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _shot = _kills = _copper = 0;
            _left = Hunt.Seconds;
            _warned = _moveHeld = false;
            _heldAt = float.NegativeInfinity;
            _arrow = null;
            _intro = _arrowLine = null;
            Scene scene = SceneManager.GetSceneByName(Hunt.Scene);
            _spawners.Clear();
            _spawners.AddRange(SceneAdapter.All<Reinforcements>(scene));
            foreach (Reinforcements r in _spawners) SceneAdapter.LimitAlive(r, 1);
            _seen.Clear();
            _turn = _prey = 0;
            _waited = _lastBearing = _liveAge = 0f;
            _live = null;
            _squads.Clear();
            _squads.AddRange(SceneAdapter.All<Squad>(scene));
            Player p = PlayerManager.Player;
            p.DisableMove = true;   // until the intro ends
            PlayerManager.SwitchControlType(ControlType.Hunting);   // the game's nock: bow ready
            _bow = p.CurrentState as HuntingPlayerState;
            PlayerAdapter.HoldBow(_bow);   // held every intro frame (HoldBowUntilReleased): no arrow before the clock
            _stage = Stage.Intro;
            Log.Info("hunt", _spawners.Count + " prey spawners, bow " + (p.WeaponRangedStats ? p.WeaponRangedStats.name : "none"));
            if (!p.WeaponRangedStats) { End(Phrases.HuntNoBow); return; }   // Hunting control without a bow NREs on the first draw
            if (_spawners.Count == 0) { End(Phrases.HuntNoGame); return; }
            RunAddress at = _run.Run.At;
            Say.Say(_intro = new Utterance(Channel.Shepherd).Clip(Cue.HuntIntro)
                                 .Text(_run.Intro(SetPiece.Hunt, () => Phrases.HuntIntro(at.Tier, Pay(at.Tier, _run.Roulette), _run.FirstHint(RunPhase.Hunt)))));
        }

        public void Tick(float dt, bool fresh)
        {
            HoldBowUntilReleased();
            if (_stage != Stage.Intro && _stage != Stage.On) return;
            bool ready = !fresh && _run.ReadyTapped();
            if (_stage == Stage.Intro)
            {
                // F4 or R3 skips the intro, as it skips a briefing; Enter or A as the line says (never Space: deviation 80).
                bool skip = ready || (!fresh && _run.SkipConfirmed());
                if (skip) Say.Drop(_intro);
                if (skip || !Say.Busy) Begin();
                return;
            }
            _left -= dt;
            _stopLeft -= dt;
            if (ready && StopConfirmed()) return;
            Place(dt);
            Kills();
            Escapes();
            ControlSwitch();
            Arrows();
            Held();
            if (!_warned && _left <= Hunt.WarnAt)
            {
                _warned = true;
                Say.Say(Lines.Narrator().Clip(Cue.MenuMove).Text(Phrases.HuntWarning(_left, Math.Max(0, Hunt.Arrows - _shot))));
            }
            if (_left <= 0f) End(Phrases.HuntTimeUp);
            else if (_shot >= Hunt.Arrows && _arrow == null) End(Phrases.HuntLastArrow);
        }

        private void Begin()
        {
            _stage = Stage.On;
            PlayerManager.Player.DisableMove = false;
            // The story wakes its spawners with events, and events are off: wake them here (their own object only).
            foreach (Reinforcements r in _spawners)
                if (r && !r.gameObject.activeSelf) r.gameObject.SetActive(true);
            int live = _spawners.Count(r => r && r.isActiveAndEnabled);
            Log.Info("hunt", "on: " + live + " of " + _spawners.Count + " prey spawners live");
            if (live == 0) { End(Phrases.HuntNoGame); return; }
            _killBase = KillCount();
            _escapes = Escaped();
            _control = PlayerManager.ControlType;
            _stopLeft = 0f;
            _latched = true;   // a draw key held through the intro draws only once let go
            PlayerAdapter.HoldBow(_bow);
            Say.Earcon(Cue.WaveEarcon, Channel.Narrator);   // the mod's clock starts: no game sound says it
        }

        private static int Count(E e) => PlayerManager.ReactionCount(e);

        /// <summary>
        /// Patch 11 during the clock (deviation 91): only the spawner whose turn it is spawns, and only once no prey from
        /// any spawner is alive (a dying or fleeing one counts until the game removes it).
        /// </summary>
        public bool Lets(Reinforcements r) => On && r && r == Turn() && !_spawners.Any(s => s && SceneAdapter.Spawned(s).Any());

        // The next spawner from _turn that can still spawn; the scene's spawners take turns, so the kinds of game alternate.
        private Reinforcements Turn()
        {
            for (int i = 0; i < _spawners.Count; i++)
            {
                Reinforcements r = _spawners[(_turn + i) % _spawners.Count];
                if (r && r.isActiveAndEnabled && !r.Complete()) return r;
            }
            return null;
        }

        // Deviation 91: the scene's spawn points and the game's own escape run (along the player's facing) kept every
        // prey ahead. Each new one is moved to a bearing around the player instead; the game's sounds tell where it is.
        private void Place(float dt)
        {
            bool alive = false;
            for (int i = 0; i < _spawners.Count; i++)
            {
                if (!_spawners[i]) continue;
                foreach (GameObject prey in SceneAdapter.Spawned(_spawners[i]).ToList())
                {
                    alive = true;
                    if (!_seen.Add(prey)) continue;
                    _turn = i + 1;
                    _waited = 0f;
                    Move(prey, false);
                }
            }
            if (alive) { Linger(dt); return; }
            _waited += dt;
            if (_waited < TurnWait) return;
            _waited = 0f;
            _turn = _spawners.IndexOf(Turn()) + 1;   // past the stalled spawner Turn() resolved to, not the raw index
        }

        // Deviation 92: nothing spawns while a prey lives (Lets), and a missed one wanders forever; once it has lingered and
        // wandered off it is placed again. Never mid-charge, mid-arrow, dying or fleeing (Escapes restarts the clock).
        private void Linger(float dt)
        {
            Player p = PlayerManager.Player;
            Character c = _live ? _live.GetComponent<Character>() : null;
            if (!c || c.Dead || _arrow != null || p.DisableMove || PlayerManager.ControlType != ControlType.Hunting) return;
            _liveAge += dt;
            float d = Vector3.ProjectOnPlane(_live.transform.position - p.transform.position, Vector3.up).magnitude;
            if (Hunt.PreyLingers(_liveAge, d, _livePlaced)) Move(_live, true);
        }

        private void Move(GameObject prey, bool again)
        {
            Player p = PlayerManager.Player;
            Vector3 forward = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
            Character c = prey.GetComponent<Character>();
            WeaponRangedStatsPlayer bow = p.WeaponRangedStats;
            float distance = Hunt.PreyDistance(c ? c.AwareNearRadius : 0f, p.Noise, bow ? bow.Speed * bow.Lifetime : 0f, _run.Rng);
            string name = (again ? _prey + " again" : (++_prey).ToString()) + ": " + prey.name.Replace("(Clone)", "").Trim();
            _live = prey;
            _liveAge = 0f;
            foreach (float bearing in Hunt.PreyBearings(_lastBearing, _run.Rng))
            {
                Vector3 dir = Quaternion.Euler(0f, bearing, 0f) * forward;
                if (PlayerAdapter.ClearDistance(dir, distance + 1f) <= distance) continue;   // a wall that way: the next bearing
                prey.transform.position = p.transform.position + dir * distance;   // at the player's height, as the arena's spawns
                _lastBearing = bearing;
                _livePlaced = distance;
                Log.Info("hunt", "prey " + name + " at " + bearing.ToString("0") + " deg " + Phrases.Direction(bearing) + ", "
                                 + distance.ToString("0.0") + " m");
                return;
            }
            Vector3 to = Vector3.ProjectOnPlane(prey.transform.position - p.transform.position, Vector3.up);
            float at = Vector3.SignedAngle(forward, to, Vector3.up);
            _livePlaced = to.magnitude;
            Log.Info("hunt", "prey " + name + " left where the game put it (walls on every bearing), at " + at.ToString("0") + " deg "
                             + Phrases.Direction(at) + ", " + to.magnitude.ToString("0.0") + " m");
        }

        // A fleeing boar is an enemy escaping (CombatManager.RemoveEnemy raises EscapedEnemy), silent on its own.
        private static int Escaped() => Count(E.EscapedAnimal) + Count(E.EscapedEnemy);

        // F4 and R3 mean "go" everywhere else, and R3 is the aiming stick's click: the first tap only asks.
        private bool StopConfirmed()
        {
            if (_stopLeft > 0f) { End(Phrases.HuntStopped); return true; }
            _stopLeft = StopWindow;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.HuntStopAsk));
            return false;
        }

        // A boar is a combat enemy (CombatManager counts it as an enemy); deer and rabbits are animals.
        private static int KillCount() => Count(E.KilledAnimal) + Count(E.KilledEnemy);

        private static int[] Counters() => new[]
        {
            KillCount(), Count(E.InjuredAnimal) + Count(E.InjuredEnemy), Count(E.ArrowAwareExitNear),
            Count(E.ArrowAwareExitFarLeft), Count(E.ArrowAwareExitFarRight),
        };

        private void Kills()
        {
            for (int k = KillCount() - _killBase; _kills < k; _kills++) _copper += _run.HuntKill();
        }

        private void Escapes()
        {
            int n = Escaped();
            if (n <= _escapes) return;
            _escapes = n;
            _liveAge = 0f;   // its run lasts 3 s: never placed again mid-run
        }

        // A boar's Squad (Squad.NotifyPlayer) freezes the player on CombatAware, switches to Combat within 1.5 m and back
        // to Hunting once the boar is gone. Nothing is said on the switches (deviation 93): the weapon draw and the combat
        // sound, and the bow's nock say them. The freeze itself is answered only when a move key hits it (Held).
        private void ControlSwitch()
        {
            ControlType c = PlayerManager.ControlType;
            if (c == _control) return;
            _control = c;
            if (c == ControlType.Combat)
            {
                PlayerAdapter.StopBowDraw(_bow);   // HuntingPlayerState.ExitState leaves the Draw creak playing
                PlayerAdapter.HoldSwordUntilReleased();
            }
            else if (c == ControlType.Hunting)
            {
                _latched = true;   // Space is also the flame sword's key
                PlayerAdapter.HoldBow(_bow);
            }
        }

        // One player arrow flies at a time (reload plus draw outlast its lifetime); judged once it stops.
        private void Arrows()
        {
            if (_arrow == null)
            {
                if (_shot >= Hunt.Arrows || (_arrow = PlayerAdapter.ArrowInFlight()) == null) return;
                _shot++;
                _from = Counters();
                return;
            }
            if (_arrow.inUse && _arrow.Owner == PlayerManager.Player) return;
            int[] d = Counters().Select((n, i) => n - _from[i]).ToArray();
            ArrowResult r = Hunt.Judge(d[0], d[1], d[2], d[3], d[4]);
            _arrow = null;
            Log.Info("hunt", "arrow " + _shot + ": " + r);
            Say.Drop(_arrowLine);   // a newer arrow's call replaces one not yet said
            Cue? c = Volley.CueOf(r);   // misses only (deviation 94)
            _arrowLine = c.HasValue ? new Utterance(Channel.Shepherd).Line(c.Value) : null;
            Say.Say(_arrowLine);
        }

        // Squad.NotifyPlayer's DisableMove swallows a move key silently: answer it as a volley's BowOnly does (deviation 94).
        private void Held()
        {
            bool move = InputManager.PlayerMove.ReadValue<Vector2>().sqrMagnitude > 0.25f;   // half a stick: no drift
            bool pressed = move && !_moveHeld;
            _moveHeld = move;
            if (!pressed || !PlayerManager.Player.DisableMove || PlayerManager.ControlType != ControlType.Hunting
                || _run.Clock - _heldAt < WaveRunner.NeedManaEvery) return;
            _heldAt = _run.Clock;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuEnd).Text(Phrases.HuntHeld));
        }

        private void HoldBowUntilReleased()
        {
            if (_stage == Stage.Intro) { PlayerAdapter.HoldBow(_bow); return; }   // CheckAttack ignores DisableMove
            if (!_latched) return;
            if (InputManager.PlayerRangedFire.ReadValue<float>() > 0f) PlayerAdapter.HoldBow(_bow);
            else _latched = false;
        }

        /// <summary>Patch 8 during the hunt: a blow that would kill ends the round instead (there is no death here).</summary>
        public bool OnDamaged(Player p, int damage)
        {
            if (damage <= 0 || p.Invincible || p.Dead || p.HitPoints - damage > 0) return true;
            End(Phrases.HuntHurt);
            return false;
        }

        private void End(string why)
        {
            if (_stage == Stage.Ending || _stage == Stage.Off) return;
            _stage = Stage.Ending;
            StopSpawners();
            PlayerAdapter.StopBowDraw(_bow);
            _bow = null;
            _latched = false;
            PlayerManager.Player.DisableMove = false;   // a Squad's charge freeze too
            if (PlayerManager.ControlType != ControlType.Cinema) PlayerManager.SwitchControlType(ControlType.Cinema);
            Say.Drop(_intro);
            Say.Say(new Utterance(Channel.Shepherd).Clip(Cue.HuntEnd).Text(Phrases.HuntEnd(why, _kills, _shot, _copper)));
            Log.Info("hunt", "over (" + why + "): " + _kills + " kills, " + _shot + " arrows, " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // Its prey are spawned unparented into Init, which no unload clears: Stop destroys every one it still tracks.
        // A boar's Squad would otherwise switch control back to Hunting (or to Combat) once its boar is gone.
        private void StopSpawners()
        {
            foreach (Reinforcements r in _spawners)
                if (r) r.Stop();
            foreach (Squad s in _squads)
            {
                if (!s) continue;
                s.StopAllCoroutines();
                s.enabled = false;
            }
        }

        /// <summary>Leaving the Hunt phase by any door (HuntDone, Quit, the fail-safe).</summary>
        public void Stop()
        {
            if (_stage == Stage.Off) return;
            _stage = Stage.Off;
            StopSpawners();
            _spawners.Clear();
            _squads.Clear();
            PlayerAdapter.StopBowDraw(_bow);
            _bow = null;
            _latched = false;
            PlayerManager.Player.DisableMove = false;
        }
    }
}
