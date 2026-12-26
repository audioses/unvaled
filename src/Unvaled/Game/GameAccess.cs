using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Unvaled.Game
{
    /// <summary>
    /// Every private game member the mod touches, resolved once (ARCHITECTURE §4). A member that is gone or changed
    /// type after a game patch lands in <see cref="Missing"/> under "Type.member", and the features that list that key
    /// stay off. Adapters read these handles; nothing else in the plugin uses reflection.
    /// </summary>
    internal static class GameAccess
    {
        public static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);

        // BaseEnemy
        internal static FieldInfo EnemyStartingBehaviour, EnemyStartingHitPoints, EnemyHitPoints, EnemyMeleeRegion,
            EnemyWaitForClosestSpot, EnemyHitResistCount, EnemyCounterChance, EnemyBlockChance, EnemyChargeThrowChance, EnemyChargeAudioOffset, EnemyChargeThrowOffset, EnemyPlayWeaponDraw,
            EnemyCoordinatedWait, EnemyCoordinatedIgnoreDifficulty, EnemyComboPatterns, EnemyRangedBeforeMelee,
            EnemyWeaponStats, EnemyWeaponRangedStats, EnemyTeleportChangePosition, EnemyComboPickerChance,
            EnemyMeleeAttackCooldown, EnemyPreAttackTime, EnemyPreComboAttackTime, EnemyPreSideSwipeTime,
            EnemySideSwipeChance, EnemyVoiceSets, EnemyState, EnemyLastState, EnemyMoveSpeeds, EnemyRangedDone;
        internal static int EnemyStateCounter = -1, EnemyStateBossCombo = -1;

        // Player, audio, managers, events
        internal static MethodInfo PlayerHitPointsSetter, EnemyMeleeSlotSetter;
        internal static FieldInfo SoundWrappers, SoundEventIsNarrator, CombatEnemies, EnvironmentPlayOnStart;
        internal static FieldInfo CombatFlameTimer, CombatFireWallQueue, CombatAttackReset, HuntingDrawTimer, HuntingBowCooldown, ProjectileArrows,
            PlayerWallLayer, ReinforcementsCharacters, ReinforcementsMaxAlive, SquadMembers, MenuMainCanvas, SaveData, SaveStoryFlags;
        internal static FieldInfo SequencerSize, SequencerIndex, SequencerTimer, SequencerDuration, SequencerPlaying,
            EventDelayTimer, EventState, MoveNpcNpc, MoveNpcDestination, MoveNpcToPlayerNpc, RepeatingSoundOf, RepeatingControl;
        internal static int EventStateUpdate = -1, RepeatingStopAfterFinish = -1;

        // Patch targets (§9)
        internal static MethodInfo SaveGame, Award, LoadScene, Reload, PlayDeathSequence, PlayerManagerOnLevelLoaded,
            EnemyCharacterStart, PlayerNotifyDamaged, PlayerNotifyHit, EnemyNotifyDamaged, EventLogicUpdate,
            ReinforcementsUpdate, EnemyActionRangedAttack, ProjectileShoot, ShieldTriggerEnter, CharacterTalk, EnemyActionCharge,
            MenuMainLoadGameDone, EnemyActionEscape;

        private static bool _validated;

        /// <summary>Resolves every handle; returns the keys that could not be resolved. Safe to call repeatedly.</summary>
        public static ICollection<string> Validate()
        {
            if (_validated) return Missing;
            _validated = true;

            Type be = typeof(BaseEnemy);
            EnemyStartingBehaviour = F(be, "_startingBehaviour", typeof(BaseEnemy.eBehaviour));
            EnemyStartingHitPoints = F(be, "_startingHitPoints", typeof(int));
            EnemyHitPoints = F(be, "_hitPoints", typeof(int));
            EnemyMeleeRegion = F(be, "_meleeRegion", typeof(CombatManager.eSlot));
            EnemyWaitForClosestSpot = F(be, "_waitForClosestSpot", typeof(bool));
            EnemyHitResistCount = F(be, "_hitResistCount", typeof(int));
            EnemyCounterChance = F(be, "enemyCounterChance", typeof(float));
            EnemyBlockChance = F(be, "_enemyBlockChance", typeof(float));
            EnemyChargeThrowChance = F(be, "_chargeThrowChance", typeof(float));
            EnemyChargeAudioOffset = F(be, "chargeAudioOffset", typeof(float));
            EnemyPlayWeaponDraw = F(be, "playWeaponDraw", typeof(bool));
            EnemyChargeThrowOffset = F(be, "_chargeThrowOffsetTime", typeof(float));
            EnemyCoordinatedWait = F(be, "_coordinatedAttackWaitTime", typeof(float));
            EnemyCoordinatedIgnoreDifficulty = F(be, "_coordinatedAttackIgnoreDifficulty", typeof(bool));
            EnemyComboPatterns = F(be, "_comboPatterns", null);
            if (EnemyComboPatterns != null && !EnemyComboPatterns.FieldType.IsArray) { Missing.Add("BaseEnemy._comboPatterns"); EnemyComboPatterns = null; }
            EnemyRangedBeforeMelee = F(be, "_rangedAttacksBeforeMoveToMelee", typeof(MinMaxInt));
            EnemyWeaponStats = F(be, "_weaponStats", typeof(WeaponMeleeStatsEnemy));
            EnemyWeaponRangedStats = F(be, "_weaponRangedStats", typeof(WeaponRangedStats));
            EnemyTeleportChangePosition = F(be, "_teleportChangePosition", typeof(bool));
            EnemyComboPickerChance = F(be, "comboPickerChance", typeof(float));
            EnemyMeleeAttackCooldown = F(be, "_meleeAttackCooldown", typeof(MinMaxFloat));
            EnemyPreAttackTime = F(be, "_preAttackTime", typeof(float));
            EnemyPreComboAttackTime = F(be, "_preComboAttackTime", typeof(float));
            EnemyPreSideSwipeTime = F(be, "_preAttackSideSwipeTime", typeof(float));
            EnemySideSwipeChance = F(be, "_sideSwipeChance", typeof(float));
            EnemyVoiceSets = F(be, "voiceSets", typeof(VoiceSet[]));
            EnemyMoveSpeeds = F(be, "_moveSpeeds", typeof(float[]));
            EnemyRangedDone = F(be, "rangedAttackCount", typeof(int));
            EnemyState = F(be, "_state", null);
            EnemyLastState = F(be, "_lastState", null);
            EnemyStateCounter = EnumValue(be, "eState", "Counter");
            EnemyStateBossCombo = EnumValue(be, "eState", "BossComboAttack");

            EnemyMeleeSlotSetter = AccessTools.PropertySetter(be, "MeleeSlot");
            if (EnemyMeleeSlotSetter == null) Missing.Add("BaseEnemy.MeleeSlot");
            PlayerHitPointsSetter = AccessTools.PropertySetter(typeof(Player), "HitPoints");
            if (PlayerHitPointsSetter == null) Missing.Add("Player.HitPoints");

            SoundWrappers = F(typeof(SoundManager), "_soundWrappers", typeof(AudioWrapper[]));
            SoundEventIsNarrator = F(typeof(SoundEvent), "_isNarrator", typeof(bool));
            CombatEnemies = F(typeof(CombatManager), "_enemies", typeof(BaseEnemy[]));
            EnvironmentPlayOnStart = F(typeof(EnvironmentSound), "_playOnStart", typeof(bool));
            CombatFlameTimer = F(typeof(CombatPlayerState), "_flamingSwordTimer", typeof(float));
            CombatFireWallQueue = F(typeof(CombatPlayerState), "_fireWallQueueTimer", typeof(float));
            CombatAttackReset = F(typeof(CombatPlayerState), "_attackReset", typeof(bool));
            HuntingDrawTimer = F(typeof(HuntingPlayerState), "_drawingBowTimer", typeof(float));
            HuntingBowCooldown = F(typeof(HuntingPlayerState), "_bowCooldown", typeof(float));
            ProjectileArrows = F(typeof(ProjectileManager), "arrows", typeof(WeaponProjectile[]));
            PlayerWallLayer = F(typeof(Player), "_wallLayer", typeof(UnityEngine.LayerMask));
            ReinforcementsCharacters = F(typeof(Reinforcements), "_characters", typeof(UnityEngine.GameObject[]));
            ReinforcementsMaxAlive = F(typeof(Reinforcements), "_maxCharactersAlive", typeof(int));
            SquadMembers = F(typeof(Squad), "_squadMembers", typeof(EnemySoldier[]));
            MenuMainCanvas = F(typeof(MenuMain), "_mainCanvas", null);   // a CanvasGroup (UIModule, not referenced): read as a Component
            SaveData = F(typeof(PlatformManager), "_saveData", typeof(GameSaveData));
            SaveStoryFlags = F(typeof(GameSaveData), "_storyFlags", typeof(StoryFlag[]));

            Type seq = typeof(EventAudioSequencer);
            SequencerSize = F(seq, "size", null);
            if (SequencerSize != null && !SequencerSize.FieldType.IsArray) { Missing.Add("EventAudioSequencer.size"); SequencerSize = null; }
            SequencerIndex = F(seq, "_sequenceIndex", typeof(int));
            SequencerTimer = F(seq, "_sequenceTimer", typeof(float));
            SequencerDuration = F(seq, "_sequenceDuration", typeof(float));
            SequencerPlaying = F(seq, "_sequencerPlaying", typeof(bool));
            EventDelayTimer = F(typeof(BaseEventLogic), "_delayTimer", typeof(float));
            EventState = F(typeof(BaseEventLogic), "_state", null);
            EventStateUpdate = EnumValue(typeof(BaseEventLogic), "eState", "Update");
            MoveNpcNpc = F(typeof(EventMoveNPC), "_npc", typeof(NPC));
            MoveNpcDestination = F(typeof(EventMoveNPC), "_destination", typeof(UnityEngine.Transform));
            MoveNpcToPlayerNpc = F(typeof(EventMoveNPCToPlayer), "_npc", typeof(NPC));
            RepeatingSoundOf = F(typeof(EventControlRepeatingSound), "_sound", typeof(RepeatingSound));
            RepeatingControl = F(typeof(EventControlRepeatingSound), "_control", null);
            RepeatingStopAfterFinish = EnumValue(typeof(EventControlRepeatingSound), "eControl", "StopAfterFinish");

            SaveGame = M(typeof(PlatformManager), "SaveGame", typeof(string));
            Award = M(typeof(PlatformManager), "Award", typeof(int));
            LoadScene = M(typeof(SceneController), "LoadScene", typeof(string));
            Reload = M(typeof(SceneController), "Reload");
            PlayDeathSequence = M(typeof(GameManager), "PlayDeathSequence");
            PlayerManagerOnLevelLoaded = M(typeof(PlayerManager), "OnLevelLoaded");
            EnemyCharacterStart = M(be, "CharacterStart");
            PlayerNotifyDamaged = M(typeof(Player), "NotifyDamaged", typeof(int), typeof(bool), typeof(bool));
            PlayerNotifyHit = M(typeof(Player), "NotifyHit", typeof(Weapon));
            EnemyNotifyDamaged = M(be, "NotifyDamaged", typeof(int), typeof(bool), typeof(bool));
            EventLogicUpdate = M(typeof(BaseEventLogic), "Update");
            ReinforcementsUpdate = M(typeof(Reinforcements), "Update");
            EnemyActionRangedAttack = M(be, "ActionRangedAttack");
            ProjectileShoot = M(typeof(ProjectileManager), "ShootProjectile", typeof(UnityEngine.Vector3), typeof(UnityEngine.Quaternion),
                                typeof(Character), typeof(WeaponRangedStats), typeof(bool));
            ShieldTriggerEnter = M(typeof(Shield), "OnTriggerEnter", typeof(UnityEngine.Collider));
            CharacterTalk = M(typeof(Character), "Talk", typeof(SoundEvent), typeof(bool));
            EnemyActionCharge = M(be, "ActionCharge", typeof(CombatManager.eSlot));
            EnemyActionEscape = M(be, "ActionEscape");
            MenuMainLoadGameDone = M(typeof(MenuMain), "LoadGameDone");

            return Missing;
        }

        /// <summary>
        /// Keys only the cutscene skipper needs (event-script and NPC-move members). Patch C's target
        /// "BaseEventLogic.Update" is not one: it belongs to the Gauntlet's contingency.
        /// </summary>
        public static bool IsCutsceneKey(string key) =>
            key != "BaseEventLogic.Update"
            && (key.StartsWith("EventAudioSequencer.", StringComparison.Ordinal) || key.StartsWith("BaseEventLogic.", StringComparison.Ordinal)
                || key.StartsWith("EventMoveNPC", StringComparison.Ordinal) || key.StartsWith("EventControlRepeatingSound.", StringComparison.Ordinal));

        /// <summary>Keys of the main menu's Gauntlet item (patch 17): optional, a missing one only leaves the item out.</summary>
        public static bool IsMainMenuKey(string key) => key.StartsWith("MenuMain.", StringComparison.Ordinal);

        /// <summary>Assembly-CSharp's module version id, for the startup banner.</summary>
        public static string GameAssemblyMvid() => typeof(BaseEnemy).Assembly.ManifestModule.ModuleVersionId.ToString();

        private static FieldInfo F(Type t, string name, Type expected)
        {
            FieldInfo f = AccessTools.DeclaredField(t, name);
            if (f == null || (expected != null && f.FieldType != expected))
            {
                Missing.Add(t.Name + "." + name);
                return null;
            }
            return f;
        }

        // Declared only: an inherited Character method of the same name would patch every character.
        private static MethodInfo M(Type t, string name, params Type[] args)
        {
            MethodInfo m = AccessTools.DeclaredMethod(t, name, args);
            if (m == null) Missing.Add(t.Name + "." + name);
            return m;
        }

        private static int EnumValue(Type owner, string enumName, string member)
        {
            Type e = AccessTools.Inner(owner, enumName);
            if (e == null || !e.IsEnum || !Enum.IsDefined(e, member))
            {
                Missing.Add(owner.Name + "." + enumName + "." + member);
                return -1;
            }
            return Convert.ToInt32(Enum.Parse(e, member));
        }

        internal static T Get<T>(FieldInfo f, object o) => (T)f.GetValue(o);

        internal static void Set(FieldInfo f, object o, object value) => f.SetValue(o, value);
    }
}
