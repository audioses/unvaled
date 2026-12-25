using System.Reflection;
using HarmonyLib;
using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// Invariant 1: nothing reaches disk during a run. SaveGame and Award are the game's only persistent writers
    /// (critic §2.6); both are skipped while armed. Armed from StartRun until the main menu has loaded.
    /// </summary>
    internal static class SaveGuard
    {
        private static GuardOwner _owner;
        private static bool _active;

        public static bool Active => _active;

        /// <summary>Who armed the guard: a Gauntlet run or a level session (Deviation 120); None while disarmed.</summary>
        public static GuardOwner Owner => _owner;

        internal static void Arm(GuardOwner owner)
        {
            _owner = owner;
            _active = true;
            Log.Info("saveguard", "armed for " + owner + ": saves and achievements blocked");
        }

        internal static void Disarm()
        {
            _active = false;
            _owner = GuardOwner.None;
            Log.Info("saveguard", "disarmed");
        }

        // Patch 1. Skipping SaveGame leaves _saving false, so scene-end and checkpoint waiters carry on.
        // Fails closed: any doubt means no save. Deliberately not wrapped in Guard.
        internal static bool SaveGamePrefix()
        {
            try
            {
                if (!_active) return true;
                Log.Info("saveguard", "blocked SaveGame");
                return false;
            }
            catch { return false; }
        }

        // Patch 2.
        internal static bool AwardPrefix(int awardID)
        {
            try
            {
                if (!_active) return true;
                Log.Info("saveguard", "blocked Award " + awardID);
                return false;
            }
            catch { return false; }
        }
    }

    internal enum GuardOwner { None, Gauntlet, LevelSession }

    /// <summary>Not user-toggleable: on whenever the Gauntlet is enabled, and the Gauntlet requires it.</summary>
    internal sealed class SaveGuardFeature : Feature
    {
        public override string Id => "saveguard";

        public override string[] RequiredMembers => new[] { "PlatformManager.SaveGame", "PlatformManager.Award" };

        protected internal override MethodBase[] PatchedTargets => new MethodBase[] { GameAccess.SaveGame, GameAccess.Award };

        protected internal override void Patch(Harmony h)
        {
            h.Patch(GameAccess.SaveGame, prefix: new HarmonyMethod(typeof(SaveGuard), nameof(SaveGuard.SaveGamePrefix)));
            h.Patch(GameAccess.Award, prefix: new HarmonyMethod(typeof(SaveGuard), nameof(SaveGuard.AwardPrefix)));
        }
    }
}
