using Unvaled.Game;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// The revert (ARCHITECTURE §8), shared by Quit, Summary→Quit and the fail-safe. The untouched save buffer
    /// restores coin, inventory, tiers, difficulty and story flags; this snapshot covers what it does not.
    /// The caller clears Spawner and TemplateBank (step 5) and keeps the save guard armed until the menu loads.
    /// </summary>
    internal sealed class RunSnapshot
    {
        private EnableFlags _flags;

        /// <summary>At StartRun, before anything of the run is applied.</summary>
        public static RunSnapshot Take() => new RunSnapshot { _flags = PlayerAdapter.ReadEnable() };

        public void Restore()
        {
            // Options changed in the pause menu mid-run were not saved (saves are blocked); keep them live.
            float volume = SoundManager.MasterVolume;
            bool rumble = InputManager.UseRumble;

            PlatformManager.ConvertSaveToGame();

            SoundManager.MasterVolume = volume;
            InputManager.UseRumble = rumble;
            PlayerAdapter.WriteEnable(_flags);
            PlayerManager.Player.StopHeartbeat();
            CombatManager.CombatTransitionAudio = true;
            Log.Info("snapshot", "campaign state restored from the save buffer");
        }
    }
}
