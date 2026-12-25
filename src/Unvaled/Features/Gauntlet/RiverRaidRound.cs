using System;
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
    /// The River raid (MILESTONE-4 §1, Slice 5): a set piece in The Hunt's phase and forest, built as The Pursuit is. Combat
    /// control holds the player on the "ferry" (the river's ambience at their feet). One raft at a time rows in from a side
    /// (its rowing slides from 25 m to beside the ferry), its archers shoot the mod's own shots from where it is (the barrage's
    /// draw and release, under the one-thrown-weapon gate), it hits the ferry, and its pirates jump aboard into free melee
    /// slots and fight. It ends once every raft's pirates are down, on time, on F4 twice, or on a lethal blow.
    /// </summary>
    internal sealed class RiverRaidRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the raid

        private readonly RunController _run;
        private readonly List<BaseEnemy> _boarders = new List<BaseEnemy>();
        private readonly HashSet<BaseEnemy> _counted = new HashSet<BaseEnemy>();
        private Stage _stage;
        private int _tier, _rafts, _firstSide, _side, _aboard, _beat, _kills, _copper;
        private float _left, _stopLeft, _nextAt, _boardAt, _rowAt = -1f, _drawAt = -1f;   // _rowAt: run clock this raft began its row; -1: none rowing
        private Beat[] _row;
        private Template _archer;   // the shots' thrower and bow (BarrageRunner.Source); null: the rafts carry no archers
        private WeaponRangedStats _bow;
        private Vector3 _from;
        private CombatManager.eSlot _slot;
        private Utterance _callout, _hint, _intro;

        public RiverRaidRound(RunController run) { _run = run; }

        /// <summary>F1 and F2: the Pursuit's "42 seconds left, 3 kills."</summary>
        public string Status => Phrases.PursuitStatus(_left, _kills);

        private Announcer Say => _run.S.Announcer;

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _tier = _run.Run.At.Tier;   // the tier ahead: the shop already moved the address on
            _left = RiverRaid.Seconds(_tier);
            _rafts = _aboard = _kills = _copper = 0;
            _rowAt = _drawAt = -1f;
            _boarders.Clear();
            _counted.Clear();
            _callout = _hint = _intro = null;
            _run.Threats.Reset();
            PlayerManager.Player.DisableMove = true;   // until the intro ends; Combat then holds the player in place
            _firstSide = _run.Rng.Next(2) == 0 ? -1 : 1;
            _archer = BarrageRunner.Source(_run, BarrageKind.Arrows);
            _bow = _archer != null ? EnemyAdapter.RangedStats(_archer.Prefab) : null;
            if (_bow && !Barrage.Fair(_bow.Speed)) _bow = null;
            bool pirates = RiverRaid.FamilyOf(_run.S.Bestiary.Templates.Families) != null;
            _stage = Stage.Intro;
            Log.Info("raid", RiverRaid.Rafts(_tier) + " rafts" + (_tier >= RiverRaid.BothSidesTier ? " from both sides" : "") + ", "
                             + _left.ToString("0") + " s, pirates " + (pirates ? "captured" : "none") + ", archers "
                             + (_bow ? _bow.name + " as " + _archer.Key : "none"));
            if (!pirates) { End(Phrases.RaidNoPirates); return; }
            // The river under the ferry from the intro on; StopAll ends it with the raid.
            // Playtest: "no water". Vital, so a busy voice pool never drops it; the log says where the game's ears face.
            _run.S.Stage.Play(RiverRaid.Water(_left + 60f), vital: true);
            Log.Info("raid", "listener " + AudioAdapter.ListenerOffset());
            // MILESTONE-4 §3a: the Shepherd's callout of the pirates, and his recorded block-arrows hint once per run (game clips).
            Say.Say(_callout = new Utterance(Channel.Shepherd).Line(Bestiary.ById(RiverRaid.Family).Callout));
            if (_run.FirstRaidHint()) Say.Say(_hint = new Utterance(Channel.Shepherd).Clip(Cue.HintBlockArrows));
            Say.Say(_intro = Lines.Narrator().Text(_run.Intro(SetPiece.RiverRaid, () => Phrases.RaidIntro(_run.FirstPursuitKeys()))));
        }

        public void Tick(float dt, bool fresh)
        {
            if (_stage != Stage.Intro && _stage != Stage.On) return;
            _run.S.Stage.Tick(dt);
            bool ready = !fresh && _run.ReadyTapped();
            if (_stage == Stage.Intro)
            {
                // As The Pursuit's intro: F4, R3, Enter or A skip it, never Space (deviation 80).
                bool skip = ready || (!fresh && _run.SkipConfirmed());
                if (skip)
                {
                    Say.Drop(_callout);
                    Say.Drop(_hint);
                    Say.Drop(_intro);
                }
                if (skip || !Say.Busy) Begin();
                return;
            }
            _left -= dt;
            _stopLeft -= dt;
            if (ready && StopConfirmed()) return;
            _run.Threats.Watch();
            _run.S.Spawner.Sweep(_run.Clock);
            Kills();
            Probe(dt);
            Raft();
            Shoot();
            if (_left <= 0f) End(Phrases.HuntTimeUp);
            else if (_rafts >= RiverRaid.Rafts(_tier) && _rowAt < 0f && Alive() == 0) End(Phrases.RaidAllDown);
        }

        private void Begin()
        {
            _stage = Stage.On;
            PlayerManager.Player.DisableMove = false;
            PlayerManager.SwitchControlType(ControlType.Combat);   // the game's draw and combat sound: the raid is on
            PlayerAdapter.HoldSwordUntilReleased();
            _stopLeft = 0f;
            _nextAt = _run.Clock + RiverRaid.RaftGap;
            Log.Info("raid", "on; slots " + string.Join(", ", WaveRunner.MeleeSlots.Select(SlotLine)));
        }

        private int Alive() => _boarders.Count(e => e && !e.Dead);

        // Diagnostics: where a melee slot is from the player, height included (the forest is not flat).
        private static string SlotLine(CombatManager.eSlot s)
        {
            Transform t = CombatManager.MeleeSlot(s), p = PlayerManager.Player.transform;
            if (!t) return s + " missing";
            float bearing, distance;
            WaveRunner.SlotAt(s, out bearing, out distance);
            return s + " " + bearing.ToString("0") + " deg " + distance.ToString("0.0") + " m dy " + (t.position.y - p.position.y).ToString("0.00");
        }

        // Playtest: boarded pirates never landed a blow. Once a second, what each one is doing and what the game's gates see.
        private float _probe;
        private void Probe(float dt)
        {
            if (!_run.S.Config.VerboseLog.Value || (_probe -= dt) > 0f || Alive() == 0) return;
            _probe = 1f;
            Log.Info("raid", "gates: since last attack " + CombatManager.TimeSinceLastAttack.ToString("0.0") + " s, attackers "
                             + CombatManager.CheckForAttackers() + ", taunters " + CombatManager.CheckForTaunters() + ", chargers "
                             + CombatManager.CheckForChargers() + "; " + string.Join("; ", _boarders.Where(e => e && !e.Dead).Select(e => EnemyAdapter.Describe(e) + (EnemyAdapter.Swinging(e) ? " [" + EnemyAdapter.Blade(e) + "]" : ""))));
        }

        // The next raft starts its row once the last one's pirates are all down, with no one threatening and time for the row.
        // Rowing, its approach and hit play by the row's clock; after the hit its pirates board one by one.
        private void Raft()
        {
            if (_rowAt >= 0f)
            {
                float t = _run.Clock - _rowAt;
                while (_beat < _row.Length && t >= _row[_beat].StartAt) _run.S.Stage.Play(_row[_beat++], vital: true);   // its only cues
                if (t >= RiverRaid.RowSeconds) Board();
                return;
            }
            if (_rafts >= RiverRaid.Rafts(_tier) || _run.Clock < _nextAt || Alive() > 0 || _left < RiverRaid.RowSeconds || !Quiet()) return;
            _side = RiverRaid.Side(_rafts, _firstSide, _tier);
            _row = RiverRaid.RowIn(_side);
            _beat = _aboard = 0;
            _rowAt = _run.Clock;
            _boardAt = _rowAt + RiverRaid.RowSeconds + RiverRaid.BoardDelay;
            _rafts++;
            Log.Info("raid", "raft " + _rafts + " rows in from the " + (_side < 0 ? "left" : "right"));
        }

        // A pirate jumps aboard into a free melee slot (its jump there is its only cue), one each BoardGap.
        private void Board()
        {
            if (_run.Clock < _boardAt) return;
            List<CombatManager.eSlot> open = WaveRunner.MeleeSlots.Where(CombatManager.CheckMeleeSlotOpen).ToList();
            if (open.Count == 0) return;
            List<Template> all = _run.S.Bestiary.Templates.ForFamily(RiverRaid.Family).ToList();
            if (all.Count == 0) { End(Phrases.RaidNoPirates); return; }
            _slot = _run.Rng.Pick(open);
            float bearing, distance;
            Spot(out bearing, out distance);
            _run.S.Stage.Play(RiverRaid.Board(bearing, distance), vital: true);
            Template t = _run.Rng.Pick(all);
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = RiverRaid.Family, HpMul = 1f };
            BaseEnemy e = _run.S.Spawner.Spawn(t, order, bearing, distance, false);
            EnemyAdapter.StopThrowing(e);   // aboard it fights; the raft's archers were the mod's shots
            // Playtest: "no talk". The pirate's own taunt from where it lands, the game's voice (vital: it says who boarded).
            _run.S.Stage.Play(new Beat { Source = BeatSource.Champion, MaxSeconds = 3f }, e, vital: true);
            _boarders.Add(e);
            _boardAt = _run.Clock + RiverRaid.BoardGap;
            Log.Info("raid", "pirate " + (++_aboard) + " of raft " + _rafts + ": " + t.Key + " boards in slot " + _slot + ", "
                             + bearing.ToString("0") + " deg, " + distance.ToString("0.0") + " m; listener " + AudioAdapter.ListenerOffset());
            if (_aboard < RiverRaid.PerRaft) return;
            _rowAt = -1f;
            _nextAt = _run.Clock + RiverRaid.RaftGap;
        }

        // The slot's spot from the player's facing (WaveRunner.SlotAt); an arena without slots gets it ahead, as a riser.
        private void Spot(out float bearing, out float distance)
        {
            // Playtest: put right in the slot (1.2 m) it sounded off and never attacked, its approach skipped. It comes in
            // on the slot's bearing from WaveRunner.ApproachFrom and the game's own AI walks it into the slot, as in a wave.
            if (WaveRunner.SlotAt(_slot, out bearing, out distance)) { distance = Math.Max(distance, WaveRunner.ApproachFrom); return; }
            Log.WarnOnce("raid-slot", "raid", "no melee slot " + _slot + ": the pirate boards ahead");
            bearing = 0f;
            distance = WaveRunner.ChampionDistance;
        }

        // The raft's archers: a shot drawn where the raft is, while it rows and is far enough out for the full warning, never
        // under speech; released a wind-up later from where it was drawn. Threats holds every other attack meanwhile.
        private void Shoot()
        {
            if (!_bow) return;
            if (_drawAt >= 0f)
            {
                if (Time.time - _drawAt < Barrage.WindUp) return;
                _drawAt = -1f;
                _run.Threats.ReleaseOwn(_archer.Prefab, _bow, _from, "raft arrow", Barrage.WindUp);
                return;
            }
            if (_rowAt < 0f || Say.Busy) return;
            float t = _run.Clock - _rowAt, bearing, distance;
            if (t < RiverRaid.FirstShot || t >= RiverRaid.RowSeconds) return;
            RiverRaid.At(_side, t, out bearing, out distance);
            if (distance < Fairness.MinReleaseDistance(_bow.Speed, Barrage.WindUp) || !_run.Threats.MayDrawOwn(bearing)) return;
            _from = BarrageRunner.Draw(_run, Cue.ArrowDraw, bearing, distance);
            _drawAt = Time.time;
        }

        // Nobody winding up, swinging, charging or dying: as The Pursuit, so no raft covers a telegraph.
        private bool Quiet() => !CombatManager.CheckForAttackers() && !_boarders.Any(e => e && (e.Dead || EnemyAdapter.IsThreatening(e)));

        private void Kills()
        {
            foreach (BaseEnemy e in _boarders)
            {
                if (!e || !e.Dead || !_counted.Add(e)) continue;
                _kills++;
                _copper += _run.HuntKill();
                _nextAt = Math.Max(_nextAt, _run.Clock + RiverRaid.RaftGap);
            }
            _boarders.RemoveAll(e => !e);
        }

        // As The Hunt: R3 is also the attack stick's click, so the first tap only asks.
        private bool StopConfirmed()
        {
            if (_stopLeft > 0f) { End(Phrases.HuntStopped); return true; }
            _stopLeft = StopWindow;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.RaidStopAsk));
            return false;
        }

        /// <summary>Patch 8 in the raid: a blow (or arrow) that would kill ends it instead (there is no death here).</summary>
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
            if (PlayerManager.ControlType != ControlType.Cinema)
            {
                PlayerAdapter.ClearFireWallQueue();
                PlayerManager.SwitchControlType(ControlType.Cinema);
            }
            Say.Drop(_callout);
            Say.Drop(_hint);
            Say.Drop(_intro);
            Say.Say(Lines.Narrator().Text(Phrases.PursuitEnd(why, _kills, _copper)));
            Log.Info("raid", "over (" + why + "): " + _kills + " kills, " + _rafts + " rafts, " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // No pirate, raft, shot or river sound outlives the raid; its clones live under the forest's arena root.
        private void Clear()
        {
            if (_drawAt >= 0f) _run.Threats.CancelOwn();
            _run.S.Stage.StopAll();
            _run.S.Spawner.DespawnLive();
            _run.Threats.Reset();
            _boarders.Clear();
            _rowAt = _drawAt = -1f;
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
