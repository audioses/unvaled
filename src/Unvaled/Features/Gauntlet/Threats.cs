using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Deviations 83 and 84: one thrown weapon at a time, never one too close to shield, never one released into a live
    /// melee attack, never a heard draw crowded out (<see cref="Fairness.AtRelease"/>); and one log line for every
    /// hit, block and throw. Deviation 88: one charge at a time, under the same rule (a rush: several, Deviation 140). Deviation 116: at Pressure two threats
    /// may share a moment from different sides (<see cref="Fairness.Crowded"/>). Game time (<see cref="Time.time"/>)
    /// because the wind-ups and flights it measures run on it.
    /// </summary>
    internal sealed class Threats
    {
        private struct Throw { public string Kind; public float Distance; }
        // A thrown weapon until its landing plus the gap, or a wind-up or charge just let start until it shows (Settle).
        private struct Mark { public BaseEnemy Owner; public Threat T; public bool Settle; }

        private readonly RunController _run;
        private readonly Dictionary<BaseEnemy, float> _drawStart = new Dictionary<BaseEnemy, float>();
        private readonly Dictionary<BaseEnemy, Throw> _thrown = new Dictionary<BaseEnemy, Throw>();
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly List<Threat> _others = new List<Threat>();
        private float _ownBearing;   // world bearing of the mod's own shot being drawn
        /// <summary>An enemy let charge. Seen: its Charge state has shown. BlowLive: its charge or direct blow still holds melee back.</summary>
        private sealed class Charge
        {
            public BaseEnemy Who;
            public float StartAt, LandsAt, GapBefore;
            public bool Seen, BlowLive = true;
        }
        // The last one let charge; in a rush every one still running or landing its blow (Deviation 140).
        private readonly List<Charge> _charges = new List<Charge>();
        private float _chargeEndAt = float.MinValue, _deferLogAt = float.MinValue;
        private int _deferredUnlogged;
        private string _hit;   // what hit the player, until its damage line
        private Character _hush;   // a charge-throw just dropped: its throw shout follows in the same frame
        private int _hushFrame;
        private bool _ownDrawing, _ownShot;   // MILESTONE-4 §3: the mod's own shot (BarrageRunner) is drawing, or leaving now

        public Threats(RunController run) { _run = run; }

        /// <summary>This wave's pressure level, set by <see cref="Reset"/>.</summary>
        public PressureLevel Level { get; private set; }

        /// <summary>The pressure level from the run's tier, without forgetting the live threats: a Rush batch's tier step (Deviation 123).</summary>
        public void Rescale()
        {
            RunState run = _run.Run;   // null only after the run's exit; set pieces also Reset as they clear
            Level = run == null ? PressureLevel.Learning
                                : Fairness.PressureAt(run.At.Tier, (int)CombatManager.Difficulty, run.Chaos, _run.S.Config.Pressure.Value);
            _run.S.Spawner.Pressure = Level;   // Crazed's cooldown floor, fixed at each spawn
        }

        /// <summary>A new wave: forget the last one's enemies, and set the pressure level from the run and the game's difficulty.</summary>
        public void Reset()
        {
            Rescale();
            _drawStart.Clear();
            _thrown.Clear();
            _held.Clear();
            _marks.Clear();
            _chargeEndAt = _deferLogAt = float.MinValue;
            _charges.Clear();
            _deferredUnlogged = 0;
            _hit = null;
            _hush = null;
            _ownDrawing = _ownShot = false;
        }

        /// <summary>The mod's own shot is being drawn or cast: it holds every other attack back as an enemy's draw does.</summary>
        public bool OwnDrawing => _ownDrawing;

        /// <summary>
        /// MILESTONE-4 §3: may the mod's own draw or cast start now, <paramref name="bearing"/> degrees from the player's
        /// facing? The rule of an enemy's wind-up (patch 12, <see cref="Fairness.MayWindUp"/>). Starting it restarts the
        /// attack clock, as the game's ActionRangedAttack does, so melee waits its coordinated time.
        /// </summary>
        public bool MayDrawOwn(float bearing)
        {
            Vector3 f = PlayerManager.Player.transform.forward;
            float world = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + bearing;
            if (!Fairness.MayWindUp(Level, Time.time, new Threat(world), Others(null))) return false;
            _ownBearing = world;
            _ownDrawing = true;
            CombatManager.Attack();
            return true;
        }

        /// <summary>A drawn own shot will not leave (the wave ended): it no longer holds anyone back.</summary>
        public void CancelOwn() => _ownDrawing = false;

        /// <summary>
        /// MILESTONE-4 §3: the drawn own shot leaves now from <paramref name="from"/> at the player, through the game's
        /// ProjectileManager (patch 13 lets it pass: it was judged at its draw). The next thrown weapon waits for its landing
        /// plus the gap. <paramref name="owner"/> is a template the game names as its thrower; it never joins a fight.
        /// </summary>
        public void ReleaseOwn(BaseEnemy owner, WeaponRangedStats stats, Vector3 from, string kind, float windUp)
        {
            _ownDrawing = false;
            Vector3 to = PlayerManager.Player.transform.position;
            to.y = from.y;
            float distance = Flat(from, to), now = Time.time;
            Thrown(owner, from, Fairness.NextProjectileAt(Level, now, distance, stats.Speed));
            CombatManager.Attack();
            _thrown[owner] = new Throw { Kind = kind, Distance = distance };
            _ownShot = true;
            try { ProjectileManager.ShootProjectile(from, Quaternion.LookRotation(to - from), owner, stats); }
            finally { _ownShot = false; }
            Log.Info("wave", "throw: " + kind + " from " + distance.ToString("0.0") + " m, wind-up " + windUp.ToString("0.0") + " s, flight "
                             + Fairness.Flight(distance, stats.Speed).ToString("0.0") + " s");
        }

        /// <summary>BaseEnemy.ActionRangedAttack prefix: false keeps it in Idle, which asks again next frame.</summary>
        public bool MayDraw(BaseEnemy e)
        {
            // A charge just let start settles like a wind-up (not for its own charge-throw, which patch 13 judges).
            if (_run.Wave.RunUpOwed(e)) return false;
            float now = Time.time;
            var self = new Threat(BearingOf(e.transform.position));
            if (!Fairness.MayWindUp(Level, now, self, Others(e))) return false;
            _drawStart[e] = now;
            Settle(e, self, now);
            return true;
        }

        /// <summary>
        /// BaseEnemy.ActionCharge prefix (EnemyStateIdle rolled a charge to <paramref name="slot"/>). False holds it where it
        /// stands, asking again next frame (its weapon draw is muted after the first), so its turn still comes as a charge
        /// (playtest: a held-back charger walked or ran in silently). Held past HoldSeconds, it walks in.
        /// Deviation 140: in a rush charges run together, as in the game's last battle, and only their landings are kept
        /// apart (<see cref="Fairness.MayJoinCharges"/>); beside other attacks a charge keeps Pressure's rule at every level.
        /// </summary>
        public bool MayCharge(BaseEnemy e, CombatManager.eSlot slot)
        {
            if (_run.Wave.RunUpOwed(e)) return false;
            float now = Time.time;
            var self = new Threat(BearingOf(e.transform.position), (int)slot);
            // An ActionAttack this frame shows as PreAttack only at that enemy's next Update; its timer reset shows at once
            // (its side is unknown, so it holds the charge back at every level).
            bool rush = Rushing, settled = CombatManager.TimeSinceLastAttack >= Fairness.WindUpSettle;
            float landsAt = now + EnemyAdapter.ChargeSeconds(e, slot);
            // Beside a running charge no melee attack can just have started: the game holds them all (CheckForChargers).
            if (rush ? (settled || _charges.Count > 0) && Fairness.MayWindUp(PressureLevel.Pressure, now, self, Others(e, false))
                       && Fairness.MayJoinCharges(landsAt, _charges.Select(c => c.LandsAt))
                     : settled && Fairness.MayCharge(Level, now, self, Others(e), _chargeEndAt))
            {
                Settle(e, self, now);
                // Its Charge state shows a frame late: until then the gap holds other charges back, the settle other
                // draws, and the attack clock every melee wind-up (CheckForChargers sees nothing yet).
                if (!rush) _charges.Clear();
                _charges.Add(new Charge { Who = e, StartAt = now, LandsAt = landsAt, GapBefore = _chargeEndAt });
                _chargeEndAt = now;
                CombatManager.Attack();
                if (_held.Remove(e)) EnemyAdapter.PlayDraw(e, true);
                return true;
            }
            // Counted while it keeps asking: one that stood waiting for a slot since its last refusal starts over.
            if (!_held.TryGetValue(e, out (float Since, float Asked) held) || now - held.Asked > HeldForget) held.Since = now;
            _held[e] = (held.Since, now);
            if (now - held.Since < HoldSeconds)
            {
                EnemyAdapter.PlayDraw(e, false);   // it drew once already
                return false;
            }
            _held.Remove(e);
            EnemyAdapter.PlayDraw(e, true);
            EnemyAdapter.WalkToSlot(e, slot);
            if (now < _deferLogAt) { _deferredUnlogged++; return false; }
            Log.Info("wave", "charge held " + HoldSeconds.ToString("0") + " s: " + _run.Wave.Who(e) + " walks in; another attack stayed live or unsettled"
                             + (_deferredUnlogged > 0 ? " (" + _deferredUnlogged + " more since the last line)" : ""));
            _deferLogAt = now + DeferLogSeconds;
            _deferredUnlogged = 0;
            return false;
        }

        private const float DeferLogSeconds = 3f;

        /// <summary>How long a held-back charger waits for its turn before it walks in instead [G].</summary>
        private const float HoldSeconds = 8f, HeldForget = 0.5f;
        private readonly Dictionary<BaseEnemy, (float Since, float Asked)> _held = new Dictionary<BaseEnemy, (float Since, float Asked)>();

        /// <summary>
        /// A rush's charge still this far from its blow is only running in: with someone nearly always running, it must not
        /// hold the archers and the speech gate (the kill's coins, a storm's hint) back the whole way. [G]
        /// </summary>
        private const float RunInFree = 2.5f;

        public bool RunningIn(BaseEnemy e) => Rushing && _charges.Any(c => c.Who == e && Time.time < c.LandsAt - RunInFree);

        /// <summary>
        /// Something the player must hear beside the attacks that show: a shot in the air, a wind-up or charge just let
        /// start, or a charge near enough for its scream (it ends at the blow; 1 s covers its offset and the swing).
        /// </summary>
        public bool Warning => _marks.Any(m => m.T.Until > Time.time)
            || _charges.Any(c => c.Who && c.LandsAt - Time.time < Mathf.Max(RunInFree, (c.Who.VoiceSet ? c.Who.VoiceSet.chargeAudioLength : 0f) + 1f));

        /// <summary>
        /// Every wave frame, for each charge: while the charger is charging, swinging or countering, its charge has not ended. Its
        /// later attacks count too, which only adds room before the next charge. Until its charge and direct blow are
        /// over the attack clock stays at 0, so no one beside you winds up into it (the blow never calls Attack, and
        /// CheckForChargers stops holding melee once the Charge state ends). A charge still not showing after the settle
        /// was turned into a walk by EnemyStateCharge (too close to run) or cut short: it is logged as such and frees the gap.
        /// </summary>
        public void Watch()
        {
            for (int i = _charges.Count - 1; i >= 0; i--)
                if (!Watch(_charges[i])) _charges.RemoveAt(i);
        }

        // False: the charge is over and forgotten.
        private bool Watch(Charge c)
        {
            if (!c.Who) return false;
            float now = Time.time;
            if (!c.Seen && now - c.StartAt >= Fairness.WindUpSettle)
            {
                if (!c.Who.GetCharging())
                {
                    Log.Info("wave", "charge called off: " + _run.Wave.Who(c.Who) + " walks in; too close to run, or cut short");
                    _chargeEndAt = c.GapBefore;
                    return false;
                }
                c.Seen = true;
                Log.Info("wave", "charge: " + _run.Wave.Who(c.Who) + (_charges.Count > 1 ? ", " + _charges.Count + " running" : ""));
            }
            if (EnemyAdapter.IsThreatening(c.Who))
            {
                _chargeEndAt = now;
                if (c.BlowLive && !RunningIn(c.Who)) CombatManager.Attack();
            }
            else if (c.Seen)
            {
                if (Rushing) return false;   // its blow is over: a later swing of its own is not a charge
                c.BlowLive = false;
            }
            return true;
        }

        private bool Rushing => _run.Run != null && _run.Run.Rush;

        /// <summary>
        /// ProjectileManager.ShootProjectile prefix, for both the ranged attack (after its Draw) and the throw mid-charge
        /// (no wind-up). False drops the throw (and mutes a charge-throw's shout); a throw too close to react to also ends
        /// the enemy's throwing of both kinds for good.
        /// </summary>
        public bool MayRelease(Vector3 from, BaseEnemy e, WeaponRangedStats stats)
        {
            if (_ownShot) return true;   // ReleaseOwn: judged at its draw
            float now = Time.time, start = 0f;
            bool drawn = EnemyAdapter.Drawing(e);
            bool promised = drawn && _drawStart.TryGetValue(e, out start);
            _drawStart.Remove(e);
            float windUp = promised ? now - start : 0f;
            float distance = Flat(from, PlayerManager.Player.transform.position);
            string what = _run.Wave.Who(e) + " " + (drawn ? "ranged" : "charge-throw") + " from " + distance.ToString("0.0") + " m";
            switch (Fairness.AtRelease(Level, now, new Threat(BearingOf(from)), Others(e), promised, windUp, distance, stats.Speed))
            {
                case ProjectileCall.Release:
                    Thrown(e, from, Fairness.NextProjectileAt(Level, now, distance, stats.Speed));
                    // Melee waits its coordinated time from the release, not from the Draw, so no wind-up starts mid-flight.
                    CombatManager.Attack();
                    _thrown[e] = new Throw { Kind = drawn ? "ranged" : "charge-throw", Distance = distance };
                    Log.Info("wave", "throw: " + what + ", wind-up " + windUp.ToString("0.0") + " s, flight "
                                     + Fairness.Flight(distance, stats.Speed).ToString("0.0") + " s");
                    return true;
                case ProjectileCall.Crowded:
                    Hush(e, drawn);
                    Log.Info("wave", "throw dropped: " + what + ", another attack is live or the last throw has not settled");
                    return false;
                default:
                    // Playtest: stopping every throw left fights with none. A close charge-throw ends only its charge-throws;
                    // a close drawn throw (it walked in) ends its throwing.
                    if (drawn) EnemyAdapter.StopThrowing(e);
                    else EnemyAdapter.StopChargeThrows(e);
                    Hush(e, drawn);
                    Log.Info("wave", "throw dropped: " + what + ", wind-up " + windUp.ToString("0.0") + " s gives under "
                                     + Fairness.ProjectileWarning + " s (needs " + Fairness.MinReleaseDistance(stats.Speed, windUp).ToString("0.0")
                                     + " m); no more " + (drawn ? "throws" : "charge-throws") + " from it");
                    return false;
            }
        }

        /// <summary>Character.Talk prefix: false mutes the throw shout of a charge-throw dropped this frame.</summary>
        public bool MayTalk(Character c)
        {
            if (_hush == null) return true;
            bool mute = ReferenceEquals(c, _hush) && Time.frameCount == _hushFrame;
            _hush = null;
            return !mute;
        }

        // EnemyStateCharge calls Talk(chargeThrow) right after ShootProjectile; a ranged throw's Draw has already played.
        private void Hush(BaseEnemy e, bool drawn)
        {
            if (drawn) return;
            _hush = e;
            _hushFrame = Time.frameCount;
        }

        /// <summary>Player.NotifyHit prefix: names the attack; its damage line follows from <see cref="OnDamaged"/>.</summary>
        public void OnHit(Weapon w)
        {
            var e = w.Owner as BaseEnemy;
            _hit = e ? _run.Wave.Who(e) + " " + Kind(w, e) : w.Owner ? w.Owner.name : w.name;
        }

        /// <summary>
        /// Player.NotifyDamaged prefix, after the run's own handling: one line per hit, with what dealt it and the HP it
        /// leaves (<paramref name="applies"/>: the game will subtract the damage; false when the run took the hit itself,
        /// as Second Wind does, which has set HP already).
        /// </summary>
        public void OnDamaged(Player p, int damage, bool critical, bool untouchable, bool applies)
        {
            int hp = applies && !untouchable ? Mathf.Max(0, p.HitPoints - damage) : p.HitPoints;
            Log.Info("wave", "hit: " + (_hit ?? "no weapon") + ", " + damage + " damage" + (critical ? " (critical)" : "")
                             + ", HP " + hp + "/" + p.MaxHitPoints + (untouchable ? ", untouchable" : ""));
            _hit = null;
        }

        /// <summary>Shield.OnTriggerEnter postfix: a blocked swing has been reset by now, a guard-broken one has not.</summary>
        public void OnShield(Collider col)
        {
            var melee = col.GetComponent<WeaponMeleeEnemy>();
            var thrown = col.GetComponent<WeaponProjectile>();
            Weapon w = melee ? (Weapon)melee : thrown;
            var e = w ? w.Owner as BaseEnemy : null;
            if (!e) return;
            Log.Info("wave", (melee && melee.GuardBroke ? "guard broken: " : "blocked: ") + _run.Wave.Who(e) + " " + Kind(w, e));
        }

        private string Kind(Weapon w, BaseEnemy e)
        {
            if (!(w is WeaponProjectile)) return EnemyAdapter.AttackKind(e);
            Throw t;
            return _thrown.TryGetValue(e, out t) ? t.Kind + " from " + t.Distance.ToString("0.0") + " m" : "projectile";
        }

        // Anyone else winding up, swinging, charging, countering or drawing a throw, the mod's own shot drawing, every thrown
        // weapon until its landing plus the gap, and every other wind-up or charge just let start that does not show yet.
        // charges: false leaves out the charges (a rush judges those by their landings).
        private List<Threat> Others(BaseEnemy self, bool charges = true)
        {
            Func<BaseEnemy, bool> counts = e => e != self && (charges || !_charges.Any(c => c.Who == e));
            float now = Time.time;
            _others.Clear();
            if (_ownDrawing) _others.Add(new Threat(_ownBearing));
            foreach (BaseEnemy e in CombatAdapter.Enemies())
                if (e && counts(e) && EnemyAdapter.IsThreatening(e)) _others.Add(new Threat(BearingOf(e.transform.position), (int)e.MeleeSlot));
            _marks.RemoveAll(m => m.T.Until <= now);
            foreach (Mark m in _marks)
                if (!m.Settle || (counts(m.Owner) && !EnemyAdapter.IsThreatening(m.Owner))) _others.Add(m.T);
            return _others;
        }

        private void Settle(BaseEnemy e, Threat self, float now)
        {
            self.Until = now + Fairness.WindUpSettle;
            _marks.Add(new Mark { Owner = e, T = self, Settle = true });
        }

        private void Thrown(BaseEnemy owner, Vector3 from, float until) =>
            _marks.Add(new Mark { Owner = owner, T = new Threat(BearingOf(from), 0, until) });

        // World bearing of a point from the player, in degrees.
        private static float BearingOf(Vector3 p)
        {
            Vector3 d = p - PlayerManager.Player.transform.position;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
