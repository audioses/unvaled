using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// The Pursuit (MILESTONE-4 §1, Slice 4): a set piece in the hunting forest, in The Hunt's phase. Combat control holds the
    /// player in place on a treadmill of persistent running and bush sounds; one chaser at a time spawns 8 to 10 m behind on
    /// a free melee slot's side and the game runs it into that slot (deviation 118), its own steps and breathing moving
    /// past. The game's charge and throw gates (Threats) hold as in a wave. It ends on time, once every chaser is down, on
    /// F4 twice, or on a lethal blow.
    /// </summary>
    internal sealed class PursuitRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the chase

        private readonly RunController _run;
        private readonly List<BaseEnemy> _chasers = new List<BaseEnemy>();
        private readonly HashSet<BaseEnemy> _counted = new HashSet<BaseEnemy>();
        private Stage _stage;
        private string _family, _step;
        private int _tier, _spawned, _kills, _copper;
        private float _left, _stopLeft, _nextAt, _stepAt, _bushAt;
        private CombatManager.eSlot _slot;
        private BaseEnemy _runner;   // the chaser running in, until it reaches its slot or falls
        private bool _sent;          // its move order is given
        private Utterance _callout, _intro;

        public PursuitRound(RunController run) { _run = run; }

        /// <summary>F1 and F2.</summary>
        public string Status => Phrases.PursuitStatus(_left, _kills);

        private Announcer Say => _run.S.Announcer;

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _tier = _run.Run.At.Tier;   // the tier ahead: the shop already moved the address on
            _left = Pursuit.Seconds(_tier);
            _spawned = _kills = _copper = 0;
            _chasers.Clear();
            _counted.Clear();
            _runner = null;
            _callout = _intro = null;
            _run.Threats.Reset();
            Player p = PlayerManager.Player;
            p.DisableMove = true;   // until the intro ends; Combat then holds the player in place
            Armour a = p.ArmourSet;
            _step = a && a.RunBase ? a.RunBase.name : Pursuit.StepFallback;
            _family = Pursuit.Family(_run.S.Bestiary.Templates.Families);
            _stage = Stage.Intro;
            Log.Info("pursuit", "chasers " + (_family ?? "none") + ", " + _left.ToString("0") + " s, up to " + Pursuit.Chasers(_tier)
                                + ", " + Pursuit.MaxAlive(_tier) + " at once; step " + _step);
            if (_family == null) { End(Phrases.PursuitNoWolves); return; }
            // MILESTONE-4 §3a: no recorded hint fits a chase, so the Shepherd's own callout for the chasers stands in, once.
            Say.Say(_callout = new Utterance(Channel.Shepherd).Line(Bestiary.ById(_family).Callout));
            Say.Say(_intro = Lines.Narrator().Text(_run.Intro(SetPiece.Pursuit, () => Phrases.PursuitIntro(_run.FirstPursuitKeys()))));
        }

        public void Tick(float dt, bool fresh)
        {
            if (_stage != Stage.Intro && _stage != Stage.On) return;
            bool ready = !fresh && _run.ReadyTapped();
            if (_stage == Stage.Intro)
            {
                // As The Hunt's intro: F4, R3, Enter or A skip it, never Space (deviation 80).
                bool skip = ready || (!fresh && _run.SkipConfirmed());
                if (skip)
                {
                    Say.Drop(_callout);
                    Say.Drop(_intro);
                }
                if (skip || !Say.Busy) Begin();
                return;
            }
            _left -= dt;
            _stopLeft -= dt;
            if (ready && StopConfirmed()) return;
            _run.S.Stage.Tick(dt);
            _run.Threats.Watch();
            _run.S.Spawner.Sweep(_run.Clock);
            Kills();
            Treadmill();
            Chase();
            if (_left <= 0f) End(Phrases.HuntTimeUp);
            else if (_kills >= Pursuit.Chasers(_tier)) End(Phrases.PursuitAllDown);
        }

        private void Begin()
        {
            _stage = Stage.On;
            PlayerManager.Player.DisableMove = false;
            PlayerManager.SwitchControlType(ControlType.Combat);   // the game's draw and combat sound: the chase is on
            PlayerAdapter.HoldSwordUntilReleased();
            _stopLeft = 0f;
            _nextAt = _run.Clock + Pursuit.Gap;
            _stepAt = _run.Clock;
            _bushAt = _run.Clock + Pursuit.BushMin;
            Log.Info("pursuit", "on");
        }

        // One run-in at a time, started only into a free slot, with no one threatening, under the tier's cap. The next waits
        // Pursuit.Gap after the last reached its slot or fell.
        private void Chase()
        {
            if (_runner)
            {
                if (!_sent)
                {
                    if (_run.S.Spawner.Started(_runner)) RunIn();
                }
                else if (_runner.Dead || !_runner.GetMoving())
                {
                    Log.Info("pursuit", "chaser " + _spawned + (_runner.Dead ? " fell running in" : " reached slot " + _runner.MeleeSlot));
                    _runner = null;
                    _nextAt = _run.Clock + Pursuit.Gap;
                }
                return;
            }
            int alive = _chasers.Count(e => e && !e.Dead);
            if (_run.Clock < _nextAt || alive >= Pursuit.MaxAlive(_tier) || _spawned >= Pursuit.Chasers(_tier) || _left < Pursuit.RunIn || !Quiet()) return;
            List<CombatManager.eSlot> open = WaveRunner.MeleeSlots.Where(CombatManager.CheckMeleeSlotOpen).ToList();
            if (open.Count == 0) return;
            _slot = _run.Rng.Pick(open);
            Spawn();
        }

        // The real chaser, behind on its slot's side, in Combat behaviour: its own breathing sounds from the start.
        private void Spawn()
        {
            List<Template> all = _run.S.Bestiary.Templates.ForFamily(_family).ToList();
            if (all.Count == 0) { End(Phrases.PursuitNoWolves); return; }
            Template t = _run.Rng.Pick(all);
            float slotBearing, slotDistance;
            if (!WaveRunner.SlotAt(_slot, out slotBearing, out slotDistance))
            {
                Log.WarnOnce("pursuit-slot", "pursuit", "no melee slot " + _slot + ": the chaser runs in from behind right");
                slotBearing = 0f;
            }
            float bearing = Pursuit.From(slotBearing);
            float distance = Pursuit.BehindMin + (Pursuit.BehindMax - Pursuit.BehindMin) * _run.Rng.NextFloat();
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = _family, HpMul = 1f };
            _runner = _run.S.Spawner.Spawn(t, order, bearing, distance, false);
            _sent = false;
            _chasers.Add(_runner);
            _spawned++;
            Log.Info("pursuit", "chaser " + _spawned + ": " + t.Key + " spawns at " + bearing.ToString("0") + " deg, " + distance.ToString("0.0")
                                + " m, for slot " + _slot + " at " + slotBearing.ToString("0") + " deg");
        }

        // The story chase's own order (EventMoveEnemy: ActionMoveToPos to a slot), given once its CharacterStart has
        // run, so the game moves it with its own running steps and breathing. Walk if it has no running step.
        private void RunIn()
        {
            _sent = true;
            Armour a = _runner.ArmourSet;
            Character.eMoveType move = a && a.RunBase ? Character.eMoveType.Run : Character.eMoveType.Walk;
            bool free = CombatManager.CheckMeleeSlotOpen(_slot) || _runner.MeleeSlot == _slot;   // its first Idle may have claimed it
            _runner.ActionMoveToPos(_slot, move);
            Log.Info("pursuit", "chaser " + _spawned + " " + move.ToString().ToLowerInvariant() + "s to slot " + _slot + " (" + (free ? "free" : "taken") + ")");
        }

        // Nobody winding up, swinging, charging or dying: as WaveRunner.Quiet, so no run-in or bush covers a telegraph.
        private bool Quiet() => !CombatManager.CheckForAttackers() && !_chasers.Any(e => e && (e.Dead || EnemyAdapter.IsThreatening(e)));

        private void Kills()
        {
            foreach (BaseEnemy e in _chasers)
            {
                if (!e || !e.Dead || !_counted.Add(e)) continue;
                _kills++;
                _copper += _run.HuntKill();
                _nextAt = Math.Max(_nextAt, _run.Clock + Pursuit.Gap);
            }
            _chasers.RemoveAll(e => !e);
        }

        // The run's own steps at the player, always; a bush past one side only while no one threatens. Both are decoration:
        // they wait while the sound pool is short, so they never take a voice a telegraph needs.
        private void Treadmill()
        {
            bool step = _run.Clock >= _stepAt, bush = _run.Clock >= _bushAt && Quiet();
            if (!step && !bush) return;
            if (step) _stepAt = _run.Clock + Pursuit.StepEvery;
            if (bush) _bushAt = _run.Clock + Pursuit.BushMin + (Pursuit.BushMax - Pursuit.BushMin) * _run.Rng.NextFloat();
            if (AudioAdapter.FreeWrappers() < _run.S.Config.MinFreeWrappers.Value) return;   // a skipped step, not a held one
            if (step)
            {
                _run.S.Stage.Play(Pursuit.Step(_step));
                _run.S.Stage.Play(Pursuit.Step(Pursuit.GroundEvent));
            }
            if (bush) _run.S.Stage.Play(Pursuit.Bush(_run.Rng.Next(2) == 0 ? -1 : 1));
        }

        // As The Hunt: R3 is also the attack stick's click, so the first tap only asks.
        private bool StopConfirmed()
        {
            if (_stopLeft > 0f) { End(Phrases.HuntStopped); return true; }
            _stopLeft = StopWindow;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.PursuitStopAsk));
            return false;
        }

        /// <summary>Patch 8 in the chase: a blow that would kill ends it instead (there is no death here).</summary>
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
            Clear();
            // The sheath and combat end say "safe"; Hunting or Locomotion left by an early end goes to Cinema too.
            if (PlayerManager.ControlType != ControlType.Cinema)
            {
                PlayerAdapter.ClearFireWallQueue();
                PlayerManager.SwitchControlType(ControlType.Cinema);
            }
            Say.Drop(_callout);
            Say.Drop(_intro);
            Say.Say(Lines.Narrator().Text(Phrases.PursuitEnd(why, _kills, _copper)));
            Log.Info("pursuit", "over (" + why + "): " + _kills + " kills of " + _spawned + " chasers, " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // No chaser, run-in or treadmill sound outlives the chase; its clones live under the forest's arena root.
        private void Clear()
        {
            _run.S.Stage.StopAll();
            _run.S.Spawner.DespawnLive();
            _run.Threats.Reset();
            _chasers.Clear();
            _runner = null;
            PlayerManager.Player.DisableMove = false;
        }

        /// <summary>Leaving the Hunt phase by any door (HuntDone, Quit, the fail-safe).</summary>
        public void Stop()
        {
            if (_stage == Stage.Off) return;
            _stage = Stage.Off;
            Clear();
        }
    }
}
