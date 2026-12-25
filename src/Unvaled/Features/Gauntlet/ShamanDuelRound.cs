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
    /// The Shaman duel (MILESTONE-4 §1, Slice 7): a set piece in The Hunt's phase and forest, built as the Bakery. Hunting
    /// control with the game's own turn and walk (<see cref="BowStance"/>). The shaman is 88's fire caster as a still body
    /// (spawned frozen: no walk, no casts of its own) with his relic sound looping on it, on one of three bearings from
    /// where the player stands; his casts are the mod's shots (the barrage's cast and release, under the one-thrown-weapon
    /// gate) with a long wind-up. An arrow hit stops the cast and sends him to another bearing with his relic sound; then the
    /// undead rise in the melee slots and the sword comes out until they are down. It ends after the tier's hits, on time,
    /// on F4 twice, or on a lethal blow.
    /// </summary>
    internal sealed class ShamanDuelRound
    {
        private enum Stage { Off, Intro, On, Ending }

        private const float StopWindow = 4f;   // a second F4 or R3 tap within this ends the duel

        private readonly RunController _run;
        private readonly List<BaseEnemy> _risen = new List<BaseEnemy>();
        private readonly HashSet<BaseEnemy> _counted = new HashSet<BaseEnemy>();
        private readonly List<Utterance> _lines = new List<Utterance>();
        private Stage _stage;
        private int _tier, _hits, _kills, _copper, _owed, _casts;
        private float _left, _stopLeft, _castAt, _drawAt = -1f, _risenAt, _bearing, _distance, _lastHp;
        private bool _latched, _undead;
        private BaseEnemy _shaman;
        private Template _caster;   // his body, and the shots' thrower and fireball (BarrageRunner.Source)
        private WeaponRangedStats _fire;
        private HuntingPlayerState _bow;
        private Vector3 _forward, _from;

        public ShamanDuelRound(RunController run) { _run = run; }

        /// <summary>The duel is on: in Hunting control, TurnInVolley gives the snap turns.</summary>
        public bool On => _stage == Stage.On;

        /// <summary>F1 and F2: "42 seconds left, 2 of 4 hits."</summary>
        public string Status => Phrases.ShamanStatus(_left, _hits, ShamanDuel.Hits(_tier));

        private Announcer Say => _run.S.Announcer;

        public void Enter()
        {
            _run.S.Music.StopLevelMusic();
            _tier = _run.Run.At.Tier;   // the tier ahead: the shop already moved the address on
            _left = ShamanDuel.Seconds(_tier);
            _hits = _kills = _copper = _owed = _casts = 0;
            _drawAt = -1f;
            _shaman = null;
            _risen.Clear();
            _counted.Clear();
            _lines.Clear();
            _run.Threats.Reset();
            Player p = PlayerManager.Player;
            p.DisableMove = true;   // held in place for the whole duel
            _caster = BarrageRunner.Source(_run, BarrageKind.Fire);
            _fire = _caster != null ? EnemyAdapter.RangedStats(_caster.Prefab) : null;
            if (_fire && !Barrage.Fair(_fire.Speed)) _fire = null;
            _undead = _run.S.Bestiary.Templates.ForFamily(Bestiary.RisingFamily).Count > 0;
            _stage = Stage.Intro;
            Log.Info("shaman", "caster " + (_fire ? _fire.name + " as " + _caster.Key : "none") + ", " + ShamanDuel.Hits(_tier) + " hits, "
                               + (_undead ? ShamanDuel.Risers(_tier) + " undead rise after each" : "no undead captured") + ", wind-up "
                               + ShamanDuel.CastWindUp(_tier).ToString("0.0") + " s, " + _left.ToString("0") + " s");
            if (!_fire) { End(Phrases.ShamanNoCaster); return; }
            if (!p.WeaponRangedStats) { End(Phrases.HuntNoBow); return; }   // Hunting control without a bow NREs on the first draw
            // MILESTONE-4 §3a: the Shepherd's own recorded shaman hint, once per run (a game clip, no mod speech).
            if (_run.FirstShamanHint()) Say.Say(Remember(new Utterance(Channel.Shepherd).Clip(Cue.HintShaman)));
            Say.Say(Remember(Lines.Narrator().Text(_run.Intro(SetPiece.Shaman, () => Phrases.ShamanIntro(_run.FirstBowPieceKeys())))));
        }

        private Utterance Remember(Utterance u)
        {
            _lines.Add(u);
            return u;
        }

        public void Tick(float dt, bool fresh)
        {
            HoldBowUntilReleased();
            BowStance.Tick(mayWalk: true);   // the game's Hunting walk steps aside from a fireball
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
            Kills();
            if (!_shaman) { End(Phrases.ShamanNoCaster); return; }   // gone without a word: nothing left to duel
            Hit();
            if (_stage != Stage.On) return;
            Rise();
            BowBack();
            Cast();
            if (_left <= 0f) End(Phrases.HuntTimeUp);
        }

        // The shaman appears on a bearing of the facing at the start, his relic sound looping on him; the bow comes up.
        private void Begin()
        {
            _stage = Stage.On;
            _stopLeft = 0f;
            Player p = PlayerManager.Player;
            _forward = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
            WeaponRangedStatsPlayer bow = p.WeaponRangedStats;
            _distance = ShamanDuel.Distance(bow ? bow.Speed * bow.Lifetime : 0f);
            _bearing = _run.Rng.Pick(ShamanDuel.Bearings);
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = ShamanDuel.Family, HpMul = 1f };
            _shaman = _run.S.Spawner.Spawn(_caster, order, _bearing, _distance, true, null, ShamanDuel.CasterHp);
            _lastHp = 1f;
            _run.S.Stage.Play(ShamanDuel.Presence(_left), _shaman, vital: true);
            ToBow();
            Log.Info("shaman", "on: " + _caster.Key + " at " + _bearing.ToString("0") + " deg, " + _distance.ToString("0.0") + " m");
        }

        // An arrow that hurt him: the cast is broken and he lands on another bearing; the dead rise. HP is never spent:
        // he has CasterHp, and the duel counts hits.
        private void Hit()
        {
            float hp = EnemyAdapter.HpFraction(_shaman);
            if (!_shaman.Dead && (hp <= 0f || hp >= _lastHp)) return;   // 0 until its Start sets its HP
            _lastHp = hp;
            _hits++;
            _copper += _run.HuntKill();
            if (_drawAt >= 0f)
            {
                _run.Threats.CancelOwn();
                _drawAt = -1f;
            }
            if (_hits >= ShamanDuel.Hits(_tier) || _shaman.Dead)
            {
                End(Phrases.ShamanWon);
                return;
            }
            _bearing = ShamanDuel.Next(_bearing, _run.Rng);
            Vector3 spot = Spot();
            EnemyAdapter.Place(_shaman, spot);
            _run.S.Stage.Play(ShamanDuel.Teleport(BearingOf(spot), _distance), vital: true);
            _owed = _undead ? ShamanDuel.Risers(_tier) : 0;
            _risenAt = float.MinValue;
            _castAt = _run.Clock + ShamanDuel.FirstCast;
            Log.Info("shaman", "hit " + _hits + " of " + ShamanDuel.Hits(_tier) + ": he lands at " + _bearing.ToString("0") + " deg; " + _owed + " undead rise");
        }

        // As a Rising dead wave (WaveRunner): one at a time, RiseGap apart, each into a free melee slot with the ground spawn
        // there. The sword comes out first.
        private void Rise()
        {
            if (_owed <= 0 || _run.Clock - _risenAt < Bestiary.RiseGap) return;
            List<CombatManager.eSlot> open = WaveRunner.MeleeSlots.Where(CombatManager.CheckMeleeSlotOpen).ToList();
            if (open.Count == 0) return;
            float bearing, distance;
            if (!WaveRunner.SlotAt(_run.Rng.Pick(open), out bearing, out distance))
            {
                Log.WarnOnce("shaman-slot", "shaman", "no melee slot: the dead do not rise");
                _owed = 0;
                return;
            }
            if (PlayerManager.ControlType == ControlType.Hunting) ToSword();
            Template t = _run.Rng.Pick(_run.S.Bestiary.Templates.ForFamily(Bestiary.RisingFamily));
            var order = new SpawnOrder { Role = EnemyRole.Basic, Family = Bestiary.RisingFamily, HpMul = 1f };
            _risen.Add(_run.S.Spawner.Spawn(t, order, bearing, distance, false));
            _run.S.Stage.Play(Bestiary.Rise(bearing, distance), vital: true);   // its only approach cue
            _owed--;
            _risenAt = _run.Clock;
            Log.Info("shaman", "undead rises: " + t.Key + ", " + bearing.ToString("0") + " deg, " + distance.ToString("0.0") + " m");
        }

        private void Kills()
        {
            foreach (BaseEnemy e in _risen)
            {
                if (!e || !e.Dead || !_counted.Add(e)) continue;
                _kills++;
                _copper += _run.HuntKill();
            }
            _risen.RemoveAll(e => !e);
        }

        // Once every riser is down, the bow comes back (its nock) and he casts again FirstCast later.
        private void BowBack()
        {
            if (PlayerManager.ControlType != ControlType.Combat || _owed > 0 || _risen.Any(e => e && !e.Dead)) return;
            ToBow();
            _castAt = _run.Clock + ShamanDuel.FirstCast;
        }

        // His cast: heard where he stands, released CastWindUp later from there, only with the bow up, idle speech and the
        // one-thrown-weapon gate. A hit before the release stops it (Hit).
        private void Cast()
        {
            if (PlayerManager.ControlType != ControlType.Hunting || _owed > 0) return;   // the dead still to rise: no cast
            if (_drawAt >= 0f)
            {
                float windUp = ShamanDuel.CastWindUp(_tier);
                if (Time.time - _drawAt < windUp) return;
                _drawAt = -1f;
                _run.Threats.ReleaseOwn(_caster.Prefab, _fire, _from, "the shaman's fireball", windUp);
                _castAt = _run.Clock + ShamanDuel.CastGap(_tier);
                return;
            }
            if (_run.Clock < _castAt || Say.Busy) return;
            Vector3 at = Spot();
            float bearing = BearingOf(at);
            if (!_run.Threats.MayDrawOwn(bearing)) return;
            EnemyAdapter.Place(_shaman, at);   // after a walk: back on his snap bearing, so a straight arrow still hits
            _from = BarrageRunner.Draw(_run, Cue.FireCast, bearing, _distance);
            _drawAt = Time.time;
            _casts++;
        }

        private static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

        // His place: _distance out on _bearing of the facing at the start, from where the player stands now.
        private Vector3 Spot() => PlayerManager.Player.transform.position + Quaternion.Euler(0f, _bearing, 0f) * _forward * _distance;

        // A world point's bearing from the player's facing now (the Stage places beats from the facing).
        private static float BearingOf(Vector3 at)
        {
            Transform p = PlayerManager.Player.transform;
            return Vector3.SignedAngle(Flat(p.forward), Flat(at - p.position), Vector3.up);
        }

        // Hunting: the game's nock says "bow ready"; a draw key still held from the fight draws only once let go.
        private void ToBow()
        {
            Player p = PlayerManager.Player;
            BowStance.Begin();   // the game's own Hunting turn and walk; the facing (not the spot) comes back with the sword
            PlayerManager.SwitchControlType(ControlType.Hunting);
            _bow = p.CurrentState as HuntingPlayerState;
            _latched = true;
            PlayerAdapter.HoldBow(_bow);
        }

        // The game's sword draw and combat sound say "sword now"; the drawn arrow's creak stops.
        private void ToSword()
        {
            PlayerAdapter.StopBowDraw(_bow);
            _bow = null;
            _latched = false;
            BowStance.End();
            PlayerManager.SwitchControlType(ControlType.Combat);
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
            Say.Interject(Lines.Narrator().Clip(Cue.MenuBack).Text(Phrases.ShamanStopAsk));
            return false;
        }

        /// <summary>Patch 8 in the duel: a blow or fireball that would kill ends it instead (there is no death here).</summary>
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
            Log.Info("shaman", "over (" + why + "): " + _hits + " hits, " + _casts + " casts, " + _kills + " undead down, " + _copper + " copper");
            _run.R.Start(LeaveAfterSpeech());
        }

        private IEnumerator LeaveAfterSpeech()
        {
            yield return _run.R.Until(() => !Say.Busy, 15f);
            _run.Fire(RunTrigger.HuntDone);
        }

        // No shaman, riser, cast or fireball outlives the duel; the clones live under the forest's arena root.
        private void Clear()
        {
            if (_drawAt >= 0f) _run.Threats.CancelOwn();
            _run.S.Stage.StopAll();
            _run.S.Spawner.DespawnLive();
            _run.Threats.Reset();
            _shaman = null;
            _risen.Clear();
            _owed = 0;
            _drawAt = -1f;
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
