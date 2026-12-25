using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Services;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    /// <summary>Enemy templates and clones: what they can do, how they are tuned, and whether they threaten.</summary>
    internal static class EnemyAdapter
    {
        private const int MinDeathSounds = 5;   // drops[] and Deaths[] are indexed by LocationType (5 values)
        private const int MaxHp = 500;
        private const float MaxCooldown = 100f;

        /// <summary>Reads a template's sounds, telegraph timings and tuning, and decides whether it is usable.</summary>
        public static Template Inspect(BaseEnemy t, string key)
        {
            var tpl = new Template { Key = key, Prefab = t };
            WeaponMeleeStatsEnemy weapon = t.WeaponStats;
            WeaponRangedStats ranged = RangedStats(t);
            Armour armour = t.armourSet;
            VoiceSet voice = Voice(t);
            int combos = ((Array)G.EnemyComboPatterns.GetValue(t))?.Length ?? 0;

            tpl.Rejected = Reject(t, weapon, armour, voice, combos > 0);
            if (tpl.Rejected != null) return tpl;
            // An unwarned or silent side swipe is switched off by MakeArenaTemplate, so it is not an attack kind here.
            bool sideSwipes = G.Get<float>(G.EnemySideSwipeChance, t) > 0f && SideSwipeProblem(t) == null;

            Capability c = Capability.None;
            if (weapon.parry) c |= Capability.Parry;
            if (voice.counterAttack) c |= Capability.CounterVoice;
            if (voice.charge && voice.chargeAudioLength > 0f) c |= Capability.ChargeVoice;
            if (armour.MeleeImpacts != null && armour.MeleeImpacts.Any(s => s)) c |= Capability.ArmourImpacts;
            if (armour.changePosition && Traits.PhantomSafe(armour.changePosition.name)) c |= Capability.ChangePosition;
            if (combos > 0) c |= Capability.ComboPatterns;
            if (armour.fastPreAttack) c |= Capability.FastPreAttack;
            if (voice.preComboAttack) c |= Capability.PreComboVoice;
            if (voice.taunt) c |= Capability.TauntVoice;
            if (voice.found) c |= Capability.FoundVoice;
            if (voice.discover) c |= Capability.DiscoverVoice;
            if (ranged) c |= Capability.RangedStats;
            if (armour.sideSwipePreAttack) c |= Capability.SideSwipeSounds;
            tpl.Caps = c;

            tpl.Times = new TelegraphTimes
            {
                PreAttack = G.Get<float>(G.EnemyPreAttackTime, t),
                // Unused attack kinds keep their 2 s defaults; counting them would stretch every gap for nothing.
                PreCombo = combos > 0 ? G.Get<float>(G.EnemyPreComboAttackTime, t) : 0f,
                PreSideSwipe = sideSwipes ? G.Get<float>(G.EnemyPreSideSwipeTime, t) : 0f,
                MaxSwing = MaxSwing(weapon, combos > 0, sideSwipes),
                AuthoredCoordinatedWait = G.Get<float>(G.EnemyCoordinatedWait, t),
            };

            MinMaxInt rangedFirst = G.Get<MinMaxInt>(G.EnemyRangedBeforeMelee, t);
            MinMaxFloat cooldown = G.Get<MinMaxFloat>(G.EnemyMeleeAttackCooldown, t);
            tpl.Authored = new EnemyTuning
            {
                Hp = G.Get<int>(G.EnemyStartingHitPoints, t),
                HitResist = G.Get<int>(G.EnemyHitResistCount, t),
                MaxTaunts = t.maxTauntCount,
                RangedBeforeMeleeMin = rangedFirst.Min,
                RangedBeforeMeleeMax = rangedFirst.Max,
                BlockChance = G.Get<float>(G.EnemyBlockChance, t),
                CounterChance = G.Get<float>(G.EnemyCounterChance, t),
                TauntChance = t.tauntChance,
                ChargeIn = t.chargeInChance,
                ComboChance = G.Get<float>(G.EnemyComboPickerChance, t),
                ChargeThrow = G.Get<float>(G.EnemyChargeThrowChance, t),
                CooldownMin = cooldown.Min,
                CooldownMax = cooldown.Max,
                PostBlock = t.postBlockDuration,
                Teleport = G.Get<bool>(G.EnemyTeleportChangePosition, t),
            };
            return tpl;
        }

        private static string Reject(BaseEnemy t, WeaponMeleeStatsEnemy weapon, Armour armour, VoiceSet voice, bool combos)
        {
            if (t is Uncle) return "Uncle class (tutorial logic)";
            if (!weapon) return "no melee weapon";
            if (!armour) return "no armour";
            if (!voice) return "no voice set";
            if (!t.MovementSet) return "no movement set";
            if (weapon.drops == null || weapon.drops.Length < MinDeathSounds) return "weapon drops[] < " + MinDeathSounds + " (death would throw every frame)";
            if (t.MovementSet.Deaths == null || t.MovementSet.Deaths.Length < MinDeathSounds) return "MovementSet.Deaths < " + MinDeathSounds;
            // BaseEnemy PreAttack.EnterState plays armour slowPreAttack + voice preAttack (single) or armour fastPreAttack
            // + voice preComboAttack (combo). Humans warn with the armour, beasts with the voice; either one is audible.
            if (!armour.slowPreAttack && !voice.preAttack) return "missing wind-up sound (single)";
            if (combos && !armour.fastPreAttack && !voice.preComboAttack) return "missing wind-up sound (combo)";
            if (!Swing(weapon, BaseEnemy.AttackTypes.Single)
                || (combos && !Swing(weapon, BaseEnemy.AttackTypes.Combo))) return "missing swing sound";
            if (IsFake(weapon.name) || IsFake(armour.name)) return "training/flee gear (" + weapon.name + ", " + armour.name + ")";
            if (G.Get<int>(G.EnemyStartingHitPoints, t) > MaxHp) return "HP > " + MaxHp;
            if (G.Get<MinMaxFloat>(G.EnemyMeleeAttackCooldown, t).Max > MaxCooldown) return "attack cooldown > " + MaxCooldown;
            return null;
        }

        /// <summary>
        /// Why an authored side swipe would be unfair, or null when it is fine or not authored. Each swipe plays armour
        /// sideSwipePreAttack + voice preSideSwipeAttack, then the BossCombo swing sound (BaseEnemy BossCombo state).
        /// </summary>
        public static string SideSwipeProblem(BaseEnemy t)
        {
            if (G.Get<float>(G.EnemySideSwipeChance, t) <= 0f) return null;
            WeaponMeleeStatsEnemy weapon = t.WeaponStats;
            Armour armour = t.armourSet;
            VoiceSet voice = Voice(t);
            if (!weapon || !armour || !voice) return null;   // Reject refuses the whole template
            if (!armour.sideSwipePreAttack && !voice.preSideSwipeAttack) return "no side-swipe wind-up";
            if (!Swing(weapon, BaseEnemy.AttackTypes.BossCombo)) return "silent side-swipe swing";
            return null;
        }

        /// <summary>
        /// MILESTONE-3 §1.4a: the General's and the Guardian's BossCombo swing slot is empty, so their swipes are silent.
        /// The template gets a copy of its weapon with that slot holding the Single swing, and SideSwipeProblem then
        /// accepts it; the shared asset is never edited. Returns the copy for the caller to destroy, or null with why.
        /// </summary>
        public static WeaponMeleeStatsEnemy FillSideSwipeSwing(BaseEnemy t, out string why)
        {
            WeaponMeleeStatsEnemy w = t.WeaponStats;
            int slot = (int)BaseEnemy.AttackTypes.BossCombo;
            why = G.Get<float>(G.EnemySideSwipeChance, t) <= 0f ? "no authored side swipe"
                : !w ? "no melee weapon"
                : Swing(w, BaseEnemy.AttackTypes.BossCombo) ? "its side-swipe swing already has a sound"
                : !Swing(w, BaseEnemy.AttackTypes.Single) || slot >= w._swingSounds.Length ? "no single swing to copy"
                : null;
            if (why != null) return null;
            WeaponMeleeStatsEnemy copy = UnityEngine.Object.Instantiate(w);
            copy.name = w.name;   // the template key and the hit log keep naming the weapon
            copy._swingSounds[slot] = w._swingSounds[(int)BaseEnemy.AttackTypes.Single];
            G.Set(G.EnemyWeaponStats, t, copy);
            return copy;
        }

        /// <summary>Its thrown weapon's stats (BaseEnemy._weaponRangedStats), or null.</summary>
        public static WeaponRangedStats RangedStats(BaseEnemy e) => G.Get<WeaponRangedStats>(G.EnemyWeaponRangedStats, e);

        /// <summary>
        /// MILESTONE-4 §2: a story cast emitter (88's FireAttack) made a caster. It casts <paramref name="casts"/> times
        /// from where it stands, then walks in. Its fireball becomes a copy (the shared asset is never edited) that never crits.
        /// Character.ProcessHit crits when a roll is under the target armour's takeCriticalChance plus the weapon's modifier:
        /// Weapon_FireBall_Shaman's 1.0 crits every hit, and a modifier of 0 still leaves the player's armour (0.70 for the
        /// starting clothes), each crit 3 x (int)(3 x the difficulty's enemy-crit factor), 18 on Hard. -1 cancels any armour. With
        /// <paramref name="cast"/> as its Draw unless that is its Draw already, so its wind-up is a persistent sound.
        /// Returns the copy for the caller to destroy, or null with why; <paramref name="note"/> names its sounds for the log.
        /// </summary>
        public static WeaponRangedStats MakeCaster(BaseEnemy t, SoundEvent cast, int casts, out string note)
        {
            WeaponRangedStats w = RangedStats(t);
            if (!w)
            {
                note = "no ranged stats: not a caster";
                return null;
            }
            WeaponRangedStats copy = UnityEngine.Object.Instantiate(w);
            copy.name = w.name;
            copy.critChanceModifier = copy.heavyCritChanceModifier = NeverCrit;
            string draw = Name(w.Draw);
            if (cast && draw != cast.name) copy.Draw = cast;
            G.Set(G.EnemyWeaponRangedStats, t, copy);
            G.Set(G.EnemyRangedBeforeMelee, t, new MinMaxInt(casts, casts));
            note = "caster: " + casts + " casts, draw " + draw + (copy.Draw != w.Draw ? " (replaced by " + Name(copy.Draw) + ")" : "")
                   + ", fire " + Name(w.Fire) + ", flight " + Name(w.Flight) + ", impact " + Name(w.fireWeaponImpact)
                   + ", speed " + w.Speed.ToString("0.0") + ", crit modifier " + w.critChanceModifier.ToString("0.0") + " -> " + NeverCrit.ToString("0");
            return copy;
        }

        // Below any armour's takeCriticalChance (the player's are 0.05 to 0.70): ProcessHit's roll is never under the sum.
        private const float NeverCrit = -1f;

        /// <summary>
        /// MILESTONE-4 Slice 6: an archer whose story shots are scripted (rangedAttacksBeforeMoveToMelee 0) shoots
        /// <paramref name="shots"/> times before it walks in. Raised, never lowered; a bow that always misses stays silent
        /// (MakeArenaTemplate). Returns a note for the log, or null when nothing changed.
        /// </summary>
        public static string GiveShots(BaseEnemy t, int shots)
        {
            MinMaxInt now = G.Get<MinMaxInt>(G.EnemyRangedBeforeMelee, t);
            if (!RangedStats(t) || t.rangeHitChance <= 0f || now.Max >= shots) return null;
            G.Set(G.EnemyRangedBeforeMelee, t, new MinMaxInt(shots, shots));
            return "shots " + now.Min + "-" + now.Max + " -> " + shots;
        }

        /// <summary>
        /// MILESTONE-4 §3a: an elusive template (the shade) gets its single and combo wind-ups raised to
        /// <see cref="Fairness.MinElusiveWindUp"/> (never lowered). Returns a note naming the sounds that place it, for the log.
        /// </summary>
        /// <summary>A side swiper's swipe wind-up raised to <see cref="Fairness.MinSideSwipeWindUp"/>; returns the old value.</summary>
        public static float SlowSideSwipe(BaseEnemy t)
        {
            float was = G.Get<float>(G.EnemyPreSideSwipeTime, t);
            G.Set(G.EnemyPreSideSwipeTime, t, Fairness.SideSwipeWindUp(was));
            return was;
        }

        public static string MakeElusive(BaseEnemy t)
        {
            float single = G.Get<float>(G.EnemyPreAttackTime, t), combo = G.Get<float>(G.EnemyPreComboAttackTime, t);
            G.Set(G.EnemyPreAttackTime, t, Fairness.ElusiveWindUp(single));
            G.Set(G.EnemyPreComboAttackTime, t, Fairness.ElusiveWindUp(combo));
            VoiceSet voice = Voice(t);
            Armour armour = t.armourSet;
            return "elusive: wind-up " + single.ToString("0.0") + " -> " + Fairness.ElusiveWindUp(single).ToString("0.0")
                   + " s, combo " + combo.ToString("0.0") + " -> " + Fairness.ElusiveWindUp(combo).ToString("0.0")
                   + " s, breathing " + Name(voice ? voice.breathingIdle : null) + ", steps " + Name(armour ? armour.WalkBase : null)
                   + ", idle " + Name(armour ? armour.idle : null) + ", slot change " + Name(armour ? armour.changePosition : null);
        }

        /// <summary>
        /// Why an elusive template could go unheard, or null. It is untouchable while it idles or moves, so the campaign keeps
        /// it placed by sound alone: its breathing voice (BaseEnemy.CharacterUpdate plays VoiceSet.breathingIdle whenever no
        /// other line does) and its steps as it walks in (Armour.WalkBase; the shade's MovementSet arrays are empty).
        /// </summary>
        public static string SilentProblem(BaseEnemy t)
        {
            VoiceSet voice = Voice(t);
            if (!voice || !voice.breathingIdle) return "no breathing voice: unheard while it waits";
            if (!t.armourSet || !t.armourSet.WalkBase) return "no step sound: unheard while it walks in";
            return null;
        }

        private static string Name(SoundEvent s) => s ? s.name : "none";

        private static bool IsFake(string n) => n.IndexOf("_NO_DAMAGE", StringComparison.Ordinal) >= 0 || n.IndexOf("_FLEE", StringComparison.Ordinal) >= 0;

        private static bool Swing(WeaponMeleeStatsEnemy w, BaseEnemy.AttackTypes a)
        {
            int i = (int)a;
            return w._swingSounds != null && i < w._swingSounds.Length && w._swingSounds[i];
        }

        private static float MaxSwing(WeaponMeleeStatsEnemy w, bool combos, bool sideSwipes)
        {
            float max = 0f;
            foreach (BaseEnemy.AttackTypes a in Enum.GetValues(typeof(BaseEnemy.AttackTypes)))
            {
                if ((a == BaseEnemy.AttackTypes.Combo && !combos) || (a == BaseEnemy.AttackTypes.BossCombo && !sideSwipes)) continue;
                int i = (int)a;
                if (w._swingDurations != null && i < w._swingDurations.Length) max = Math.Max(max, w._swingDurations[i]);
            }
            return max;
        }

        private static VoiceSet Voice(BaseEnemy t)
        {
            VoiceSet[] sets = G.Get<VoiceSet[]>(G.EnemyVoiceSets, t);
            if (sets == null || sets.Length == 0) return null;
            try { return t.VoiceSet; }
            catch (IndexOutOfRangeException) { return null; }
        }

        /// <summary>DESIGN §5.1, applied once to a captured template; every clone inherits it. Returns a note to log, or null.</summary>
        public static string MakeArenaTemplate(BaseEnemy t, bool frozen)
        {
            G.Set(G.EnemyMeleeRegion, t, CombatManager.eSlot.None);
            G.Set(G.EnemyWaitForClosestSpot, t, false);
            t.Squad = null;
            SetStartingBehaviour(t, frozen ? BaseEnemy.eBehaviour.Cinema : BaseEnemy.eBehaviour.Combat);
            // A bow that always misses only wastes the shared 8 arrows and adds noise.
            if (t.rangeHitChance <= 0f) G.Set(G.EnemyRangedBeforeMelee, t, new MinMaxInt(0, 0));
            if (!G.Get<WeaponRangedStats>(G.EnemyWeaponRangedStats, t)) G.Set(G.EnemyChargeThrowChance, t, 0f);
            // Not a reject: the rest of the enemy warns fine, so only the attack kind without a warning goes.
            string swipe = SideSwipeProblem(t);
            if (swipe == null) return null;
            G.Set(G.EnemySideSwipeChance, t, 0f);
            return "side swipes off (" + swipe + ")";
        }

        /// <summary>Per-clone tuning. Must run after Instantiate and before Start, which reads these values.</summary>
        public static void Apply(BaseEnemy clone, EnemyTuning tuning, float coordinatedWait, WeaponMeleeStatsEnemy weapon)
        {
            G.Set(G.EnemyStartingHitPoints, clone, tuning.Hp);
            G.Set(G.EnemyHitResistCount, clone, tuning.HitResist);
            clone.maxTauntCount = tuning.MaxTaunts;
            G.Set(G.EnemyRangedBeforeMelee, clone, new MinMaxInt(tuning.RangedBeforeMeleeMin, tuning.RangedBeforeMeleeMax));
            G.Set(G.EnemyBlockChance, clone, tuning.BlockChance);
            G.Set(G.EnemyCounterChance, clone, tuning.CounterChance);
            clone.tauntChance = tuning.TauntChance;
            clone.chargeInChance = tuning.ChargeIn;
            G.Set(G.EnemyComboPickerChance, clone, tuning.ComboChance);
            G.Set(G.EnemyChargeThrowChance, clone, tuning.ChargeThrow);
            G.Set(G.EnemyMeleeAttackCooldown, clone, new MinMaxFloat(tuning.CooldownMin, tuning.CooldownMax));
            clone.postBlockDuration = tuning.PostBlock;
            G.Set(G.EnemyTeleportChangePosition, clone, tuning.Teleport);
            if (tuning.SpeedMul != 1f)
            {
                // A new array: the clone must not share (and scale) the template's.
                float[] speeds = (float[])G.Get<float[]>(G.EnemyMoveSpeeds, clone).Clone();
                for (int i = 0; i < speeds.Length; i++) speeds[i] *= tuning.SpeedMul;
                G.Set(G.EnemyMoveSpeeds, clone, speeds);
            }
            // Fixed at spawn: a mid-run difficulty change must not shrink the gap between telegraphs.
            G.Set(G.EnemyCoordinatedWait, clone, coordinatedWait);
            G.Set(G.EnemyCoordinatedIgnoreDifficulty, clone, true);
            if (weapon) G.Set(G.EnemyWeaponStats, clone, weapon);
        }

        /// <summary>DESIGN §10.2 with the live difficulty multiplier (unless the template ignores difficulty).</summary>
        public static float CoordinatedWait(Template t, PressureLevel level = PressureLevel.Learning)
        {
            float mul = G.Get<bool>(G.EnemyCoordinatedIgnoreDifficulty, t.Prefab) ? 1f : CombatManager.DifficultyModifierCoordinatedAttackTime;
            return Fairness.CoordinatedWait(t.Times, mul, level);
        }

        public static void SetStartingBehaviour(BaseEnemy e, BaseEnemy.eBehaviour b) => G.Set(G.EnemyStartingBehaviour, e, b);

        /// <summary>
        /// MILESTONE-4 Slice 7, the Sleeping camp: the campaign's stealth squad over fresh clones (before their Start). Each
        /// starts Unaware in it, so the game plays their camp idle voices, wakes them on a hit, a close arrow or the player
        /// too near, has one search, then all rush (Squad.NotifySquadMembers). The members are set whole: a new Squad's
        /// array is empty, and AddNewEnemyToSquad writes one enemy into every free entry. The caller destroys its object.
        /// </summary>
        public static Squad MakeSquad(System.Collections.Generic.IEnumerable<BaseEnemy> members)
        {
            EnemySoldier[] soldiers = members.OfType<EnemySoldier>().ToArray();
            var holder = new GameObject("VG_SleepingCamp");
            Squad squad = holder.AddComponent<Squad>();
            G.Set(G.SquadMembers, squad, soldiers);
            foreach (EnemySoldier e in soldiers)
            {
                e.Squad = squad;
                SetStartingBehaviour(e, BaseEnemy.eBehaviour.Unaware);
            }
            return squad;
        }

        /// <summary>
        /// Walks a started enemy to <paramref name="pos"/> with its own steps, as the game's EventMoveEnemy does; a
        /// frozen (Cinema) clone makes no decisions of its own, so it idles there until released.
        /// </summary>
        public static void WalkTo(BaseEnemy e, Vector3 pos) => e.ActionMoveToPos(pos, Character.eMoveType.Walk);

        /// <summary>Runs to a point, holding no melee slot.</summary>
        public static void RunTo(BaseEnemy e, Vector3 pos) => e.ActionMoveToPos(pos, Character.eMoveType.Run);

        /// <summary>What EnemyStateIdle does when its charge roll fails: walk to the melee slot it picked.</summary>
        public static void WalkToSlot(BaseEnemy e, CombatManager.eSlot slot) => e.ActionMoveToPos(slot, Character.eMoveType.Walk);

        public static bool Walking(BaseEnemy e) => e && e.GetMoving();

        /// <summary>EnemyStateIdle plays its weapon draw each time it takes a slot; off while a charge is held back.</summary>
        public static void PlayDraw(BaseEnemy e, bool on) => G.Set(G.EnemyPlayWeaponDraw, e, on);

        /// <summary>
        /// Metres a charge must run for EnemyStateCharge to keep it: its scream, and with a throw the throw and its wait
        /// before that, must fit the run (shorter, and the game walks it in silently). 0 when its voice set is unreadable.
        /// </summary>
        public static float ChargeRun(BaseEnemy e, bool withThrow)
        {
            VoiceSet v;
            try { v = e.VoiceSet; } catch (Exception) { return 0f; }
            if (!v) return 0f;
            float seconds = v.chargeAudioLength + G.Get<float>(G.EnemyChargeAudioOffset, e);
            if (withThrow) seconds += v.chargeThrowAudioLength + G.Get<float>(G.EnemyChargeThrowOffset, e);
            float[] speeds = G.Get<float[]>(G.EnemyMoveSpeeds, e);
            int run = (int)Character.eMoveType.Run;
            return seconds * (speeds != null && speeds.Length > run ? speeds[run] : 2f);
        }

        /// <summary>Gives up its melee slot; only for a dying enemy, which the game lets hold it until its body is gone.</summary>
        public static void LeaveSlot(BaseEnemy e) => G.EnemyMeleeSlotSetter.Invoke(e, new object[] { CombatManager.eSlot.None });

        /// <summary>Seconds until a charge from where it stands to <paramref name="slot"/> has struck: the run, then its weapon's swing.</summary>
        public static float ChargeSeconds(BaseEnemy e, CombatManager.eSlot slot) =>
            Vector3.Distance(e.transform.position, CombatManager.MeleeSlot(slot).position) / Mathf.Max(0.1f, RunSpeed(e))
            + (e.WeaponStats ? e.WeaponStats.SwingDuration(BaseEnemy.AttackTypes.Single) : 0f);

        /// <summary>Its run speed in m/s (BaseEnemy._moveSpeeds[Run]); 2 when the array is too short.</summary>
        public static float RunSpeed(BaseEnemy e)
        {
            float[] speeds = G.Get<float[]>(G.EnemyMoveSpeeds, e);
            int run = (int)Character.eMoveType.Run;
            return speeds != null && speeds.Length > run ? speeds[run] : 2f;
        }

        /// <summary>
        /// Deviation 132: the game's own escape (EnemyStateEscape: its armour's escape voice, no more attacks, and after
        /// _escapeTime it leaves combat unkilled and is destroyed); the story calls it only from unaware states. The state
        /// moves it at _moveSpeeds[Silent] in its own local frame, which can carry it toward the player, so that speed is
        /// made 0 (the default array has no Silent slot at all) and the caller moves it away. False: the handle is missing.
        /// </summary>
        public static bool Escape(BaseEnemy e)
        {
            if (G.EnemyActionEscape == null || G.EnemyMoveSpeeds == null) return false;
            float[] speeds = G.Get<float[]>(G.EnemyMoveSpeeds, e) ?? new float[0];
            int silent = (int)Character.eMoveType.Silent;
            float[] own = new float[Math.Max(speeds.Length, silent + 1)];
            Array.Copy(speeds, own, speeds.Length);
            own[silent] = 0f;
            G.Set(G.EnemyMoveSpeeds, e, own);
            G.EnemyActionEscape.Invoke(e, null);
            return true;
        }

        /// <summary>Its walk speed in m/s (BaseEnemy._moveSpeeds[Walk]); 0 when the array is too short.</summary>
        public static float WalkSpeed(BaseEnemy e)
        {
            float[] speeds = G.Get<float[]>(G.EnemyMoveSpeeds, e);
            int walk = (int)Character.eMoveType.Walk;
            return speeds != null && speeds.Length > walk ? speeds[walk] : 0f;
        }

        /// <summary>
        /// Deviation 82: its throws before melee counted as spent (BaseEnemy.rangedAttackCount, compared in
        /// EnemyStateIdle and never reset), so it walks in at once instead of throwing first, and never throws later.
        /// </summary>
        public static void SpendThrows(BaseEnemy e) => G.Set(G.EnemyRangedDone, e, int.MaxValue / 2);

        /// <summary>Deviation 84: no throws of either kind from now: its ranged phase spent, and no charge rolls a throw (_chargeThrowChance).</summary>
        public static void StopThrowing(BaseEnemy e)
        {
            SpendThrows(e);
            StopChargeThrows(e);
        }

        /// <summary>No charge rolls a throw any more; its ranged phase (throws from out of reach) is untouched.</summary>
        public static void StopChargeThrows(BaseEnemy e) => G.Set(G.EnemyChargeThrowChance, e, 0f);

        /// <summary>A walk cut short (skip): put it at the walk's end; its MoveToPos state then ends there.</summary>
        public static void Place(BaseEnemy e, Vector3 pos) => e.Teleport(pos, e.transform.rotation);

        /// <summary>The champion's phase 2 (DESIGN §6): more light hits shrugged off during a wind-up, never above the bound.</summary>
        public static void AddHitResist(BaseEnemy e, int add)
        {
            int now = G.Get<int>(G.EnemyHitResistCount, e);
            G.Set(G.EnemyHitResistCount, e, Math.Min(now + add, Math.Max(now, Fairness.MaxHitResist)));
        }

        /// <summary>Winding up, swinging, charging or countering: the moments the mod must stay quiet.</summary>
        public static bool IsThreatening(BaseEnemy e)
        {
            return e && !e.Dead && (e.GetPreAttack() || e.GetAttacking() || e.GetCharging() || StateIs(G.EnemyState, e, G.EnemyStateCounter));
        }

        /// <summary>In RangedAttack: its Draw sound plays and the throw leaves when it ends (the only attacking state that is neither wind-up nor swing).</summary>
        public static bool Drawing(BaseEnemy e) => e && !e.Dead && e.GetAttacking() && !e.GetPreAttack() && !e.GetSwinging();

        /// <summary>The melee attack a hit or block came from, for the log: single, combo or side swipe, after a charge or a counter.</summary>
        public static string AttackKind(BaseEnemy e)
        {
            string state = G.EnemyState.GetValue(e).ToString(), last = G.EnemyLastState.GetValue(e).ToString();
            string kind = state == "SingleAttack" ? "single" : state == "ComboAttack" ? "combo" : state == "BossComboAttack" ? "side swipe" : state;
            return last == "Charge" ? "charge " + kind : last == "Counter" ? "counter " + kind : kind;
        }

        public static bool WasCountering(BaseEnemy e)
        {
            return e && (StateIs(G.EnemyState, e, G.EnemyStateCounter) || StateIs(G.EnemyLastState, e, G.EnemyStateCounter));
        }

        public static float HpFraction(BaseEnemy e)
        {
            int start = G.Get<int>(G.EnemyStartingHitPoints, e);
            return start <= 0 ? 0f : (float)G.Get<int>(G.EnemyHitPoints, e) / start;
        }

        /// <summary>Diagnostics: its AI state, behaviour, melee slot, distance and bearing from the player.</summary>
        public static string Describe(BaseEnemy e)
        {
            Transform p = PlayerManager.Player.transform;
            Vector3 to = e.transform.position - p.position;
            float bearing = Vector3.SignedAngle(Vector3.ProjectOnPlane(p.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            return e.name + " state " + G.EnemyState.GetValue(e) + ", " + e.Behaviour + ", slot " + e.MeleeSlot + ", "
                   + new Vector2(to.x, to.z).magnitude.ToString("0.0") + " m at " + bearing.ToString("0") + " deg, dy " + to.y.ToString("0.0");
        }

        /// <summary>
        /// Diagnostic (playtest: pirates swing but never land): whether the enemy's sword is its own, how big it is,
        /// where it sits, and whether physics lets it touch the player's collider.
        /// </summary>
        public static string Blade(BaseEnemy e)
        {
            var w = Traverse.Create(e).Field("_enemyWeapon").GetValue<WeaponMeleeEnemy>();
            if (!w) return "no sword";
            Transform p = PlayerManager.Player ? PlayerManager.Player.transform : null;
            string s = "sword " + (w.transform.IsChildOf(e.transform) ? "its own" : "NOT ITS OWN") + ", scale " + e.transform.lossyScale.x.ToString("0.00")
                       + ", " + Flat(w.transform.position - e.transform.position) + " m from its owner"
                       + (p ? ", " + Flat(w.transform.position - p.position) + " m from you" : "");
            var c = Traverse.Create(w).Field("_collider").GetValue<Collider>();
            if (!c) return s + ", no collider";
            s += ", " + c.GetType().Name + (c.enabled ? " on" : " off") + (c.isTrigger ? " trigger" : " solid") + " " + Size(c)
                 + ", layer " + LayerMask.LayerToName(c.gameObject.layer) + (c.attachedRigidbody ? ", rigidbody" : ", no rigidbody");
            var pc = PlayerManager.Player ? Traverse.Create(PlayerManager.Player).Field("_collider").GetValue<SphereCollider>() : null;
            if (!pc) return s + "; no player collider";
            return s + "; player " + (pc.enabled ? "on" : "OFF") + " " + Size(pc) + ", layer " + LayerMask.LayerToName(pc.gameObject.layer)
                   + (pc.attachedRigidbody ? ", rigidbody" : ", no rigidbody")
                   + (Physics.GetIgnoreLayerCollision(c.gameObject.layer, pc.gameObject.layer) ? ", LAYERS IGNORE EACH OTHER" : "");
        }

        /// <summary>In a single or combo attack (the probe's moment to read the sword).</summary>
        public static bool Swinging(BaseEnemy e)
        {
            string state = G.EnemyState?.GetValue(e)?.ToString();
            return state == "SingleAttack" || state == "ComboAttack";
        }

        private static string Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude.ToString("0.00");

        private static string Size(Collider c)
        {
            float k = c.transform.lossyScale.x;
            var b = c as BoxCollider;
            if (b) return "size " + (b.size * k).ToString("F2");
            var sp = c as SphereCollider;
            if (sp) return "radius " + (sp.radius * k).ToString("0.00");
            var cp = c as CapsuleCollider;
            if (cp) return "radius " + (cp.radius * k).ToString("0.00") + " height " + (cp.height * k).ToString("0.00");
            return "";
        }

        private static bool StateIs(System.Reflection.FieldInfo f, BaseEnemy e, int value) => Convert.ToInt32(f.GetValue(e)) == value;
    }
}
