using System;
using HarmonyLib;
using UnityEngine;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    /// <summary>The game's fixed pool of 40 AudioWrappers (critic C11).</summary>
    internal static class AudioAdapter
    {
        private static readonly AudioWrapper[] None = new AudioWrapper[0];

        private const string MixerGroup = "MainMixerSnapshots";

        /// <summary>Another scene's bank, borrowed (the game loads a scene's bank the same way; AkBankManager counts the refs).</summary>
        public static void BorrowBank(string bank) => AkBankManager.LoadBankAsync(bank);

        public static void ReturnBank(string bank) => AkBankManager.UnloadBank(bank);

        /// <summary>
        /// The swamp's own muffled mix (scene 35 sets UnderWater while the player is held under). Off restores the
        /// arena's combat-start mix state (CombatManager._startSoundStates), else Combat.
        /// </summary>
        public static void Underwater(bool on)
        {
            if (on)
            {
                AkSoundEngine.SetState(MixerGroup, "UnderWater");
                return;
            }
            string back = "Combat";
            var states = Traverse.Create(Manager<CombatManager>.Instance).Field("_startSoundStates").GetValue<Array>();
            if (states != null)
                foreach (object st in states)
                {
                    var t = Traverse.Create(st);
                    if (t.Field("StateGroup").GetValue<string>() == MixerGroup) back = t.Field("StateName").GetValue<string>();
                }
            AkSoundEngine.SetState(MixerGroup, back);
        }

        /// <summary>
        /// Where the game's ears are against the player: the Wwise listener's facing and position next to the player's,
        /// for the log (playtest: set-piece enemies "sounded behind"). "none" when no listener is found.
        /// </summary>
        public static string ListenerOffset()
        {
            AkAudioListener l = UnityEngine.Object.FindObjectOfType<AkAudioListener>();
            Player p = PlayerManager.Player;
            if (!l || !p) return "none";
            Transform a = l.transform, b = p.transform;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(b.forward, Vector3.up), Vector3.ProjectOnPlane(a.forward, Vector3.up), Vector3.up);
            Vector3 d = a.position - b.position;
            return "faces " + yaw.ToString("0") + " deg from the player, " + new Vector2(d.x, d.z).magnitude.ToString("0.0") + " m away (" + l.name + ")";
        }

        public static AudioWrapper[] Wrappers() => G.Get<AudioWrapper[]>(G.SoundWrappers, SoundManager.Instance) ?? None;

        /// <summary>Wrappers SoundManager.PlaySound could still pick (same test as the game's).</summary>
        public static int FreeWrappers()
        {
            int free = 0;
            foreach (AudioWrapper w in Wrappers())
                if (w && !w.gameObject.activeSelf && !w.IsSoundPlaying()) free++;
            return free;
        }

        /// <summary>
        /// Stops every wrapper playing for <paramref name="goId"/>. SoundManager.StopSound stops only the first match,
        /// which misses overlapping sequencer lines (critic §2.14).
        /// </summary>
        public static void StopByGoId(int goId)
        {
            foreach (AudioWrapper w in Wrappers())
                if (w && w.gameObject.activeSelf && w.goID == goId) w.StopSound();
        }

        /// <summary>Narrator events get the keyboard/controller and platform switches before they post.</summary>
        public static void SetNarrator(SoundEvent se) => G.Set(G.SoundEventIsNarrator, se, true);
    }
}
