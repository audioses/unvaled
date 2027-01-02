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
    /// Level select (Deviation 120): story play from a picked level, unsaved. The Gauntlet's save guard and revert, with the
    /// level session as the guard's owner: the story's own events run, and leaving for the main menu restores the campaign
    /// from the untouched save buffer.
    /// </summary>
    internal sealed class LevelSession
    {
        private readonly ModServices _s;
        private readonly Routines _r = new Routines();
        private RunSnapshot _snapshot;
        private bool _restored, _inputHeld;

        public LevelSession(ModServices s) { _s = s; }

        private static bool Active => SaveGuard.Owner == GuardOwner.LevelSession;

        public void Tick(float dt)
        {
            if (Active) _r.Tick(dt);
        }

        /// <summary>From the level select in the main menu. Loads the level the way the game's own Tutorials menu does.
        /// <paramref name="weapon"/> and <paramref name="armour"/>: the picked items, null for the story's own.</summary>
        public void Start(StoryLevel level, string weapon, string armour)
        {
            if (SaveGuard.Active || !Application.CanStreamedLevelBeLoaded(level.Scene))
            {
                Log.Warn("levels", level.Scene + " not started: " + (SaveGuard.Active ? "the save guard is armed for " + SaveGuard.Owner : "not in this build"));
                _s.Announcer.SayNow(Lines.Narrator().Clip(Cue.MenuEnd).Text("Can't load that level."));
                return;
            }
            _restored = false;
            _snapshot = RunSnapshot.Take();
            SaveGuard.Arm(GuardOwner.LevelSession);
            FailSafe.Arm(Abort);
            // The main menu stays live under the music transition: a second Enter would press Continue or New Game.
            _inputHeld = true;
            InputManager.SetInputPriority(InputPriority.MessageBox);
            Log.Info("levels", "session start: " + level.Scene + " (" + level.Name + "), nothing is saved until the main menu");
            Apply(level, weapon, armour);
            _r.Start(Load(level.Scene));
        }

        // Before the load: ActiveInactiveByStoryFlag reads the flags in OnEnable, as the scene loads.
        private void Apply(StoryLevel level, string weapon, string armour)
        {
            if (level.Chapter == StoryLevels.TutorialsChapter)
            {
                Log.Info("levels", "a tutorial or demo: its own scripts set the kit; no flags, tiers or gear applied");
                return;
            }
            StoryFlag[] flags = StoryAdapter.Flags().Where(f => f).ToArray();
            var on = new HashSet<string>(StoryLevels.Flags(level, flags.Select(f => f.name)));
            foreach (StoryFlag f in flags) f.Value = on.Contains(f.name);
            Log.Info("levels", "flags: " + on.Count + " of " + flags.Length + " set, the rest cleared: " + string.Join(", ", on.ToArray()));

            Player p = PlayerManager.Player;
            MagicFloor m = StoryLevels.Magic(level);
            p.FireSwordTier = Math.Max(p.FireSwordTier, m.Flame);
            p.FireWallTier = Math.Max(p.FireWallTier, m.Wall);
            p.BlockManaTier = Math.Max(p.BlockManaTier, m.Block);
            p.HitManaTier = Math.Max(p.HitManaTier, m.Hit);
            Log.Info("levels", "tiers: flame " + p.FireSwordTier + ", wall " + p.FireWallTier + ", block mana " + p.BlockManaTier
                               + ", hit mana " + p.HitManaTier + " (floor " + m + ")");

            Kit? floor = StoryLevels.Gear(level);
            if (!floor.HasValue)
            {
                Log.Info("levels", "gear: the campaign's (the level sets its own)");
                return;
            }
            var gear = new List<string>();
            Raise(p.InventoryWeaponStats, floor.Value.Weapon, gear, weapon);
            Raise(p.InventoryArmourSet, floor.Value.Armour, gear, armour);
            Raise(p.InventoryShieldStats, floor.Value.Shield, gear);
            Raise(p.InventoryWeaponRangedStats, floor.Value.Bow, gear);
            Log.Info("levels", "gear: " + string.Join(", ", gear.ToArray()));
        }

        private void Raise(ItemStats held, string floor, List<string> log, string pick = null)
        {
            string name = held ? held.name : "none";
            string up = pick ?? StoryLevels.Raise(held ? held.name : null, floor);
            ItemStats item = up == null ? null : _s.Loadout.Find(up);
            if (up != null && item) PlayerManager.Player.GiveItem(item);
            log.Add(up == null ? name + " kept" : item ? name + " -> " + up : name + " kept (" + up + " not loaded)");
        }

        // MenuMainButtonLoad's path: the music transition, the fade, then LoadScene.
        private IEnumerator Load(string scene)
        {
            MusicManager.StartTransition(MusicTransitionList.MUSIC_transition_victory);
            yield return _r.Until(() => MusicManager.TransitionOutComplete);
            Hud.FadeToBlack();
            yield return _r.Until(() => !SceneController.LevelLoading);
            SceneController.LoadScene(scene);
            ReleaseInput();
        }

        /// <summary>Patches 3 and 4: the main menu's load is the way out; anything else is the story going on.</summary>
        internal void OnLoadStarting(string target)
        {
            if (!Active || SceneController.LevelLoading) return;
            if (target != GameManager.MainMenuScene)
            {
                Log.Info("levels", "loading " + target + " (unsaved)");
                return;
            }
            Restore();
            Log.Info("levels", "session end: back to the main menu");
        }

        /// <summary>Patch 5: the guard stays armed until the main menu has loaded.</summary>
        internal void OnLevelLoaded()
        {
            if (Active && _restored && SceneController.CurrentLevel == GameManager.MainMenuScene) End();
        }

        private void Restore()
        {
            if (_restored) return;
            _restored = true;
            _r.StopAll();
            ReleaseInput();
            _snapshot?.Restore();
        }

        private void End()
        {
            Restore();
            SaveGuard.Disarm();
            FailSafe.Disarm();
            Log.Info("levels", "back in the main menu, campaign untouched");
        }

        // FailSafe's abort: before the load the main menu is still here; otherwise go back to it.
        private void Abort(string reason)
        {
            _r.StopAll();
            ReleaseInput();
            if (SceneController.CurrentLevel == GameManager.MainMenuScene && !SceneController.LevelLoading) End();
            else _r.Start(MenuWhenFree());
        }

        private IEnumerator MenuWhenFree()
        {
            yield return _r.Until(() => !SceneController.LevelLoading);
            MenuPause.CloseMenu();
            MenuCharacter.CloseMenu();
            GameManager.LoadMainMenu();
        }

        private void ReleaseInput()
        {
            if (!_inputHeld) return;
            _inputHeld = false;
            InputManager.UnsetInputPriority(InputPriority.MessageBox);
        }
    }
}
