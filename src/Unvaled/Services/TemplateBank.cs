using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>A captured scene enemy, kept inactive in the arena scene and cloned for every spawn.</summary>
    internal sealed class Template
    {
        public string Key;
        public BaseEnemy Prefab;
        public EnemyRole Role;
        public Capability Caps;
        public TelegraphTimes Times;
        /// <summary>Tuning after the arena edits of DESIGN §5.1; Fairness passes these values unclamped.</summary>
        public EnemyTuning Authored;
        /// <summary>Why the template is unusable, or null.</summary>
        public string Rejected;
    }

    /// <summary>
    /// Enemy templates for the current arena. No combat enemy exists as an asset, so templates are clones of the
    /// scene's own enemies, taken before they can join combat (critic C2, §2.2).
    /// </summary>
    internal sealed class TemplateBank
    {
        private static readonly Regex CopySuffix = new Regex(@"\s*\(\d+\)$");

        private readonly Dictionary<string, Template> _byKey = new Dictionary<string, Template>();
        private readonly HashSet<string> _unused = new HashSet<string>();
        private readonly List<Object> _weapons = new List<Object>();   // side-swipe and fireball copies
        private readonly bool _keep;
        private GameObject _holder;

        /// <param name="keep">The bestiary: its holder lives in Init and survives arena loads until <see cref="Destroy"/>.</param>
        public TemplateBank(bool keep = false) { _keep = keep; }

        /// <summary>Set by the run owner before each load: decides each template's role.</summary>
        public ArenaDef Arena { get; set; }

        /// <summary>The bestiary's families (Core Bestiary) with at least one usable template; a staged boss's with every stage's.</summary>
        public ISet<string> Families
        {
            get
            {
                var ids = new HashSet<string>(_byKey.Values.Select(t => Bestiary.ByKey(t.Key)?.Id).Where(id => id != null));
                ids.RemoveWhere(id => Bosses.MissingStages(Bosses.ById(id), _byKey.Keys).Count > 0);
                return ids;
            }
        }

        public ICollection<string> Keys => _byKey.Keys;

        public IReadOnlyList<Template> ForFamily(string id) => _byKey.Values.Where(t => Bestiary.ByKey(t.Key)?.Id == id).ToList();

        /// <summary>Templates start frozen (Cinema) when the roll call is on.</summary>
        public bool Frozen { get; set; }

        /// <summary>Gameplay.SideSwipes: side swipers (Core Bosses.SideSwiper) get a swing sound for their swipe.</summary>
        public bool SideSwipes { get; set; }

        /// <summary>MILESTONE-4 §2: the persistent cast a fire caster's fireball draws with (the bestiary's; Cue.FireCast).</summary>
        public SoundEvent CastSound { get; set; }

        public IEnumerable<Template> All => _byKey.Values;

        public ISet<EnemyRole> Roles => new HashSet<EnemyRole>(_byKey.Values.Select(t => t.Role));

        public IReadOnlyList<Template> ForRole(EnemyRole r) => _byKey.Values.Where(t => t.Role == r).ToList();

        public static string KeyOf(BaseEnemy e)
        {
            string name = CopySuffix.Replace(e.gameObject.name, "");
            WeaponMeleeStatsEnemy w = e.WeaponStats;
            return name + "|" + (w ? w.name : "-") + "|" + (e.armourSet ? e.armourSet.name : "-");
        }

        /// <summary>
        /// From the CharacterStart prefix: clone under the inactive holder (no Awake), dedupe by key, validate.
        /// The caller destroys the original.
        /// </summary>
        internal void Capture(BaseEnemy original)
        {
            string key = KeyOf(original);
            if (_byKey.ContainsKey(key) || _unused.Contains(key)) return;

            FamilyDef family = _keep ? Bestiary.ByKey(key) : null;
            EnemyRole? role = _keep ? (family != null ? (family.Ranged ? EnemyRole.Ranged : EnemyRole.Basic) : (EnemyRole?)null) : Arena?.RoleFor(key);
            if (role == null)
            {
                _unused.Add(key);
                Log.Info("templates", "unused (no role rule): " + key);
                return;
            }

            if (!_holder)
            {
                _holder = new GameObject(_keep ? "VG_Bestiary" : "VG_Templates");
                _holder.SetActive(false);
                // The bestiary outlives its source scene and every arena: Init is never unloaded (critic §2.1).
                SceneManager.MoveGameObjectToScene(_holder, _keep ? SceneManager.GetSceneByName("Init") : original.gameObject.scene);
            }
            GameObject copy = Object.Instantiate(original.gameObject, _holder.transform);
            // Full size, as every other enemy is: the ferry's pirates are a third (their boat holds them closer) and the
            // Fin casters a half, and a third-size sword never reaches the player from a melee slot (playtest).
            copy.transform.localScale = Vector3.one;
            // Instantiate keeps the source's activeSelf, and scenes stage enemies inactive until an event wakes
            // them: such a template would clone inert. The inactive holder alone keeps the template from waking.
            copy.SetActive(true);
            copy.name = CopySuffix.Replace(original.gameObject.name, "");
            BaseEnemy e = copy.GetComponent<BaseEnemy>();

            // MILESTONE-3 §1.4a, before MakeArenaTemplate so a filled swing keeps the swipe and Inspect times it.
            string unfilled = null;
            if (SideSwipes && Bosses.SideSwiper(key))
            {
                WeaponMeleeStatsEnemy filled = EnemyAdapter.FillSideSwipeSwing(e, out unfilled);
                if (filled) _weapons.Add(filled);
                if (filled) EnemyAdapter.SlowSideSwipe(e);   // before Inspect, so its times log the raised wind-up
            }

            // Edit first, then inspect, so Authored is the arena baseline the clones start from.
            string note = EnemyAdapter.MakeArenaTemplate(e, Frozen);
            // MILESTONE-4 Slice 6: before Inspect, so its clones spawn out of reach: archers the story scripts (46's bandits) shoot.
            if (!_keep && role == EnemyRole.Ranged && Arena != null && Arena.RangedShots > 0)
            {
                string shots = EnemyAdapter.GiveShots(e, Arena.RangedShots);
                if (shots != null) note = note != null ? note + ", " + shots : shots;
            }
            // MILESTONE-4 §2: before Inspect, which reads its casts as authored, so its clones spawn out of reach (WaveRunner).
            // Deviation 132: an archer family (89's) gets the shots the sneak never scripted, as 46's bandit archer does.
            if (family != null && family.Ranged && !family.Caster)
            {
                string shots = EnemyAdapter.GiveShots(e, 2);
                if (shots != null) note = note != null ? note + ", " + shots : shots;
            }
            if (family != null && family.Caster)
            {
                string caster;
                WeaponRangedStats fireball = EnemyAdapter.MakeCaster(e, CastSound, Bestiary.CasterCasts, out caster);
                if (fireball) _weapons.Add(fireball);
                note = note != null ? note + ", " + caster : caster;
            }
            // MILESTONE-4 §3a: also before Inspect, so its Times (and the gap between its attacks) hold the raised wind-up.
            if (family != null && family.Elusive)
            {
                string elusive = EnemyAdapter.MakeElusive(e);
                note = note != null ? note + ", " + elusive : elusive;
            }
            Template t = EnemyAdapter.Inspect(e, key);
            if (t.Rejected == null && family != null && family.Elusive) t.Rejected = EnemyAdapter.SilentProblem(e);
            string boss = BossOf(key);
            if (t.Rejected != null)
            {
                _unused.Add(key);
                Object.Destroy(copy);
                Log.Info("templates", "rejected " + key + ": " + t.Rejected);
                if (boss != null) Log.Warn("boss", boss + " template rejected, so it cannot be fought: " + key + ": " + t.Rejected);
                return;
            }
            t.Role = role.Value;
            _byKey[key] = t;
            Log.Info("templates", "accepted " + key + " (" + Phrases.EnemyName(key, t.Role) + ") as " + t.Role + " (" + t.Caps + ")"
                + (note != null ? ", " + note : ""));
            Log.Info("templates", key + " " + EnemyAdapter.Blade(e));   // diagnostic: pirates' swings never land
            if (boss == null) return;
            // Said after MakeArenaTemplate and Inspect: a filled swing can still be switched off there.
            string swipes = t.Times.PreSideSwipe > 0f ? "side swipes on, side-swipe wind-up " + t.Times.PreSideSwipe.ToString("0.0") + " s"
                : !Bosses.SideSwiper(key) ? note
                : !SideSwipes ? "side swipes off (Gameplay.SideSwipes is false)"
                : unfilled != null ? "side swipes not filled: " + unfilled : note;
            Log.Info("boss", boss + " template accepted: " + key + ", hp " + t.Authored.Hp + ", wind-up " + t.Times.PreAttack.ToString("0.0") + " s"
                + (swipes != null ? ", " + swipes : ""));
        }

        // The boss a template is fought as (a boss family, or the Pit's General), for the "boss" log lines; null otherwise.
        private static string BossOf(string key)
        {
            BossDef b = Bosses.ById(Bestiary.ByKey(key)?.Id);
            if (b != null) return b.Name;
            return Bosses.SideSwiper(key) ? "the General" : null;
        }

        /// <summary>
        /// From the OnLevelLoaded postfix: enemies inactive at load never ran Start, so the prefix never saw them.
        /// Capture each and destroy it; the arena holds nothing but the mod's clones.
        /// </summary>
        internal int CaptureNeverStarted(Scene arena)
        {
            int n = 0;
            foreach (BaseEnemy e in SceneAdapter.All<BaseEnemy>(arena).ToList())
            {
                // Active ones went through the CharacterStart prefix already (or are the mod's clones).
                if (e.gameObject.activeInHierarchy) continue;
                if (_holder && e.transform.IsChildOf(_holder.transform)) continue;
                Capture(e);
                Object.Destroy(e.gameObject);
                n++;
            }
            return n;
        }

        /// <summary>Drops references on every load; the templates themselves die with their scene.</summary>
        public void Clear()
        {
            _byKey.Clear();
            _unused.Clear();
            _holder = null;
            // Called with the scene's clones gone (as Spawner.Clear's weapon copies), or by Destroy for the bestiary.
            foreach (Object w in _weapons)
                if (w) Object.Destroy(w);
            _weapons.Clear();
        }

        /// <summary>The bestiary at the run's end: its holder is not in any arena, so nothing else would clean it.</summary>
        public void Destroy()
        {
            if (_holder) Object.Destroy(_holder);
            Clear();
        }

        /// <summary>
        /// After the source scene is unloaded (NEXT-MILESTONE §1.6.4): a template whose gear or sound sets went with the
        /// scene is dropped, so a wave can never spawn a silent or broken clone.
        /// </summary>
        public void Revalidate()
        {
            foreach (Template t in _byKey.Values.ToList())
            {
                string why = !t.Prefab ? "template destroyed" : EnemyAdapter.Inspect(t.Prefab, t.Key).Rejected
                             ?? (Bestiary.ByKey(t.Key)?.Elusive == true ? EnemyAdapter.SilentProblem(t.Prefab) : null);
                if (why == null) continue;
                _byKey.Remove(t.Key);
                Log.Warn("templates", "bestiary dropped " + t.Key + " after its scene unloaded: " + why);
            }
        }
    }
}
