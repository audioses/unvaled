using System;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Infra
{
    /// <summary>
    /// ARCHITECTURE §8: once per run, anything unexpected ends the run audibly and returns the player to the main
    /// menu with the save intact. Outside a run a trip only logs: there is nothing to revert.
    /// </summary>
    internal static class FailSafe
    {
        private static Announcer _announcer;
        private static Action<string> _abort;
        private static bool _tripped;

        internal static void Init(Announcer announcer) => _announcer = announcer;

        /// <summary>
        /// Called by the run owner at StartRun. <paramref name="abort"/> fires Abort, stops the wave, reverts
        /// (RunSnapshot.Restore) and loads the main menu once no level is loading.
        /// </summary>
        internal static void Arm(Action<string> abort)
        {
            _abort = abort;
            _tripped = false;
        }

        internal static void Disarm() => _abort = null;

        public static void Trip(string reason)
        {
            Log.Error("failsafe", reason);
            if (_abort == null || _tripped) return;
            _tripped = true;

            // Each step is isolated: a broken step must not stop the player from getting their menu back.
            Step("release menu", AudioMenu.ForceCloseAll);
            Step("stop speech", () => _announcer?.StopAll());
            Step("abort", () => _abort(reason));
            Step("sting", () =>
            {
                if (_announcer == null) return;
                var u = new Utterance(Channel.Narrator);
                foreach (Cue c in Clips.ErrorSting) u.Clip(c);
                _announcer.SayNow(u.Text("Something went wrong. Back to the main menu. Your save is safe."));
            });
        }

        private static void Step(string name, Action a)
        {
            try { a(); }
            catch (Exception ex) { Log.Error("failsafe/" + name, ex); }
        }
    }
}
