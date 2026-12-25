using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using G =Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    /// <summary>Cutscene skipping (ARCHITECTURE §12). Each edit lets the game's own EventUpdate finish the step.</summary>
    internal static class SequencerAdapter
    {
        public static bool InUpdateState(BaseEventLogic e) => Convert.ToInt32(G.EventState.GetValue(e)) == G.EventStateUpdate;

        public static bool IsPlaying(EventAudioSequencer s) => G.Get<bool>(G.SequencerPlaying, s);

        /// <summary>Ends the current line; EventUpdate advances to the next one, or completes on the last.</summary>
        public static void SkipLine(EventAudioSequencer s)
        {
            AudioAdapter.StopByGoId(s.GetInstanceID());
            G.Set(G.SequencerDuration, s, 0.01f);
            G.Set(G.SequencerTimer, s, 1e6f);
        }

        /// <summary>
        /// Jumps to the natural completion branch, which keeps GameManager.SequencerCount balanced (critic §2.14).
        /// </summary>
        public static void Complete(EventAudioSequencer s)
        {
            AudioAdapter.StopByGoId(s.GetInstanceID());
            int len = ((Array)G.SequencerSize.GetValue(s))?.Length ?? 0;
            G.Set(G.SequencerIndex, s, Math.Max(0, len - 1));
            G.Set(G.SequencerDuration, s, 1f);
            G.Set(G.SequencerTimer, s, 1e6f);
        }

        /// <summary>
        /// Stops what an event is saying on its own instance id (EventChoice and EventConfirmation post their lines
        /// that way); EventChoice's update then plays its next line. False when nothing was playing.
        /// </summary>
        public static bool StopVoice(BaseEventLogic e)
        {
            int id = e.GetInstanceID();
            bool any = false;
            foreach (AudioWrapper w in AudioAdapter.Wrappers())
                if (w && w.gameObject.activeSelf && w.goID == id && w.IsSoundPlaying()) { w.StopSound(); any = true; }
            return any;
        }

        // shortcut: reflected here, not in GameAccess (shared with a concurrent Gauntlet edit); a missing field reads as
        // not looping (the old behaviour). Move it into GameAccess.Validate with a cutscene key when that file is free.
        private static readonly FieldInfo LoopingField = AccessTools.DeclaredField(typeof(EventManager), "_looping");

        /// <summary>
        /// The event's script restarts when it ends (ambience, chatter, listeners). Fast-forward leaves those alone:
        /// a looping delay collapsed to zero would replay its sound every frame.
        /// </summary>
        public static bool Looping(BaseEventLogic e)
        {
            if (LoopingField == null || LoopingField.FieldType != typeof(bool)) return false;
            EventManager m = e.GetComponent<EventManager>();
            return m && (bool)LoopingField.GetValue(m);
        }

        /// <summary>_delayTimer is only read in the Delay state, so zeroing it is safe in any state.</summary>
        public static void ZeroDelay(BaseEventLogic e) => G.Set(G.EventDelayTimer, e, 0f);

        /// <summary>
        /// Puts the NPC of an EventMoveNPC / EventMoveNPCToPlayer where it is walking to. Its MoveToPosition
        /// coroutine ends next frame (distance under the threshold) and Moving clears, so the event completes.
        /// </summary>
        public static void FinishNpcMove(BaseEventLogic e)
        {
            NPC npc;
            Vector3 to;
            var toPlayer = e as EventMoveNPCToPlayer;
            if (toPlayer != null)
            {
                npc = G.Get<NPC>(G.MoveNpcToPlayerNpc, e);
                // The target EventStart computed.
                Player p = PlayerManager.Player;
                to = p.transform.position;
                if (toPlayer.sourceOverride != Player.eSoundSources.None)
                {
                    Vector3 s = p.SoundSource(toPlayer.sourceOverride).position;
                    to = new Vector3(s.x, to.y, s.z);
                }
            }
            else if (e is EventMoveNPC)
            {
                npc = G.Get<NPC>(G.MoveNpcNpc, e);
                Transform d = G.Get<Transform>(G.MoveNpcDestination, e);
                if (!d) return;
                to = d.position;
            }
            else return;
            if (npc && npc.transform.position != to) npc.Teleport(to, npc.transform.rotation);
        }

        /// <summary>
        /// Only a StopAfterFinish wait outlives its first update; ending that last play now leaves the same state
        /// (no more repeats). The other modes are left alone: stopping a StartAgain would cancel it.
        /// </summary>
        public static void StopRepeatingSound(EventControlRepeatingSound e)
        {
            if (Convert.ToInt32(G.RepeatingControl.GetValue(e)) != G.RepeatingStopAfterFinish) return;
            RepeatingSound s = G.Get<RepeatingSound>(G.RepeatingSoundOf, e);
            if (s) s.StopSoundImmediately();
        }
    }
}
