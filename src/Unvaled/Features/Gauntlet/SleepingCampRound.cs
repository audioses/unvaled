using System.Collections;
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
    /// The Sleeping camp (MILESTONE-4 §1, Slice 7): a set piece in The Hunt's phase and forest. 89's camp raiders sleep on
    /// bearings 45 degrees apart around the player, in the game's own stealth squad (EnemyAdapter.MakeSquad): their camp
    /// idle voices place them, and the game wakes them (a hit, a close arrow, the player too near), has one search, then
    /// rushes them in. Hunting control held in place with the volley's turns; Shift lets the player creep while the camp
    /// sleeps. The sword comes out when the squad reaches the player (Squad.NotifyPlayer) or one stands in a melee slot or
    /// threatens. It ends when every raider is down, on time, on F4 twice, or on a lethal blow.
    /// </summary>
    internal sealed class SleepingCampRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the round

        private readonly RunController _run;
        private readonly List<BaseEnemy> _sleepers = new List<BaseEnemy>();
        private readonly HashSet<BaseEnemy> _counted = new HashSet<BaseEnemy>();
        private Stage _stage;
        private int _tier, _kills, _copper;
        private float _left, _stopLeft;
        private bool _latched, _awake;
        private Squad _squad;
        private HuntingPlayerState _bow;
        private ControlType _control;
        private Utterance _intro;

        public SleepingCampRound(RunController run) { _run = run; }

        /// <summary>The camp is on: in Hunting control held in place, TurnInVolley gives the snap turns.</summary>
        public bool On => _stage == Stage.On;

        /// <summary>F1 and F2: the Pursuit's "42 seconds left, 0 kills."</summary>
        public string Status => Phrases.PursuitStatus(_left, _kills);

        private Announcer Say => _run.S.Announcer;

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _tier = _run.Run.At.Tier;   // the tier ahead: the shop already moved the address on
            _left = SleepingCamp.Seconds(_tier);
            _kills = _copper = 0;
            _awake = false;
            _sleepers.Clear();
            _counted.Clear();
            _intro = null;
            _run.Threats.Reset();
            Player p = PlayerManager.Player;
            p.DisableMove = true;
            bool raiders = _run.S.Bestiary.Templates.ForFamily(SleepingCamp.Family).Count > 0;
            _stage = Stage.Intro;
            Log.Info("camp", "raiders " + (raiders ? "captured" : "none") + ", " + SleepingCamp.Sleepers(_tier) + " sleepers, " + _left.ToString("0") + " s");
            if (!raiders) { End(Phrases.CampNoRaiders); return; }
            if (!p.WeaponRangedStats) { End(Phrases.HuntNoBow); return; }   // Hunting control without a bow NREs on the first draw
            Say.Say(_intro = Lines.Narrator().Text(_run.Intro(SetPiece.SleepingCamp, () => Phrases.CampIntro(_run.FirstBowPieceKeys()))));
        }

        public void Tick(float dt, bool fresh)
        {
            HoldBowUntilReleased();
            if (_stage != Stage.Intro && _stage != Stage.On) return;
            _run.S.Stage.Tick(dt);
            bool ready = !fresh && _run.ReadyTapped();
            if (_stage == Stage.Intro)
            {
                // As The Pursuit's intro: F4, R3, Enter or A skip it, never Space (deviation 80).
                bool skip = ready || (!fresh && _run.SkipConfirmed());
                if (skip) Say.Drop(_intro);
                if (skip || !Say.Busy) Begin();
                return;
            }
            _left -= dt;
            _stopLeft -= dt;
            if (ready && StopConfirmed()) return;
            _run.Threats.Watch();
            _run.S.Spawner.Sweep(_run.Clock);
            Kills();
            Creep();
            Sword();
            if (_sleepers.All(e => !e || e.Dead)) End(Phrases.CampWon);   // a raider that fled is gone too
            else if (_left <= 0f) End(Phrases.HuntTimeUp);
        }

        // The bow comes up; the sleepers lie on different bearings 45 degrees apart, just outside where each would hear the
        // player (as The Hunt's prey) and inside the bow's reach.
        private void Begin()
        {
            _stage = Stage.On;
            _stopLeft = 0f;
            Player p = PlayerManager.Player;
            BowStance.Begin();   // the game's own Hunting turn; the facing comes back with the sword
            PlayerManager.SwitchControlType(ControlType.Hunting);   // the game's nock: bow ready
            _control = ControlType.Hunting;
            _bow = p.CurrentState as HuntingPlayerState;
            _latched = true;   // a draw key held through the intro draws only once let go
            PlayerAdapter.HoldBow(_bow);
            WeaponRangedStatsPlayer bow = p.WeaponRangedStats;
            IReadOnlyList<Template> all = _run.S.Bestiary.Templates.ForFamily(SleepingCamp.Family);
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = SleepingCamp.Family, HpMul = 1f };
            foreach (float bearing in SleepingCamp.Bearings(SleepingCamp.Sleepers(_tier), _run.Rng))
            {
                Template t = _run.Rng.Pick(all);
                float distance = Hunt.PreyDistance(t.Prefab.AwareNearRadius, p.Noise, bow ? bow.Speed * bow.Lifetime : 0f, _run.Rng);
                _sleepers.Add(_run.S.Spawner.Spawn(t, order, bearing, distance, false));
                Log.Info("camp", "sleeper " + _sleepers.Count + ": " + t.Key + " at " + bearing.ToString("0") + " deg " + Phrases.Direction(bearing)
                                 + ", " + distance.ToString("0.0") + " m (hears within " + t.Prefab.AwareNearRadius.ToString("0.0") + " m + noise "
                                 + p.Noise.ToString("0.0") + ")");
            }
            _squad = EnemyAdapter.MakeSquad(_sleepers);
            Log.Info("camp", "on: " + _sleepers.Count + " sleepers in one squad");
        }

        private void Kills()
        {
            foreach (BaseEnemy e in _sleepers)
            {
                if (!e || !e.Dead || !_counted.Add(e)) continue;
                _kills++;
                _copper += _run.HuntKill();
            }
        }

        // While the camp sleeps, Shift lets the player walk (the game's sneak, which the sleepers do not hear from afar);
        // otherwise they are held in place and turn 45 degrees at a time. Once it wakes, the squad holds the player itself.
        private void Creep()
        {
            if (_awake) { BowStance.Tick(); return; }
            if (_squad && !_squad.IsUnaware)
            {
                _awake = true;   // no creeping on: held, turning, as the squad itself holds the player
                Log.Info("camp", "the camp wakes: " + _sleepers.Count(e => e && !e.Dead) + " raiders up");
                return;
            }
            BowStance.Tick(mayWalk: InputManager.PlayerForceSneak.ReadValue<float>() > 0f);   // Shift creeps, else a step is undone
        }

        // The squad's own switch waits for a raider within 1.5 m (Squad.NotifyPlayer); a melee slot may stand farther, so the
        // sword also comes out once a raider holds a slot or threatens. Either way the game's draw and combat sound say it.
        private void Sword()
        {
            if (_awake && PlayerManager.ControlType == ControlType.Hunting
                && _sleepers.Any(e => e && !e.Dead && ((e.MeleeSlot != CombatManager.eSlot.None && !e.GetMoving()) || EnemyAdapter.IsThreatening(e))))
                PlayerManager.SwitchControlType(ControlType.Combat);
            ControlType c = PlayerManager.ControlType;
            if (c == _control) return;
            _control = c;
            if (c != ControlType.Combat) return;
            BowStance.End();
            PlayerAdapter.StopBowDraw(_bow);   // HuntingPlayerState.ExitState leaves the Draw creak playing
            _bow = null;
            _latched = false;
            PlayerAdapter.HoldSwordUntilReleased();
        }

        private void HoldBowUntilReleased()
        {
            if (!_latched) return;
            if (InputManager.PlayerRangedFire.ReadValue<float>() > 0f) PlayerAdapter.HoldBow(_bow);
            else _latched = false;
        }

        // As The Hunt: R3 is also the aiming stick's click, so the first tap only asks.
        private bool StopConfirmed()
        {
            if (_stopLeft > 0f) { End(Phrases.HuntStopped); return true; }
            _stopLeft = StopWindow;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.CampStopAsk));
            return false;
        }

        /// <summary>Patch 8 in the camp: a blow that would kill ends it instead (there is no death here).</summary>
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
            PlayerAdapter.ClearFireWallQueue();
            // The squad's own switch to Combat may come on top of the mod's, and the game counts each: leave every one.
            for (int i = 0; i < 3 && PlayerManager.ControlType != ControlType.Cinema; i++) PlayerManager.SwitchControlType(ControlType.Cinema);
            Say.Drop(_intro);
            Say.Say(Lines.Narrator().Text(Phrases.PursuitEnd(why, _kills, _copper)));
            Log.Info("camp", "over (" + why + "): " + _kills + " kills of " + _sleepers.Count + ", camp " + (_awake ? "woke" : "slept") + ", " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // The squad goes first: its coroutines would free the player and switch control once its raiders are gone.
        private void Clear()
        {
            if (_squad)
            {
                _squad.StopAllCoroutines();
                Object.Destroy(_squad.gameObject);
            }
            _squad = null;
            _run.S.Stage.StopAll();
            _run.S.Spawner.DespawnLive();
            _run.Threats.Reset();
            PlayerAdapter.StopBowDraw(_bow);
            _bow = null;
            _latched = false;
            BowStance.End();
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
