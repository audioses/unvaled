using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// The Burning Bakery (MILESTONE-4 §1, Slice 6): a set piece in The Hunt's phase and forest, built as the River raid is.
    /// Combat control holds the player in place; the Baker walks in from ahead and fights in melee, while Fin casts from the
    /// left and the right in turn: the mod's own shots (the barrage's draw and release, under the one-thrown-weapon gate).
    /// It ends when the Baker falls, on time, on F4 twice, or on a lethal blow.
    /// </summary>
    internal sealed class BakeryRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the round

        private readonly RunController _run;
        private Stage _stage;
        private bool _bank;   // scene 78's bank borrowed for Fin's scream
        private int _tier, _firstSide, _casts, _kills, _copper;
        private float _left, _stopLeft, _castAt, _drawAt = -1f;
        private BaseEnemy _baker;
        private Template _fin;   // the shots' thrower and fireball (BarrageRunner.Source); null: Fin never casts
        private WeaponRangedStats _fire;
        private Vector3 _from;
        private readonly List<Utterance> _lines = new List<Utterance>();

        public BakeryRound(RunController run) { _run = run; }

        /// <summary>F1 and F2: the Pursuit's "42 seconds left, 0 kills."</summary>
        public string Status => Phrases.PursuitStatus(_left, _kills);

        private Announcer Say => _run.S.Announcer;

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _tier = _run.Run.At.Tier;   // the tier ahead: the shop already moved the address on
            _left = Bakery.Seconds(_tier);
            _casts = _kills = _copper = 0;
            _drawAt = -1f;
            _baker = null;
            _lines.Clear();
            _run.Threats.Reset();
            PlayerManager.Player.DisableMove = true;   // until the intro ends; Combat then holds the player in place
            _firstSide = _run.Rng.Next(2) == 0 ? -1 : 1;
            _fin = BarrageRunner.Source(_run, BarrageKind.Fire);
            _fire = _fin != null ? EnemyAdapter.RangedStats(_fin.Prefab) : null;
            if (_fire && !Barrage.Fair(_fire.Speed)) _fire = null;
            if (_fire && !_bank)
            {
                AudioAdapter.BorrowBank(Bakery.FinBank);   // Fin's scream; loaded well before his first cast
                _bank = true;
            }
            bool baker = Bakery.FamilyOf(_run.S.Bestiary.Templates.Families) != null;
            _stage = Stage.Intro;
            Log.Info("bakery", "baker " + (baker ? "captured" : "none") + ", hp x" + Bakery.HpMul(_tier).ToString("0.00") + ", "
                               + _left.ToString("0") + " s, Fin " + (_fire ? _fire.name + " as " + _fin.Key + " every " + Bakery.CastGap(_tier).ToString("0") + " s" : "none"));
            if (!baker) { End(Phrases.BakeryNoBaker); return; }
            // MILESTONE-4 §3a: the Shepherd's own recorded Fin and fire hints, once per run (game clips, no mod speech).
            if (_run.FirstBakeryHint())
            {
                Say.Say(Remember(new Utterance(Channel.Shepherd).Clip(Cue.HintFin)));
                Say.Say(Remember(new Utterance(Channel.Shepherd).Clip(Cue.HintAvoidFire)));
            }
            Say.Say(Remember(Lines.Narrator().Text(_run.Intro(SetPiece.Bakery, () => Phrases.BakeryIntro(_run.FirstPursuitKeys())))));
        }

        private Utterance Remember(Utterance u)
        {
            _lines.Add(u);
            return u;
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
                if (skip) DropLines();
                if (skip || !Say.Busy) Begin();
                return;
            }
            _left -= dt;
            _stopLeft -= dt;
            if (ready && StopConfirmed()) return;
            _run.Threats.Watch();
            _run.S.Spawner.Sweep(_run.Clock);
            Cast();
            if (_baker && _baker.Dead)
            {
                _kills = 1;
                _copper += _run.HuntKill();
                End(Phrases.BakeryWon);
            }
            else if (!_baker) End(Phrases.BakeryNoBaker);   // gone without a death: nothing left to fight
            else if (_left <= 0f) End(Phrases.HuntTimeUp);
        }

        // The Baker walks in from ahead, at the champion's spot, with his own steps and voice.
        private void Begin()
        {
            _stage = Stage.On;
            PlayerManager.Player.DisableMove = false;
            PlayerManager.SwitchControlType(ControlType.Combat);   // the game's draw and combat sound: the fight is on
            PlayerAdapter.HoldSwordUntilReleased();
            _stopLeft = 0f;
            _castAt = _run.Clock + Bakery.FirstCast;
            IReadOnlyList<Template> all = _run.S.Bestiary.Templates.ForFamily(Bakery.Family);
            if (all.Count == 0) { End(Phrases.BakeryNoBaker); return; }
            Template t = _run.Rng.Pick(all);
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = Bakery.Family, HpMul = Bakery.HpMul(_tier) };
            _baker = _run.S.Spawner.Spawn(t, order, 0f, WaveRunner.ChampionDistance, false);
            Log.Info("bakery", "on: " + t.Key + ", hp " + Mathf.RoundToInt(t.Authored.Hp * order.HpMul) + ", " + WaveRunner.ChampionDistance.ToString("0") + " m ahead");
        }

        // Fin: a cast heard on one flank, released a wind-up later from there, then the other flank; never under speech, and
        // only when the one-thrown-weapon gate allows (Threats holds every other attack while it is drawn).
        private void Cast()
        {
            if (!_fire) return;
            if (_drawAt >= 0f)
            {
                if (Time.time - _drawAt < Barrage.WindUp) return;
                _drawAt = -1f;
                _run.Threats.ReleaseOwn(_fin.Prefab, _fire, _from, "Fin's fireball", Barrage.WindUp);
                _castAt = _run.Clock + Bakery.CastGap(_tier);
                return;
            }
            if (_run.Clock < _castAt || Say.Busy || !_baker || _baker.Dead || !_run.Threats.MayDrawOwn(Bakery.Flank(_casts, _firstSide))) return;
            float flank = Bakery.Flank(_casts++, _firstSide);
            _from = BarrageRunner.Draw(_run, Cue.FireCast, flank, Barrage.FireDistance);
            // The cast is the warning; his scream comes with it, from the same place, as in the story.
            _run.S.Stage.Play(new Beat { Event = Bakery.FinScream, Source = BeatSource.Point, Bearing = flank, Distance = Barrage.FireDistance, MaxSeconds = 3f });
            _drawAt = Time.time;
        }

        // As The Hunt: R3 is also the attack stick's click, so the first tap only asks.
        private bool StopConfirmed()
        {
            if (_stopLeft > 0f) { End(Phrases.HuntStopped); return true; }
            _stopLeft = StopWindow;
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.BakeryStopAsk));
            return false;
        }

        /// <summary>Patch 8 in the bakery: a blow (or fireball) that would kill ends it instead (there is no death here).</summary>
        public bool OnDamaged(Player p, int damage)
        {
            if (damage <= 0 || p.Invincible || p.Dead || p.HitPoints - damage > 0) return true;
            End(Phrases.HuntHurt);
            return false;
        }

        private void DropLines()
        {
            foreach (Utterance u in _lines) Say.Drop(u);
            _lines.Clear();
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
            DropLines();
            Say.Say(Lines.Narrator().Text(Phrases.PursuitEnd(why, _kills, _copper)));
            Log.Info("bakery", "over (" + why + "): " + _casts + " casts, " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // No Baker, cast or fireball outlives the round; his clone lives under the forest's arena root.
        private void Clear()
        {
            if (_drawAt >= 0f) _run.Threats.CancelOwn();
            _run.S.Stage.StopAll();
            _run.S.Spawner.DespawnLive();
            _run.Threats.Reset();
            _baker = null;
            _drawAt = -1f;
            PlayerManager.Player.DisableMove = false;
        }

        /// <summary>Leaving the Hunt phase by any door (HuntDone, Quit, the fail-safe).</summary>
        public void Stop()
        {
            if (_stage == Stage.Off) return;
            _stage = Stage.Off;
            Clear();
            if (_bank) AudioAdapter.ReturnBank(Bakery.FinBank);
            _bank = false;
        }
    }
}
