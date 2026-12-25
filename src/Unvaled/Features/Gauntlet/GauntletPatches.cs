using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Patches 3–17 and contingency C (ARCHITECTURE §9). Every body is guarded with the failure mode the table gives
    /// it, and early-outs in RunController while no run is active, so patches never need removing at runtime.
    /// </summary>
    internal static class GauntletPatches
    {
        internal static RunController Run;

        /// <summary>Applies every patch and returns the targets for the host's owner check.</summary>
        internal static MethodBase[] Apply(Harmony h, bool hardEventKillSwitch)
        {
            var targets = new List<MethodBase>();
            void Pre(MethodInfo target, string patch)
            {
                h.Patch(target, prefix: new HarmonyMethod(typeof(GauntletPatches), patch));
                targets.Add(target);
            }
            void Post(MethodInfo target, string patch)
            {
                h.Patch(target, postfix: new HarmonyMethod(typeof(GauntletPatches), patch));
                targets.Add(target);
            }

            Pre(GameAccess.LoadScene, nameof(LoadScenePrefix));
            Pre(GameAccess.Reload, nameof(ReloadPrefix));
            Post(GameAccess.PlayerManagerOnLevelLoaded, nameof(OnLevelLoadedPostfix));
            Pre(GameAccess.EnemyCharacterStart, nameof(CharacterStartPrefix));
            Pre(GameAccess.PlayDeathSequence, nameof(PlayDeathSequencePrefix));
            Pre(GameAccess.PlayerNotifyDamaged, nameof(PlayerNotifyDamagedPrefix));
            Pre(GameAccess.PlayerNotifyHit, nameof(PlayerNotifyHitPrefix));
            Post(GameAccess.EnemyNotifyDamaged, nameof(EnemyNotifyDamagedPostfix));
            Pre(GameAccess.ReinforcementsUpdate, nameof(ReinforcementsUpdatePrefix));
            Pre(GameAccess.EnemyActionRangedAttack, nameof(ActionRangedAttackPrefix));
            Pre(GameAccess.ProjectileShoot, nameof(ShootProjectilePrefix));
            Post(GameAccess.ShieldTriggerEnter, nameof(ShieldTriggerEnterPostfix));
            Pre(GameAccess.CharacterTalk, nameof(CharacterTalkPrefix));
            Pre(GameAccess.EnemyActionCharge, nameof(ActionChargePrefix));
            if (GameAccess.MenuMainLoadGameDone != null) Post(GameAccess.MenuMainLoadGameDone, nameof(LoadGameDonePostfix));
            else Log.Warn("menu", "MenuMain.LoadGameDone not found: no Unvaled item in the main menu (F9 still opens it)");
            if (hardEventKillSwitch) Pre(GameAccess.EventLogicUpdate, nameof(EventLogicUpdatePrefix));
            return targets.ToArray();
        }

        // 3. Trip on error; the load always runs.
        private static void LoadScenePrefix(string sceneName) =>
            Guard.Run("patch/LoadScene", () => Run.OnLoadStarting(sceneName, false));

        // 4. Reload bypasses LoadScene, so it is announced here with the current level as the target.
        private static void ReloadPrefix() =>
            Guard.Run("patch/Reload", () => Run.OnLoadStarting(SceneController.CurrentLevel, true));

        // 5. A run without its level-ready setup is unsafe: trip.
        private static void OnLevelLoadedPostfix() =>
            Guard.Run("patch/OnLevelLoaded", () => Run.OnLevelLoaded());

        // 6. On error the original joins combat normally; the level-ready sweep removes it. No trip.
        private static bool CharacterStartPrefix(BaseEnemy __instance) =>
            Guard.Prefix("patch/CharacterStart", () => Run.OnCharacterStart(__instance), true, trip: false);

        // 7. On error the game reloads the arena; the Reload prefix treats that as a death and summarizes after it.
        private static bool PlayDeathSequencePrefix() =>
            Guard.Prefix("patch/PlayDeathSequence", () => Run.OnDeathSequence(), true, trip: false);

        // 8. On error the damage applies normally.
        private static bool PlayerNotifyDamagedPrefix(Player __instance, int damage, bool criticalHit) =>
            Guard.Prefix("patch/Player.NotifyDamaged", () => Run.OnPlayerDamaged(__instance, damage, criticalHit));

        // 9. Swallowed: the tip falls back to "careful".
        private static void PlayerNotifyHitPrefix(Weapon weapon) =>
            Guard.Run("patch/Player.NotifyHit", () => Run.OnPlayerHit(weapon), trip: false);

        // 10. Swallowed: no bonus.
        private static void EnemyNotifyDamagedPostfix(BaseEnemy __instance, bool criticalHit) =>
            Guard.Run("patch/BaseEnemy.NotifyDamaged", () => Run.OnEnemyDamaged(__instance, criticalHit), trip: false);

        // 11. On error the spawner runs; the level-ready sweep does not see its Init-scene spawn. Logged, no trip.
        private static bool ReinforcementsUpdatePrefix(Reinforcements __instance) =>
            Guard.Prefix("patch/Reinforcements.Update", () => !Run.BlocksSpawners(__instance), true, trip: false);

        // 12. On error the wind-up starts as the game decided. No trip.
        private static bool ActionRangedAttackPrefix(BaseEnemy __instance) =>
            Guard.Prefix("patch/BaseEnemy.ActionRangedAttack", () => Run.OnRangedAttack(__instance), true, trip: false);

        // 13. On error the throw leaves as the game decided. No trip.
        private static bool ShootProjectilePrefix(Vector3 pos, Character owner, WeaponRangedStats stats) =>
            Guard.Prefix("patch/ProjectileManager.ShootProjectile", () => Run.OnShootProjectile(pos, owner, stats), true, trip: false);

        // 14. Swallowed: no log line.
        private static void ShieldTriggerEnterPostfix(Collider col) =>
            Guard.Run("patch/Shield.OnTriggerEnter", () => Run.OnShield(col), trip: false);

        // 15. On error the line is spoken. No trip.
        private static bool CharacterTalkPrefix(Character __instance) =>
            Guard.Prefix("patch/Character.Talk", () => Run.OnTalk(__instance), true, trip: false);

        // 16. On error the charge starts as the game decided. No trip.
        private static bool ActionChargePrefix(BaseEnemy __instance, CombatManager.eSlot slot) =>
            Guard.Prefix("patch/BaseEnemy.ActionCharge", () => Run.OnCharge(__instance, slot), true, trip: false);

        // 17. Swallowed: the main menu keeps only its own items; F9 still opens the Unvaled menu.
        private static void LoadGameDonePostfix(MenuMain __instance) =>
            Guard.Run("patch/MenuMain.LoadGameDone", () => MainMenuItem.Add(__instance, Run), trip: false);

        // C. Contingency, only with Gameplay.HardEventKillSwitch. On error the event runs.
        private static bool EventLogicUpdatePrefix(BaseEventLogic __instance) =>
            Guard.Prefix("patch/BaseEventLogic.Update", () => !Run.BlocksEvent(__instance), true, trip: false);
    }
}
