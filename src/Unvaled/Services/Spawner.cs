using System;
using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Object = UnityEngine.Object;

namespace Unvaled.Services
{
    /// <summary>
    /// Clones templates into the arena root (ARCHITECTURE §6.5) and keeps them until they are dead and gone.
    /// Owns the per-scene enemy-weapon copies that carry the damage bonus; shared assets are never edited.
    /// </summary>
    internal sealed class Spawner
    {
        public const float DeadVanishSeconds = 10f;

        private readonly ArenaService _arena;
        private readonly List<BaseEnemy> _live = new List<BaseEnemy>();
        private readonly HashSet<BaseEnemy> _unstarted = new HashSet<BaseEnemy>();
        private readonly List<BaseEnemy> _frozen = new List<BaseEnemy>();
        private readonly Dictionary<BaseEnemy, float> _deadSince = new Dictionary<BaseEnemy, float>();
        private readonly Dictionary<string, WeaponMeleeStatsEnemy> _weapons = new Dictionary<string, WeaponMeleeStatsEnemy>();

        public Spawner(ArenaService arena) { _arena = arena; }

        /// <summary>The wave's pressure level (Threats.Reset): the cooldown floor a mod-changed cooldown (Crazed) is clamped to.</summary>
        public PressureLevel Pressure;

        public IReadOnlyList<BaseEnemy> Live
        {
            get
            {
                _live.RemoveAll(e => !e);
                return _live;
            }
        }

        /// <summary>
        /// Spawns at <paramref name="bearing"/> degrees from the player's facing, at the player's height. Tuning is
        /// fixed here (Awake has run, Start has not): authored × order, trait and omen, then Fairness-clamped.
        /// The omen parameter is an addition to §3.2: an omen's knobs apply to every enemy of its wave.
        /// </summary>
        /// <param name="hpOf">The authored HP the order's HpMul applies to (a bestiary beast takes its home enemy's); 0 = the template's.</param>
        public BaseEnemy Spawn(Template t, SpawnOrder o, float bearing, float distance, bool frozen, OmenDef omen = null, int hpOf = 0)
        {
            Transform root = _arena.Root;
            if (!root) throw new InvalidOperationException("no arena root");
            Transform player = PlayerManager.Player.transform;
            Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            Vector3 dir = Quaternion.Euler(0f, bearing, 0f) * forward;
            Vector3 pos = player.position + dir * distance;

            BaseEnemy e = Object.Instantiate(t.Prefab, pos, Quaternion.LookRotation(-dir, Vector3.up), root);
            EnemyAdapter.SetStartingBehaviour(e, frozen ? BaseEnemy.eBehaviour.Cinema : BaseEnemy.eBehaviour.Combat);
            _unstarted.Add(e);
            _live.Add(e);
            if (frozen) _frozen.Add(e);

            EnemyTuning tuning = Tune(t, o, omen, hpOf, Pressure);
            EnemyAdapter.Apply(e, tuning, EnemyAdapter.CoordinatedWait(t, Pressure), WeaponFor(t.Prefab, o.DamageBonus));
            Log.Debug("spawner", t.Key + " " + o.Role + (o.TraitId != null ? "/" + o.TraitId : "") + " at " + bearing.ToString("0") + "°, "
                                 + distance.ToString("0.0") + " m, hp " + tuning.Hp + (frozen ? ", frozen" : ""));
            return e;
        }

        private static EnemyTuning Tune(Template t, SpawnOrder o, OmenDef omen, int hpOf, PressureLevel level)
        {
            EnemyTuning req = t.Authored.Clone();
            req.Hp = Math.Max(1, (int)Math.Round((hpOf > 0 ? hpOf : t.Authored.Hp) * o.HpMul));
            req.HitResist = Math.Max(req.HitResist, o.HitResist);
            // A story beast's own resist (the guardian's 3) is not a home value: the mod's cap applies.
            if (o.Family != null) req.HitResist = Math.Min(req.HitResist, Fairness.MaxHitResist);
            TraitDef trait = o.TraitId != null ? Traits.ById(o.TraitId) : null;
            if (trait != null)
            {
                if ((t.Caps & trait.Requires) == trait.Requires) trait.Apply(req);
                else Log.Warn("spawner", t.Key + " lacks the sounds for trait " + trait.Id + "; spawned without it");
            }
            // Deviation 137: deeper tiers move faster and rest less; Fairness clamps both (wind-ups stay authored).
            if (o.Haste > 1f)
            {
                req.SpeedMul = Math.Max(req.SpeedMul, o.Haste);
                req.CooldownMin /= o.Haste;
                req.CooldownMax /= o.Haste;
            }
            // Only where the omen can be heard (Braggarts: a taunt voice).
            if (omen?.Apply != null && (t.Caps & omen.Requires) == omen.Requires) omen.Apply(req);
            return Fairness.Clamp(t.Authored, req, level);
        }

        private WeaponMeleeStatsEnemy WeaponFor(BaseEnemy prefab, int damageBonus)
        {
            WeaponMeleeStatsEnemy w = prefab.WeaponStats;
            if (damageBonus <= 0 || !w) return null;
            // By instance: a boss template's side-swipe copy keeps its weapon's name (TemplateBank.Capture).
            string key = w.GetInstanceID() + "+" + damageBonus;
            WeaponMeleeStatsEnemy copy;
            if (_weapons.TryGetValue(key, out copy) && copy) return copy;
            copy = Object.Instantiate(w);
            copy.name = w.name;
            copy.baseDamage += damageBonus;
            copy.heavyBaseDamage += damageBonus;
            _weapons[key] = copy;
            return copy;
        }

        /// <summary>The CharacterStart prefix lets a mod clone through exactly once.</summary>
        internal bool ConsumeOwnMarker(BaseEnemy e) => _unstarted.Remove(e);

        /// <summary>Its CharacterStart has run, so a move order given now is not reset by its first ActionIdle.</summary>
        internal bool Started(BaseEnemy e) => !_unstarted.Contains(e);

        /// <summary>Briefing done: the frozen opening group comes alive at once.</summary>
        public void ReleaseAll()
        {
            foreach (BaseEnemy e in _frozen)
            {
                if (!e || e.Dead) continue;
                if (_unstarted.Contains(e)) EnemyAdapter.SetStartingBehaviour(e, BaseEnemy.eBehaviour.Combat);
                else e.SetBehaviour(BaseEnemy.eBehaviour.Combat);
            }
            _frozen.Clear();
        }

        /// <summary>A clone dead for more than 10 s without vanishing is removed, so every wave can end.</summary>
        public void Sweep(float now)
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                BaseEnemy e = _live[i];
                if (!e) { _live.RemoveAt(i); continue; }
                if (!e.Dead) continue;
                float since;
                if (!_deadSince.TryGetValue(e, out since)) { _deadSince[e] = now; continue; }
                if (now - since < DeadVanishSeconds) continue;
                Log.Warn("spawner", e.name + " dead for " + DeadVanishSeconds + " s without vanishing; removed");
                CombatManager.RemoveFromCombat(e);
                Object.Destroy(e.gameObject);
                _deadSince.Remove(e);
                _live.RemoveAt(i);
            }
        }

        /// <summary>The stall watchdog (DESIGN §10.8): every clone still in the arena is removed from combat and destroyed.</summary>
        public int DespawnLive()
        {
            int n = 0;
            foreach (BaseEnemy e in _live)
            {
                if (!e) continue;
                CombatManager.RemoveFromCombat(e, false);
                Object.Destroy(e.gameObject);
                n++;
            }
            _live.Clear();
            _unstarted.Clear();
            _frozen.Clear();
            _deadSince.Clear();
            return n;
        }

        /// <summary>On every load and on revert. Clones die with the scene; the weapon copies do not.</summary>
        public void Clear()
        {
            _live.Clear();
            _unstarted.Clear();
            _frozen.Clear();
            _deadSince.Clear();
            foreach (WeaponMeleeStatsEnemy w in _weapons.Values)
                if (w) Object.Destroy(w);
            _weapons.Clear();
        }
    }
}
