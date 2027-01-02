using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>One spawned enemy and the order it was spawned for.</summary>
    internal sealed class Foe
    {
        public BaseEnemy Enemy;
        public SpawnOrder Order;
        public bool Counted;
        /// <summary>The spoken name ("champion captain") and where it spawned, for the roll-call text and the log.</summary>
        public string Name;
        public float Bearing;
        /// <summary>A volley foe's own charge chance, held at 0 while the bow is up so it walks in (deviation 81); -1: not held.</summary>
        public float ChargeIn = -1f;
        /// <summary>Seconds its bearing stays taken (DESIGN §10.7): its walk-in, longer for a far volley foe.</summary>
        public float WalkIn = WaveRunner.ApproachSeconds;
        /// <summary>Its phase 2 came (DESIGN §6): a Rush champion still up when the next one's batch arrives gets no second.</summary>
        public bool PhasedTwo;
        /// <summary>Deviation 132: its one flee roll was made (at half HP); it won the roll and is running off.</summary>
        public bool FleeRolled, Fled;
        /// <summary>Deviation 141: where a long run-up ends, until the order is given.</summary>
        public Vector3? RunUpTo;

        public bool Alive => Enemy && !Enemy.Dead;

        /// <summary>Dead but not yet gone: the game destroys it once its death voice ends.</summary>
        public bool Dying => Enemy && Enemy.Dead;
    }

    /// <summary>
    /// One wave (ARCHITECTURE §5 Fighting, DESIGN §4.6, §10): the opening group, the queue walking in under the alive
    /// cap and the sound-pool budget, kills and skill bonuses, the champion's phase 2, and the guarantees that every
    /// wave ends (dead-body sweep, stall watchdog).
    /// </summary>
    internal sealed class WaveRunner
    {
        public const float Stagger = 0.8f, AfterDeathVoice = 2f, StallSeconds = 60f, SampleSeconds = 1f, ClearVoiceWait = 3f;
        // An enemy walks in from 5–7 m at about 1 m/s (DESIGN §10.7): its bearing stays taken this long (a volley foe: its own walk-in).
        public const float ApproachSeconds = 7f, SampleLogSeconds = 5f;
        // Playtest: enemies running in from 5-7 m sounded wrong; they now start far and come in as charges (Spawn, Threats.MayCharge).
        public const float NearDistance = 10f, FarDistance = 13f, ChampionDistance = 6f, PhaseTwoAt = 0.5f;
        public const float ThrowerNear = 11f, ThrowerFar = 13f;
        /// <summary>A melee slot's distance from the player, and the farthest a charger starts [G].</summary>
        private const float SlotReach = 1.2f, MaxChargeFrom = 16f;
        /// <summary>A set piece's foe (a chaser, a boarder) appears this far out on its slot's bearing and walks in.</summary>
        public const float ApproachFrom = 4f;
        private const int VoicesPerSpawn = 2;   // footsteps and the armour's idle loop
        /// <summary>NEXT-MILESTONE §3.1: "not enough mana" at most this often; the flame warns this long before it goes out.</summary>
        public const float NeedManaEvery = 4f, FlameWarnSeconds = 3f;

        private readonly RunController _run;
        private readonly List<Foe> _foes = new List<Foe>();
        private readonly List<Foe> _opening = new List<Foe>();
        private readonly List<SpawnOrder> _queue = new List<SpawnOrder>();
        // World yaw (bearing + the player's yaw at spawn), since a volley turns the player (deviation 86); clock it frees at.
        private readonly List<KeyValuePair<float, float>> _approaching = new List<KeyValuePair<float, float>>();
        private static float Yaw => PlayerManager.Player.transform.eulerAngles.y;
        private WavePlan _plan;
        private OmenDef _omen;
        private float[] _openingBearings;
        private bool _live, _phaseTwo, _lastInAnnounced, _deathSeen, _championFar;
        private float _sinceSpawn, _sinceDying, _stall, _sample, _sampleLog, _clearWait, _hpSignature;
        private int _free, _kills, _vanished;
        private bool _manaFull, _flameArmed;
        private int _flameSecond;
        private float _needManaAt, _flame, _wallQueue;
        private Utterance _refusal;
        // The volley's arrow in flight: where it left from, its heading, where it was last frame (all flat).
        private WeaponProjectile _arrow;
        private Vector3 _arrowFrom, _arrowDir, _arrowLast;
        private bool _arrowJudged, _moveHeld;
        private Utterance _arrowLine;   // the Shepherd's miss call for the arrow judged last
        private float _volleyTime;
        private int _volleyArrows;
        // MILESTONE-3 §1.4b-c: a staged boss (the Swamp Thing) surfaces in a melee slot, one body at a time; between bodies
        // it dives where the last went down, swims and surfaces in another slot, with no speech.
        private BossDef _staged;
        private CombatManager.eSlot _slot;
        private Vector3? _dove;          // where the last body went down; null: no dive owed
        private float _surfaceAt = -1f;  // run clock the next body surfaces at; -1: no dive under way
        private Struggle _struggle;      // its pull-under before the dive; null: not yet pulled under for this dive
        private bool _underwater, _wasSwinging, _moving, _moved;
        private readonly MusicPacer _pacer = new MusicPacer();
        private int _musicVariant;
        private Beat _owedSurface;       // the frozen first body's surface, played once the briefing's speech is idle
        private float _slotCheckAt = -1f;   // run clock to log whether the body holds its slot (§1.4b, README check 18); -1: none
        /// <summary>Seconds the briefing lets the first body's surface sound before the roll call speaks over it [G].</summary>
        public const float SurfaceHeard = 1f;
        // MILESTONE-4 §3 Rising dead: each riser comes up in a free melee slot (_slot), Bestiary.RiseGap after the last.
        private float _risenAt;

        private bool Rising => _plan != null && _plan.Rise;

        // MILESTONE-4 §3: the wave's Arrow storm or Fireball barrage.
        private readonly BarrageRunner _barrage;
        private readonly Calls _calls;
        private readonly SwipeSounds _swipes;

        // The Stage plays this wave's beats: a staged boss's dives, the rises, or the barrage's draws.
        private bool Staging => _staged != null || Rising || (_plan != null && _plan.Barrage != BarrageKind.None);

        private bool Rises(SpawnOrder o) => Rising && o.Family != null && !o.Champion;

        public WaveRunner(RunController run)
        {
            _run = run;
            _barrage = new BarrageRunner(run);
            _calls = new Calls(run);
            _swipes = new SwipeSounds(run);
        }

        /// <summary>The opening group is spawned frozen for the roll call (Gameplay.RollCall).</summary>
        public bool Frozen { get; private set; }

        /// <summary>In roll-call order: left to right, the champion last.</summary>
        public IReadOnlyList<Foe> Opening => _opening;

        public bool OpeningSpawned => !Frozen || _plan == null || _opening.Count >= _plan.Opening.Length;

        public int EnemiesLeft => _queue.Count + _foes.Count(f => f.Alive);

        /// <summary>Foes killed since <see cref="Prepare"/>: a rush's score (Deviation 123).</summary>
        public int Kills => _kills;

        private bool _lastRunUpLong;   // Deviation 141: the last foe of the rush started far out

        /// <summary>It spawned far out and has not been sent running yet: it may not charge or draw from there.</summary>
        public bool RunUpOwed(BaseEnemy e) => _foes.Any(f => f.RunUpTo.HasValue && f.Enemy == e);

        // Deviation 141: not one long charge, which would hold its slot and everyone's swings all the way (CheckForChargers).
        // It runs in slotless to where the others start, then charges on if a place is open. Ordered once its CharacterStart
        // has run (its first ActionIdle would undo it).
        private void RunUps()
        {
            foreach (Foe f in _foes)
            {
                if (!f.RunUpTo.HasValue) continue;
                if (f.Alive && !_run.S.Spawner.Started(f.Enemy)) continue;
                if (f.Alive) EnemyAdapter.RunTo(f.Enemy, f.RunUpTo.Value);
                f.RunUpTo = null;
            }
        }

        private bool _stingOwed;   // Deviation 123: the batch's champion or boss walks in to the stinger

        /// <summary>"raider (Basic)" for the log; the GameObject name for an enemy the wave did not spawn.</summary>
        public string Who(BaseEnemy e)
        {
            Foe f = _foes.FirstOrDefault(x => x.Enemy == e);
            return f != null ? f.Name + " (" + f.Order.Role + (f.Order.TraitId != null ? "/" + f.Order.TraitId : "") + ")" : e ? e.name : "unknown";
        }

        /// <summary>The plan's size (phase-2 escorts not counted).</summary>
        public int Total => _plan != null ? _plan.Total : 0;

        /// <summary>The speech gate: nobody winding up, swinging, charging or countering, and no death voice playing.</summary>
        public bool Quiet
        {
            get
            {
                foreach (Foe f in _foes)
                    if (f.Dying) return false;
                return NobodyAttacks;
            }
        }

        // The speech gate but for the death voices.
        private bool NobodyAttacks
        {
            get
            {
                foreach (Foe f in _foes)
                    if (f.Alive && EnemyAdapter.IsThreatening(f.Enemy) && !_run.Threats.RunningIn(f.Enemy)) return false;
                return !CombatManager.CheckForAttackers() && !_run.Threats.OwnDrawing;
            }
        }

        private bool Surrounded => _omen != null && _omen.SpreadDeg > 0f;

        /// <summary>The plan opens with a bow volley (NEXT-MILESTONE §2): volley bearings, archers held back.</summary>
        public bool Volley => _plan != null && _plan.Volley;

        /// <summary>The wave's bestiary family (guest group or beast champion), or null.</summary>
        public string GuestFamily => _plan?.GuestFamily;

        /// <summary>The wave's boss id (Bosses.All), or null.</summary>
        public string Boss => _plan?.Boss;

        /// <summary>The briefing's enemy line (<see cref="Phrases.Enemies"/>) with the guest group folded into its later ones.</summary>
        public string EnemyLine(IList<(string name, float bearing)> placed) => _plan == null ? Phrases.Enemies(Total, placed)
            : Phrases.Enemies(Total, placed, Phrases.Guests(Bestiary.ById(_plan.GuestFamily), _plan.GuestCount, _plan.GuestSide), _plan.GuestCount);

        /// <summary>The volley is on: Hunting control until a foe closes in, the time is up or only archers are left.</summary>
        public bool Volleying { get; private set; }

        /// <param name="championEntrance">The frozen champion spawns Scenes.ChampionFrom ahead and the entrance walks it in.</param>
        public void Prepare(WavePlan plan, OmenDef omen, bool frozenOpening, bool championEntrance = false)
        {
            _plan = plan;
            _omen = omen;
            Frozen = frozenOpening;
            _championFar = frozenOpening && championEntrance;
            _foes.Clear();
            _opening.Clear();
            _queue.Clear();
            // Without the roll call the opening group simply walks in first, as the base game does.
            if (!Frozen) _queue.AddRange(plan.Opening);
            _queue.AddRange(plan.Queue);
            _live = _phaseTwo = _lastInAnnounced = _deathSeen = Volleying = _stingOwed = false;
            _lastRunUpLong = true;   // the first one starts near, so a rush's fight is on at once
            _arrow = null;
            _kills = _vanished = 0;
            _staged = Bosses.ById(plan.Boss)?.Staged == true ? Bosses.ById(plan.Boss) : null;
            _slot = CombatManager.eSlot.Center;
            _dove = null;
            _surfaceAt = _slotCheckAt = -1f;
            _struggle = null;
            _moving = _moved = false;
            Unmuffle();
            _risenAt = float.NegativeInfinity;
            _owedSurface = null;
            _openingBearings = Frozen ? OpeningBearings(plan.Opening) : null;
        }

        // Left to right in roll-call order; the champion (always last in the plan) stands at the centre. Every bearing
        // stays inside the ring's own set, so the 40° separation holds.
        private float[] OpeningBearings(SpawnOrder[] opening)
        {
            float[] ring = SpawnRing.Bearings(opening.Length, Surrounded, _run.Rng, Volley);
            if (!opening.Any(o => o.Champion)) return ring;
            List<float> sides = ring.Where(b => b != 0f).OrderBy(b => Math.Abs(b)).ToList();
            if (sides.Count == ring.Length) sides.RemoveAt(0);   // no centre bearing: the one nearest it makes room
            sides.Sort();
            var result = new float[opening.Length];
            for (int i = 0, side = 0; i < opening.Length; i++)
                result[i] = opening[i].Champion ? 0f : sides[side++];
            return result;
        }

        /// <summary>The briefing's frozen opening group, staggered so footsteps never merge.</summary>
        public IEnumerator SpawnOpening()
        {
            while (_opening.Count < _plan.Opening.Length)
            {
                SpawnNextOpening();
                if (_opening.Count < _plan.Opening.Length) yield return _run.R.Wait(Stagger);
            }
        }

        /// <summary>Ready skipped the briefing: everyone still owed appears at once and comes alive together.</summary>
        public void SpawnRemainingOpening()
        {
            if (!Frozen || _plan == null) return;
            while (_opening.Count < _plan.Opening.Length) SpawnNextOpening();
        }

        private void SpawnNextOpening()
        {
            int i = _opening.Count;
            _opening.Add(Spawn(_plan.Opening[i], _openingBearings[i], true));
        }

        private Foe Spawn(SpawnOrder o, float bearing, bool frozen)
        {
            Template t = PickTemplate(o);
            bool volleyFoe = Volley && (frozen || Volleying);   // the opening group, or a foe walking in while the bow is up
            float walkIn = ApproachSeconds;
            // Playtest: throwers spawned at 5-7 m never threw (the game throws only from outside a melee slot, and the
            // fairness gate drops a throw under 1 s of warning), so they start out of reach and throw first.
            bool thrower = t.Authored.RangedBeforeMeleeMax > 0;
            float distance = o.Champion ? (frozen && _championFar ? Scenes.ChampionFrom : ChampionDistance)
                : volleyFoe ? VolleyDistance(t, out walkIn)
                : thrower ? ThrowerNear + (ThrowerFar - ThrowerNear) * _run.Rng.NextFloat()
                : NearDistance + (FarDistance - NearDistance) * _run.Rng.NextFloat();
            bool rising = Rises(o) && !frozen;
            // Playtest: "charging enemies should throw axes and do their charging screams"; "all runnings should start with
            // charge, otherwise they run silently and wait for a second before attacking". Every plain foe comes in as a
            // charge, scream and all, from far enough out for its scream (and throw); Threats holds it back while another
            // attack is live.
            bool charger = !o.Champion && !volleyFoe && !rising && _staged == null;
            if (charger)
                distance = Math.Min(MaxChargeFrom, Math.Max(distance, SlotReach + EnemyAdapter.ChargeRun(t.Prefab, t.Authored.ChargeThrow > 0f) * Math.Max(1f, o.Haste) + 1f));
            if (_staged != null || rising) SlotSpot(ref bearing, ref distance);
            float near = distance, far = charger && !frozen && _run.Run.Rush ? Rush.RunUp(_run.Rng, _lastRunUpLong) : 0f;
            if (charger && !frozen) _lastRunUpLong = far > 0f;
            distance = Math.Max(near, far);
            var f = new Foe
            {
                Enemy = _run.S.Spawner.Spawn(t, o, bearing, distance, frozen, _omen, HomeHp(o)), Order = o, Bearing = bearing,
                Name = Phrases.FoeName(t.Key, o.Role, o.TraitId, o.Champion), WalkIn = rising ? Bestiary.RiseGap : walkIn,
            };
            if (distance > near && f.Enemy)
            {
                Vector3 me = PlayerManager.Player.transform.position;
                f.RunUpTo = me + (f.Enemy.transform.position - me) * (near / distance);
                f.WalkIn += (distance - near) / Math.Max(0.1f, EnemyAdapter.RunSpeed(f.Enemy));
            }
            if (rising)
            {
                // It does not walk in: the ground spawn (a River ambush pirate's jump aboard) where it comes up is its only approach cue.
                _run.S.Stage.Play(_plan.Board ? RiverRaid.Board(bearing, distance) : Bestiary.Rise(bearing, distance), vital: true);
                if (_plan.Board) EnemyAdapter.StopThrowing(f.Enemy);   // aboard it fights: no bow from inside a slot
                _risenAt = _run.Clock;
                _slotCheckAt = _run.Clock + 1f;
            }
            if (volleyFoe)
            {
                // Walks, never charges, until the sword comes out: a run would halve its walk-in (EndVolleyWhenDue restores it).
                f.ChargeIn = f.Enemy.chargeInChance;
                f.Enemy.chargeInChance = 0f;
                // Deviations 82 and 85: no axe or spear thrown at a player who has no shield, nor a charge-throw later.
                EnemyAdapter.StopThrowing(f.Enemy);
            }
            else if (!o.Champion && !rising && _staged == null && f.Enemy)
            {
                f.Enemy.chargeInChance = charger ? 1f : 0f;
            }
            _foes.Add(f);
            _sinceSpawn = 0f;
            if (_stingOwed && o.Champion)
            {
                // The loud sound that says a champion or boss joins the rush; the crowd answers it where there is one.
                _stingOwed = false;
                _run.S.Announcer.Earcon(Cue.FinalStinger, Channel.Music);
                if (_run.Arena.CrowdBed) _run.S.Announcer.Earcon(Cue.CrowdJeer, Channel.Crowd);
            }
            if (_staged != null)
            {
                // Its approach is silent, so this is the only cue it is beside the player. A frozen one waits for the speech.
                Beat surface = Bosses.Surface(bearing, distance);
                if (frozen) _owedSurface = surface;
                else
                {
                    _run.S.Stage.Play(surface, vital: true);
                    _slotCheckAt = _run.Clock + 1f;
                }
            }
            Log.Info("wave", "spawn " + _foes.Count + "/" + Total + ": " + f.Name + " (" + o.Role + (o.TraitId != null ? "/" + o.TraitId : "")
                             + ", " + t.Key + ") at " + bearing.ToString("0") + " deg " + Phrases.Direction(bearing) + ", "
                             + distance.ToString("0.0") + " m" + (frozen ? ", frozen" : "") + (rising ? ", rises in slot " + _slot : "") + (distance > near ? ", runs up" : ""));
            return f;
        }

        /// <summary>The frozen first body surfaces now (the speech is idle, or the briefing was skipped); false: nothing owed.</summary>
        public bool Surface()
        {
            if (_owedSurface == null) return false;
            _run.S.Stage.Play(_owedSurface, vital: true);
            _owedSurface = null;
            return true;
        }

        // Deviations 81 and 86: far enough to turn and loose four arrows before it is within sword reach, each foe a few seconds behind the last.
        private float VolleyDistance(Template t, out float walkIn)
        {
            WeaponRangedStatsPlayer bow = PlayerManager.Player.WeaponRangedStats;
            float walk = EnemyAdapter.WalkSpeed(t.Prefab), reach = bow ? bow.Speed * bow.Lifetime : 0f;
            float d = Core.Volley.SpawnDistance(walk, _foes.Count, _plan.Opening.Length, reach);
            walkIn = Math.Max(ApproachSeconds, (d - Core.Volley.CloseDistance) / (walk > 0f ? walk : Core.Volley.DefaultWalkSpeed));
            Log.Info("wave", "volley foe " + (_foes.Count + 1) + ": " + d.ToString("0.0") + " m (walk " + walk.ToString("0.00")
                             + " m/s, about " + walkIn.ToString("0") + " s to sword reach; bow reach " + reach.ToString("0") + " m)");
            return d;
        }

        // A beast stands in for a home enemy, so it takes that enemy's authored HP: a bear's story HP (100) would outlast
        // the round's champion. The toughest home template of the role (the champion's own key first); 0 = its own HP.
        // A boss keeps its own authored HP (MILESTONE-3 §1.1): the General's 150 would make every boss the same length.
        private int HomeHp(SpawnOrder o)
        {
            if (o.Boss != null) return Bosses.ById(o.Boss)?.StageHp ?? 0;
            // MILESTONE-4: the undead knight's own 35; a champion stand-in (the Raider Chief) takes the home champion's, as a beast does.
            if (o.Family == null ? ChampionStandIn(o) == null : Bestiary.IsElite(o.Family)) return 0;
            // A ranged guest (a fire caster) takes an archer's HP, or a basic's where the arena has no archers.
            IReadOnlyList<Template> all = _run.S.Templates.ForRole(WaveRecipe.Resolve(o.Role, _run.S.Templates.Roles));
            string championKey = _run.Arena.ChampionKey;
            List<Template> fit = o.Champion && championKey != null ? all.Where(x => x.Key.StartsWith(championKey, StringComparison.Ordinal)).ToList() : null;
            return (fit != null && fit.Count > 0 ? fit : all).Select(x => x.Authored.Hp).DefaultIfEmpty(0).Max();
        }

        // An elite gets a template with its trait's sounds, the champion the arena's champion template, if captured.
        private Template PickTemplate(SpawnOrder o)
        {
            Template chief = ChampionStandIn(o);
            if (chief != null) return chief;
            IReadOnlyList<Template> all = o.Family != null ? _run.S.Bestiary.Templates.ForFamily(o.Family) : _run.S.Templates.ForRole(o.Role);
            if (all.Count == 0) throw new InvalidOperationException("no template for " + (o.Family ?? "role " + o.Role));
            IEnumerable<Template> fit = all;
            TraitDef trait = o.TraitId != null ? Traits.ById(o.TraitId) : null;
            if (trait != null) fit = fit.Where(x => (x.Caps & trait.Requires) == trait.Requires);
            string championKey = o.Family == null ? _run.Arena.ChampionKey : null;
            if (o.Champion && championKey != null) fit = fit.Where(x => x.Key.StartsWith(championKey, StringComparison.Ordinal));
            // A boss is its family's toughest template ("Enemy_guardian Easy" is outside the guardian family: Bestiary).
            // A staged boss's body is its stage's template (the boss is captured only with every stage's: Bosses.MissingStages).
            if (_staged != null) fit = fit.Where(x => x.Key.StartsWith(_staged.Stages[o.Stage] + "|", StringComparison.Ordinal));
            else if (o.Boss != null) fit = fit.Where(x => x.Authored.Hp == all.Max(y => y.Authored.Hp));
            if (Volley) fit = fit.Where(x => !Core.Volley.Excluded(x.Key));   // RunController drops the volley when only shades fit
            List<Template> pool = fit.ToList();
            return _run.Rng.Pick(pool.Count > 0 ? pool : all);
        }

        // MILESTONE-4 §2: the arena's own champion played by a captured bestiary template (ArenaDef.ChampionFamily); null otherwise.
        private Template ChampionStandIn(SpawnOrder o) =>
            o.Champion && o.Family == null && _run.Arena.ChampionFamily != null
                ? _run.S.Bestiary.Templates.ForFamily(_run.Arena.ChampionFamily).FirstOrDefault(t => t.Prefab)
                : null;

        /// <summary>The fight has started (the opening group was just released).</summary>
        public void Fight()
        {
            _live = true;
            _pacer.Reset();
            _musicVariant = _run.Rng.Next(2);   // one of each rung's two loops for this wave
            _sinceSpawn = Stagger;
            _sinceDying = AfterDeathVoice;
            _stall = _clearWait = _sample = _sampleLog = 0f;
            _hpSignature = -1f;
            _manaFull = _flameArmed = false;
            _flameSecond = 0;
            _flame = _wallQueue = 0f;
            _needManaAt = float.NegativeInfinity;
            Volleying = Volley;
            _volleyTime = 0f;
            _volleyArrows = 0;
            _moveHeld = false;
            _arrow = null;
            // The released opening group walks in now: queued spawns keep clear of its bearings too.
            _approaching.Clear();
            foreach (Foe f in _opening) _approaching.Add(new KeyValuePair<float, float>(f.Bearing + Yaw, _run.Clock + f.WalkIn));
            if (_staged != null) _slotCheckAt = _run.Clock + 1f;
            _barrage.Start(_plan.Barrage);
            _calls.Reset();
            _swipes.Reset();
            if (_plan.Board)
            {
                // MILESTONE-4 §3 River ambush: the raft rows in from the guest side and hits; its first pirate boards just after.
                _run.R.Start(PlayBeats(RiverRaid.RowIn(_plan.GuestSide), true));
                _risenAt = _run.Clock + RiverRaid.RowSeconds + RiverRaid.BoardDelay - Bestiary.RiseGap;
                Log.Info("wave", "river ambush: a raft rows in from the " + (_plan.GuestSide < 0 ? "left" : "right"));
            }
        }

        public void Stop()
        {
            _barrage.Stop();
            if (_live && Staging) _run.S.Stage.StopAll();   // a dive, swim, rise or draw still under way
            Unmuffle();
            _live = Volleying = false;
            _arrow = null;
        }

        public void Tick(float dt)
        {
            // Pause and the character menu freeze time: nothing may spawn or end under the menu (ARCHITECTURE §5).
            if (!_live || dt <= 0f) return;
            if (PlayerManager.Player.Dead)
            {
                // Enemies idle while the player is dead; the death sequence ends the wave.
                if (!_deathSeen && _run.Arena.CrowdBed) _run.S.Music.CrowdReact(Cue.CrowdJeer);
                if (!_deathSeen) _run.OnDead();
                _deathSeen = true;
                Unmuffle();   // drowned, or died held: the death sequence plays unmuffled
                return;
            }
            Music(dt);
            if (Volleying || _arrow != null) Arrows();   // an arrow still flying as the sword comes out is judged too
            if (Volleying)
            {
                BowOnly();
                EndVolleyWhenDue(dt);
            }
            else if (!_moving) Magic();   // no mana in Hunting, and Space is the bow there, not the flame
            _barrage.Tick(Volleying);
            Sample(dt);
            if (Staging)
            {
                _run.S.Stage.Tick(dt);   // the dive, swim and surface beats, the rises, or the barrage's draws
                if (_slotCheckAt >= 0f && _run.Clock >= _slotCheckAt) LogSlot();
            }
            if (_struggle != null && !_struggle.Free) Struggling(dt);
            _run.S.Spawner.Sweep(_run.Clock);
            RunUps();
            Flee(dt);
            CountKills();
            TrackBlocks();
            _run.Threats.Watch();
            _swipes.Tick(_foes);
            if (_run.Run.Rush) _calls.Tick(_foes, NobodyAttacks);
            PhaseTwo();
            bool dying = _foes.Any(f => f.Dying);
            _sinceDying = dying ? 0f : _sinceDying + dt;
            _sinceSpawn += dt;
            TrySpawn();
            if (Stalled(dt))
            {
                if (!_run.Run.Rush)
                {
                    Over(true);
                    return;
                }
                // Deviation 123: a rush never clears; the stragglers go and the queue walks on.
                Log.Warn("wave", "rush stalled for " + StallSeconds + " s: " + _run.S.Spawner.DespawnLive() + " stragglers removed");
                _stall = 0f;
            }
            if (_run.Run.Rush && _queue.Count == 0 && OpeningSpawned) Refill();
            if (_run.Run.Rush) return;   // a rush never clears (a tier step waits for the field and moves, Move)
            // A wave clears only once its whole plan has walked in and is down; an empty plan cannot hang it.
            if (_queue.Count > 0 || !OpeningSpawned || _foes.Any(f => f.Alive)) return;
            // Everyone is down: the last death voice finishes before the sheath says "safe" (DESIGN §4.7).
            _clearWait += dt;
            if (!dying || _clearWait >= ClearVoiceWait) Over(false);
        }

        // NEXT-MILESTONE §3.1. Only what the game leaves silent: it plays SFX_magic_mana_full itself, but a refused spell
        // key and the flame running out make no sound (CombatPlayerState.ControlFireSword).
        private void Magic()
        {
            RunState r = _run.Run;
            if (r.FireSword <= 0 && r.FireWall <= 0) return;
            Player p = PlayerManager.Player;
            Announcer a = _run.S.Announcer;
            float flame = PlayerAdapter.FlameSecondsLeft(), wallQueue = PlayerAdapter.FireWallQueueSeconds();
            bool full = p.MaxMana > 0 && p.Mana >= p.MaxMana;

            // Unity does not order this Update against Player.Update, and a hit can fill mana during physics: a flame
            // lit or a wall queued since last tick is this frame's cast, and mana full last tick or now may still be cast.
            bool cast = flame > _flame || wallQueue > _wallQueue;
            _flame = flame;
            _wallQueue = wallQueue;
            if (cast)
            {
                // Forum report: "not enough mana" over a burst that fired. A press just before the mana filled is answered
                // now, and a second press right after the cast asks for nothing: the spell's own sound is the answer.
                a.Drop(_refusal);
                _needManaAt = _run.Clock;
            }
            bool swordKey = r.FireSword > 0 && InputManager.PlayerFireSword.triggered;
            bool wallKey = r.FireWall > 0 && InputManager.PlayerFireWall.triggered;
            bool burning = swordKey && !wallKey && flame > 0f;   // the game ignores the flame key while it burns
            if ((swordKey || wallKey) && !cast && (burning || (!_manaFull && !full)) && _run.Clock - _needManaAt >= NeedManaEvery)
            {
                // An answer to the key, like a readout, so it cuts in at once.
                _needManaAt = _run.Clock;
                a.Interject(_refusal = burning ? Lines.Narrator().Clip(Cue.MenuEnd).Text(Phrases.FlameBurning) : Lines.Narrator().Line(Cue.NeedMana));
            }

            _manaFull = full;

            // A click on each of the last 3 seconds, as the camp breather counts down; no speech (deviation 93). They
            // wait for the speech gate (never over a wind-up) and are dropped once stale.
            if (flame > FlameWarnSeconds) _flameArmed = true;
            int second = Mathf.CeilToInt(flame);
            if (_flameArmed && second >= 1 && second <= FlameWarnSeconds && second != _flameSecond)
                a.Earcon(Cue.MenuMove, Channel.Magic, maxWait: 0.5f);
            if (flame <= 0f) _flameArmed = false;
            _flameSecond = second;
        }

        // Hunting control has no shield and no spells: their keys answer "not now" (throttled like "not enough mana").
        private void BowOnly()
        {
            bool move = InputManager.PlayerMove.ReadValue<Vector2>().sqrMagnitude > 0.25f;   // half a stick: no drift
            bool pressed = (move && !_moveHeld) || (_run.Run.FireWall > 0 && InputManager.PlayerFireWall.triggered);
            _moveHeld = move;
            if (!pressed || _run.Clock - _needManaAt < NeedManaEvery) return;
            _needManaAt = _run.Clock;
            _run.S.Announcer.Interject(Lines.Narrator().Clip(Cue.MenuEnd).Text(Phrases.BowOnly));
        }

        // NEXT-MILESTONE §2.2: the sword once a foe is within 1.5 m, after the timeout, or when only archers are left.
        private void EndVolleyWhenDue(float dt)
        {
            // Everyone is down: the clear ends the volley (EndCombat), never a sword against an empty arena.
            if (_queue.Count == 0 && !_foes.Any(f => f.Alive)) return;
            _volleyTime += dt;
            Vector3 me = Flat(PlayerManager.Player.transform.position);
            bool close = _foes.Any(f => f.Alive && Vector3.Distance(Flat(f.Enemy.transform.position), me) <= Core.Volley.CloseDistance);
            bool melee = _foes.Any(f => f.Alive && f.Order.Role != EnemyRole.Ranged) || _queue.Any(o => o.Role != EnemyRole.Ranged);
            bool archersOnly = !melee && (_queue.Count > 0 || _foes.Any(f => f.Alive));
            bool timeUp = _volleyTime >= Core.Volley.TimeoutSeconds;
            if (!close && !archersOnly && !timeUp) return;
            Volleying = false;
            foreach (Foe f in _foes)
                if (f.ChargeIn >= 0f && f.Enemy) f.Enemy.chargeInChance = f.ChargeIn;
            Log.Info("wave", "volley over after " + _volleyTime.ToString("0.0") + " s: " + (close ? "a foe is close" : archersOnly ? "only archers left" : "time up")
                             + "; " + _volleyArrows + " arrows loosed");
            _run.StartMelee();
        }

        // Each arrow is judged: stopped short by a foe is a hit, past its foe is a miss. Only a miss is said (deviation 94:
        // the game's miss is silent; a hit or kill plays the foe's own impact, hurt and death sounds).
        private void Arrows()
        {
            if (_arrow == null)
            {
                _arrow = PlayerAdapter.ArrowInFlight();
                if (_arrow == null) return;
                _volleyArrows++;
                _arrowFrom = Flat(PlayerManager.Player.transform.position);
                _arrowDir = Flat(_arrow.transform.forward).normalized;
                _arrowLast = Flat(_arrow.transform.position);
                _arrowJudged = false;
                return;
            }
            Foe target = _foes.Where(f => f.Alive).OrderBy(f => Math.Abs(Offset(f))).FirstOrDefault();
            if (_arrow.inUse && _arrow.Owner == PlayerManager.Player)
            {
                _arrowLast = Flat(_arrow.transform.position);
                float travelled = Vector3.Distance(_arrowLast, _arrowFrom);
                if (!_arrowJudged && (target == null || travelled > Vector3.Distance(Flat(target.Enemy.transform.position), _arrowFrom) + 1.5f))
                    Judge(Core.Volley.Miss(target != null ? Offset(target) : (float?)null));
                return;
            }
            // Stopped: a character took it (Character.OnTriggerEnter resets it on contact; another foe than the one it
            // was judged against counts too), or its lifetime ran out far beyond everyone.
            Foe hit = _foes.Where(f => f.Enemy).OrderBy(f => Vector3.Distance(Flat(f.Enemy.transform.position), _arrowLast)).FirstOrDefault();
            if (hit != null && Vector3.Distance(Flat(hit.Enemy.transform.position), _arrowLast) <= 2.5f)
                Judge(hit.Enemy.Dead ? ArrowResult.Kill : ArrowResult.Hit);
            else if (!_arrowJudged) Judge(Core.Volley.Miss(target != null ? Offset(target) : (float?)null));
            _arrow = null;
        }

        // Degrees from the arrow's heading to the foe, seen from where it was shot; positive: the foe is to its right.
        private float Offset(Foe f) => Vector3.SignedAngle(_arrowDir, Flat(f.Enemy.transform.position) - _arrowFrom, Vector3.up);

        private void Judge(ArrowResult r)
        {
            _arrowJudged = true;
            Log.Info("wave", "arrow: " + r);
            // A hit overrides a miss judged against a nearer foe, and a newer arrow's miss replaces one not yet said.
            _run.S.Announcer.Drop(_arrowLine);
            Cue? c = Core.Volley.CueOf(r);
            _arrowLine = c.HasValue ? new Utterance(Channel.Shepherd).Line(c.Value) : null;
            _run.S.Announcer.Say(_arrowLine);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void Sample(float dt)
        {
            _sample -= dt;
            if (_sample > 0f) return;
            _sample = SampleSeconds;
            _free = AudioAdapter.FreeWrappers();
            int max = _run.S.Config.MaxAlive.Value, cap = PoolBudget.AliveCap(_free, max);
            if (cap < max) Log.WarnOnce("pool-cap", "wave", "alive cap lowered to " + cap + ": " + _free + " free voices");
            _sampleLog -= SampleSeconds;
            if (_sampleLog > 0f) return;
            _sampleLog = SampleLogSeconds;
            Log.Debug("pool", _free + " free voices");
        }

        private void CountKills()
        {
            foreach (Foe f in _foes)
            {
                if (f.Counted || f.Alive) continue;
                f.Counted = true;
                if (f.Dying)
                {
                    if (_staged != null)
                    {
                        // Where it fell, not its MeleeSlot: a teleport or a walk claims the target slot before the body gets there.
                        _dove = f.Enemy.transform.position;
                        _slot = (CombatManager.eSlot)Bosses.NextSlot((int)ClosestSlot(_dove.Value), _run.Rng);
                    }
                    // Deviation 140 (playtest: "whenever one falls, while it's falling another one rushes in its place", as in
                    // the game's last battle): the game frees the slot only once the body is gone.
                    if (_run.Run.Rush) EnemyAdapter.LeaveSlot(f.Enemy);
                    _kills++;
                    _run.OnKill(f);
                    continue;
                }
                _vanished++;
                if (f.Fled)
                {
                    Log.Info("wave", f.Name + " got away");   // no pay: it was not killed
                    continue;
                }
                // Gone without being seen dead (the game removed or destroyed it): nothing to pay, but it ends the wave.
                Log.Warn("wave", f.Name + " vanished without dying; it no longer counts");
            }
        }

        private void TrackBlocks()
        {
            foreach (Foe f in _foes)
            {
                if (!f.Alive || !f.Enemy.GetBlocked()) continue;
                _run.Run.LastBlockTime = _run.Clock;
                return;
            }
        }

        // DESIGN §6: at half HP the champion shrugs off one more light hit and calls one more escort.
        private void PhaseTwo()
        {
            if (_phaseTwo || _staged != null) return;   // §1.3: a staged boss's stages are its phases
            Foe champion = _foes.FirstOrDefault(f => f.Order.Champion && f.Alive && !f.PhasedTwo);
            if (champion == null || EnemyAdapter.HpFraction(champion.Enemy) > PhaseTwoAt) return;
            _phaseTwo = champion.PhasedTwo = true;
            int resist = RunRules.PhaseTwoHitResist(_run.Run.At);
            if (resist > 0) EnemyAdapter.AddHitResist(champion.Enemy, resist);
            // A boss calls its adds from its own family, from one side (MILESTONE-3 §1.1); no speech, their approach is heard.
            SpawnOrder[] extra = WaveRecipe.PhaseTwo(_run.Run.At, _run.S.Templates.Roles, champion.Order.Boss, _run.S.Bestiary.Templates.Families);
            _queue.AddRange(extra);
            if (_run.Arena.CrowdBed) _run.S.Announcer.Earcon(Cue.CrowdJeer, Channel.Crowd);
            else _run.S.Announcer.Earcon(Cue.FinalStinger, Channel.Music);
            Log.Info("wave", "champion phase 2: " + extra.Length + " " + (extra.Length > 0 ? extra[0].Family ?? "home" : "adds") + " queued");
        }

        private void TrySpawn()
        {
            // A staged boss's dive follows its death voice at once: the dive and swim are the wait (§1.4c).
            if (_queue.Count == 0 || _sinceSpawn < Stagger) return;
            bool lull = (_sinceDying >= AfterDeathVoice || _staged != null) && Quiet;
            if (!lull && !_run.Run.Rush) return;
            ModConfig c = _run.S.Config;
            int alive = _foes.Count(f => f.Alive);
            if (alive >= Math.Min(_plan.AliveCap, PoolBudget.AliveCap(_free, c.MaxAlive.Value))) return;
            // An empty arena always gets its next enemy, or a starved pool could hold the wave open forever.
            if (alive > 0 && !PoolBudget.CanSpawn(_free, c.MinFreeWrappers.Value, VoicesPerSpawn))
            {
                Log.WarnOnce("pool", "wave", "spawn held: " + _free + " free voices");
                return;
            }
            int ranged = _foes.Count(f => f.Alive && f.Order.Role == EnemyRole.Ranged);
            // Archers wait for the sword: the volley has no shield to block their arrows (NEXT-MILESTONE §2.3).
            int next = _queue.FindIndex(o => o.Role != EnemyRole.Ranged || (!Volleying && ranged < WaveRecipe.MaxRanged));
            if (next < 0) return;
            SpawnOrder order = _queue[next];
            // Deviation 140: a rush's plain foes take their place out there at once, whatever is going on (they arrive
            // silently); its champion or boss still waits for a lull, so its stinger is heard.
            if (!lull && order.Champion) return;
            if (Rises(order))
            {
                // Spaced so two never land at once, and only into a melee slot no one holds (the game's own check).
                if (_run.Clock - _risenAt < Bestiary.RiseGap) return;
                List<CombatManager.eSlot> open = MeleeSlots.Where(CombatManager.CheckMeleeSlotOpen).ToList();
                if (open.Count == 0) return;
                _slot = _run.Rng.Pick(open);
            }
            if (_dove.HasValue)
            {
                // Scene 35: it drags the player under first, and dives only once they break free.
                if (_struggle == null) PullUnder();
                if (!_struggle.Free) return;
                if (_surfaceAt < 0f) Dive();
                if (_run.Clock < _surfaceAt) return;
                _dove = null;
                _struggle = null;
                _surfaceAt = -1f;
            }
            _queue.RemoveAt(next);
            // DESIGN §10.7: 40° from everyone still walking in, so two approaches never share a line.
            float now = _run.Clock;
            _approaching.RemoveAll(a => a.Value < now);
            // A guest group walks in from its one side (NEXT-MILESTONE §1.2).
            int side = order.Family != null && !order.Champion ? _plan.GuestSide : 0;
            float yaw = Yaw;
            // A staged boss surfaces in its slot (Spawn); without one, ahead, where the swim ended (Dive).
            // MILESTONE-4 §2: a fire caster stands 40 to 60 degrees off centre on its side.
            bool flank = order.Family != null && Bestiary.ById(order.Family)?.Ranged == true;
            IEnumerable<float> taken = _approaching.Select(a => a.Key - yaw);
            float bearing = _staged != null ? 0f : flank ? SpawnRing.Flank(taken, _run.Rng, side) : SpawnRing.Next(taken, Surrounded, _run.Rng, Volley, side);
            Foe spawned = Spawn(order, bearing, false);
            _approaching.Add(new KeyValuePair<float, float>(bearing + yaw, now + spawned.WalkIn));
            _free -= VoicesPerSpawn;   // until the next sample
            if (_queue.Count == 0 && !_lastInAnnounced && _plan.Queue.Length > 0 && !_run.Run.Rush)
            {
                _lastInAnnounced = true;
                _run.S.Announcer.Earcon(Cue.MenuEnd, Channel.Narrator);
            }
        }

        /// <summary>
        /// Deviation 123: a rush's next batch joins the fight as the last one's queue runs dry, one step up the address. Its
        /// cap, guest side and barrage replace the last batch's; its champion or boss walks in to the stinger.
        /// </summary>
        private void Refill()
        {
            if (_moving) return;
            if (!_moved && Rush.Next(_run.Run.At).Tier > _run.Run.At.Tier)
            {
                if (!_foes.Any(f => f.Alive)) _run.R.Start(Move());   // the field is clear: the fight moves
                return;
            }
            _moved = false;
            _run.Run.At = Rush.Next(_run.Run.At);
            WavePlan next = _run.RushPlan();
            _queue.AddRange(next.Opening.Concat(next.Queue));
            if (_plan.Barrage != BarrageKind.None) _run.S.Stage.StopAll();   // a draw under way; the Stage ticks only while staging
            next.Opening = _plan.Opening;   // OpeningSpawned still counts the first batch's roll call
            _plan = next;
            _phaseTwo = false;
            _stingOwed = _queue.Any(o => o.Champion);
            _barrage.Start(next.Barrage);
            _run.Threats.Rescale();
        }

        // The rung the fight is on (MusicLadder), crossfaded only when the pacer allows.
        private void Music(float dt)
        {
            Player p = PlayerManager.Player;
            var mood = new FightMood
            {
                Alive = _foes.Count(f => f.Alive),
                Queued = _queue.Count + (OpeningSpawned ? 0 : 1) + (_run.Run.Rush ? 1 : 0),   // a rush always has more coming
                Champion = _foes.Any(f => f.Alive && f.Order.Champion),
                Boss = _foes.Any(f => f.Alive && f.Order.Boss != null),
                Health = p.MaxHitPoints > 0 ? (float)p.HitPoints / p.MaxHitPoints : 1f,
                Tier = _run.Run.At.Tier,
            };
            int want = MusicLadder.Level(mood);
            int? level = _pacer.Tick(dt, want);
            if (!level.HasValue) return;
            Cue track = MusicLadder.Track(level.Value, _musicVariant);
            _run.S.Music.Play(track);
            Log.Info("music", "rung " + level.Value + ": " + track + " (" + mood.Alive + " up, " + mood.Queued + " to come, health "
                              + Mathf.RoundToInt(mood.Health * 100f) + "%)");
        }

        // Playtest: "the current ambiences are boring"; "you should walk or rush too as player". Each new tier of a rush,
        // once the field is clear, you run out on your own footsteps while the place crossfades and its reverb comes in
        // at the end; your gear steps up meanwhile (Rush has no camps or shop), heard as the next draw.
        // Deviation 138 (playtest: "you run out and back while the boss is dying, something weird happens there"): the
        // last death is heard first, the run is one leg (the way back is a silent place, as arenas may be small), and the
        // tier's champion heals you as in a normal run, with the second wind's sound.
        private IEnumerator Move()
        {
            _moving = true;
            yield return _run.R.Wait(DeathHeardSeconds);
            // A long last cry holds the speech gate, and the spoils must be heard before they can be picked (Sweep bounds it).
            yield return _run.R.Until(() => !_foes.Any(f => f.Dying) || !_live);
            if (!_live) { _moving = false; yield break; }
            _barrage.Stop();
            _run.S.Stage.StopAll();
            PlayerManager.SwitchControlType(ControlType.Cinema);   // the game's sheath: the field is clear
            _run.Checkpoint();
            Player pl = PlayerManager.Player;
            PlayerAdapter.SetHitPoints(RunRules.Heal(pl.HitPoints, pl.MaxHitPoints, RunRules.ChampionHeal));
            pl.StopHeartbeat();
            _run.S.Announcer.PlayOneShot(_run.S.Catalog.Get(Cue.Replay), Channel.Narrator);
            RunState r = _run.Run;
            Kit up = GearRoller.StepUp(r.Kit, r.WeaponBranch);
            if (_run.S.Loadout.ApplyKit(up)) r.Kit = up;
            PlaceDef next = Places.Pick(Places.All, _run.S.Places.Current, _run.Rng);
            Log.Info("rush", "tier " + (r.At.Tier + 1) + ": the fight moves to the " + next.Id + "; HP " + pl.HitPoints + "; gear " + r.Kit.Weapon + ", " + r.Kit.Armour + ", " + r.Kit.Shield);
            _run.S.Places.Enter(next, false);
            _run.RushSpoils();   // picked on the run; nobody comes before the pick
            Transform p = pl.transform;
            Vector3 home = p.position;
            Quaternion facing = p.rotation;
            var target = new GameObject("VG_Move");
            target.transform.SetParent(_run.S.Arena.Root, false);
            target.transform.position = home + Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized * MoveMeters;
            PlayerAdapter.RunTo(target.transform);
            yield return _run.R.Until(() => !PlayerAdapter.Walking || !_live, MoveLegSeconds);
            _run.S.Places.SwitchRoom();   // the new reverb where the run ends
            PlayerAdapter.StopWalk();
            UnityEngine.Object.Destroy(target);
            if (_live) PlayerAdapter.Place(home, facing);   // before the pick: no waiting out there, where an arena may have hazards
            yield return _run.R.Until(() => AudioMenu.Current == null || !_live);
            if (_live && _run.SaySpellKeys()) yield return _run.R.Until(() => !_run.S.Announcer.Busy || !_live);
            _moving = false;
            if (!_live) yield break;   // quit mid-move: the run's own exit takes the controls
            PlayerManager.SwitchControlType(ControlType.Combat);   // the draw, with the new weapon: the next batch comes
            PlayerAdapter.HoldSwordUntilReleased();
            _moved = true;
        }

        /// <summary>A rush move: this far out (arenas may be small), at most this long, after the last death's fall [G].</summary>
        private const float MoveMeters = 5f, MoveLegSeconds = 4f, DeathHeardSeconds = 2f;

        private void PullUnder()
        {
            _struggle = new Struggle();
            _wasSwinging = true;   // a swing already under way is not a struggle
            _underwater = true;
            AudioAdapter.Underwater(true);
            _run.S.Stage.Play(Bosses.PullUnder(), vital: true);
            Log.Info("wave", _staged.Name + " pulls you under");
        }

        // Each new swing lands on what holds the player; held too long, the game's own damage drowns them.
        private void Struggling(float dt)
        {
            WeaponMelee w = PlayerManager.Player.PlayerWeapon;
            bool swinging = w && w.Swinging;
            if (swinging && !_wasSwinging)
            {
                _struggle.Swing();
                _run.S.Stage.Play(Bosses.HeldHit());
            }
            _wasSwinging = swinging;
            if (_struggle.Free)
            {
                Unmuffle();
                _run.S.Stage.Play(Bosses.Resurface(), vital: true);
                Log.Info("wave", "you break free of " + _staged.Name);
                return;
            }
            for (int due = _struggle.Tick(dt); due > 0 && !PlayerManager.Player.Dead; due--)
            {
                G.PlayerNotifyDamaged.Invoke(PlayerManager.Player, new object[] { Struggle.DrownDamage, false, false });
                Log.Info("wave", "drowning: " + Struggle.DrownDamage + " damage, HP " + PlayerManager.Player.HitPoints);
            }
        }

        private void Unmuffle()
        {
            if (!_underwater) return;
            _underwater = false;
            AudioAdapter.Underwater(false);
        }

        // The dead body's dive, then its swim to the slot the next one surfaces in (Spawn plays the surface).
        private void Dive()
        {
            Transform p = PlayerManager.Player.transform;
            Vector3 from = Flat(_dove.Value - p.position);
            float toBearing = 0f, toDistance = ChampionDistance;
            SlotSpot(ref toBearing, ref toDistance);
            _run.R.Start(PlayBeats(Bosses.Dive(Vector3.SignedAngle(Flat(p.forward), from, Vector3.up), from.magnitude, toBearing, toDistance)));
            _surfaceAt = _run.Clock + Bosses.SurfaceAt;
            Log.Info("wave", _staged.Name + " dives; surfaces " + _slot + " in " + Bosses.SurfaceAt.ToString("0.0") + " s");
        }

        private IEnumerator PlayBeats(Beat[] beats, bool vital = false)
        {
            float t = 0f;
            foreach (Beat b in beats)
            {
                if (b.StartAt > t) yield return _run.R.Wait(b.StartAt - t);
                t = b.StartAt;
                if (_live) _run.S.Stage.Play(b, vital: vital);
            }
        }

        // §1.4b: where the next body comes up, its melee slot, from the player's facing; unchanged when the arena has no such slot.
        private void SlotSpot(ref float bearing, ref float distance)
        {
            float b, d;
            if (!SlotAt(_slot, out b, out d))
            {
                Log.WarnOnce("staged-slot", "wave", "no melee slot " + _slot + ": " + (_staged != null ? _staged.Name + " surfaces" : "a riser comes up")
                                                    + " " + distance.ToString("0") + " m ahead and walks in, unheard");
                return;
            }
            bearing = b;
            distance = d;
        }

        /// <summary>Melee slot <paramref name="slot"/> from the player's facing; false when the arena has no such slot.</summary>
        internal static bool SlotAt(CombatManager.eSlot slot, out float bearing, out float distance)
        {
            Transform t = CombatManager.MeleeSlot(slot), p = PlayerManager.Player.transform;
            Vector3 to = t ? Flat(t.position - p.position) : Vector3.zero;
            bearing = Vector3.SignedAngle(Flat(p.forward), to, Vector3.up);
            distance = to.magnitude;
            return distance >= 0.5f;
        }

        internal static readonly CombatManager.eSlot[] MeleeSlots = { CombatManager.eSlot.Left, CombatManager.eSlot.Center, CombatManager.eSlot.Right };

        // The melee slot nearest a point (where a body fell).
        private static CombatManager.eSlot ClosestSlot(Vector3 at)
        {
            CombatManager.eSlot best = CombatManager.eSlot.None;
            float bestDistance = float.MaxValue;
            foreach (CombatManager.eSlot s in MeleeSlots)
            {
                Transform t = CombatManager.MeleeSlot(s);
                float d = t ? Vector3.Distance(Flat(t.position), Flat(at)) : float.MaxValue;
                if (d < bestDistance) { best = s; bestDistance = d; }
            }
            return best;
        }

        // §1.4b: the body spawned in a slot should hold it; the log says whether it did, a second after it came alive.
        private void LogSlot()
        {
            _slotCheckAt = -1f;
            Foe f = _foes.LastOrDefault(x => x.Alive);
            Transform slot = CombatManager.MeleeSlot(_slot);
            if (f == null || !slot) return;
            Log.Info("wave", f.Name + " after 1 s: claims slot " + f.Enemy.MeleeSlot + ", " + Vector3.Distance(Flat(f.Enemy.transform.position), Flat(slot.position)).ToString("0.0")
                             + " m from " + _slot + ", where it surfaced");
        }

        // DESIGN §10.8: live enemies, no attack and no HP change for 60 s.
        private bool Stalled(float dt)
        {
            float signature = PlayerManager.Player.HitPoints;
            foreach (Foe f in _foes)
                if (f.Alive) signature += EnemyAdapter.HpFraction(f.Enemy);
            bool active = CombatManager.TimeSinceLastAttack < 1f || signature != _hpSignature;
            _hpSignature = signature;
            _stall = active ? 0f : _stall + dt;
            return _stall >= StallSeconds && _foes.Any(f => f.Alive);
        }

        private void Over(bool stalled)
        {
            _live = false;
            _barrage.Stop();
            if (Staging) _run.S.Stage.StopAll();   // the shared Stage is clean for the spoils and the next tier
            Unmuffle();
            Log.Info("wave", (stalled ? "stalled" : "cleared") + " " + _run.Run.At + ": " + _kills + " killed, " + _vanished + " vanished, "
                             + _foes.Count + " spawned, plan " + Total + (Volleying ? "; cleared in the volley, " + _volleyArrows + " arrows loosed" : ""));
            if (stalled)
            {
                int n = _run.S.Spawner.DespawnLive();
                _queue.Clear();
                Log.Warn("wave", "stalled for " + StallSeconds + " s: " + n + " stragglers removed, cleared without the bonus");
            }
            _run.OnWaveOver(stalled);
        }

        /// <summary>Patch 10 on a clone of this wave: the game only sets the next state, so these are the pre-hit states.</summary>
        public void OnEnemyDamaged(BaseEnemy e, bool critical)
        {
            Foe foe = _live ? _foes.FirstOrDefault(f => f.Enemy == e) : null;
            if (foe == null) return;
            if (critical && e.GetTaunting()) _run.OnSkillBonus();   // Showboat
            if (e.GetBlocked()) _run.OnSkillBonus();                 // Riposte
            MayFlee(foe);
        }

        // Deviation 132: a fleeing family's foe (not a champion) rolls once, when a blow leaves it at half HP or less.
        private void MayFlee(Foe f)
        {
            FamilyDef fam = f.Order.Family != null ? Bestiary.ById(f.Order.Family) : null;
            if (fam == null || fam.Flees <= 0f || f.FleeRolled || f.Order.Champion || !f.Alive || EnemyAdapter.HpFraction(f.Enemy) > 0.5f) return;
            f.FleeRolled = true;
            if (_run.Rng.NextFloat() >= fam.Flees || !EnemyAdapter.Escape(f.Enemy)) return;
            f.Fled = true;
            Log.Info("wave", f.Name + " runs off at " + (EnemyAdapter.HpFraction(f.Enemy) * 100f).ToString("0") + "% HP");
        }

        // The escape state holds it still (EnemyAdapter.Escape): it runs straight away from the player until the game removes it.
        private void Flee(float dt)
        {
            Vector3 me = Flat(PlayerManager.Player.transform.position);
            foreach (Foe f in _foes)
            {
                if (!f.Fled || !f.Alive) continue;
                Vector3 away = Flat(f.Enemy.transform.position) - me;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                f.Enemy.transform.position += away.normalized * EnemyAdapter.RunSpeed(f.Enemy) * dt;
            }
        }
    }
}
