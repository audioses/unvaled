using System;

namespace Unvaled.Core
{
    /// <summary>The run's transition table (ARCHITECTURE §5). Side effects live in RunController.</summary>
    public sealed class RunMachine
    {
        public RunPhase Phase { get; private set; }

        /// <summary>
        /// Set before PlayerDied when the summary is deferred until after the reload (DeathSummary=AfterReload):
        /// PlayerDied then goes to Loading, and the next LevelReady goes to Summary and clears the flag. Leaving the
        /// run (Exiting) clears it too.
        /// </summary>
        public bool PendingSummary { get; set; }

        /// <summary>
        /// Set before ShopClosed when the player took The Hunt (NEXT-MILESTONE §5): the next LevelReady goes to Hunt and
        /// clears it; HuntDone then loads the next arena. Leaving the run clears it too.
        /// </summary>
        public bool PendingHunt { get; set; }

        public event Action<RunPhase, RunPhase, RunTrigger> Changed;

        /// <summary>False and no change when the trigger is illegal in the current phase; illegal triggers never throw.</summary>
        public bool TryFire(RunTrigger t)
        {
            RunPhase from = Phase;
            RunPhase to;
            if (!TryNext(from, t, out to)) return false;
            if (from == RunPhase.Exiting && to == RunPhase.Exiting) return true;   // re-entering Exiting is a no-op

            // Consumed by the summary, and dropped when the run ends before it, so it cannot leak into the next run.
            if (to == RunPhase.Summary || to == RunPhase.Exiting || to == RunPhase.Idle) PendingSummary = false;
            if (to == RunPhase.Hunt || to == RunPhase.Summary || to == RunPhase.Exiting || to == RunPhase.Idle) PendingHunt = false;
            Phase = to;
            Changed?.Invoke(from, to, t);   // the phase is already committed; a throwing listener surfaces in the caller's Guard
            return true;
        }

        private bool TryNext(RunPhase p, RunTrigger t, out RunPhase to)
        {
            to = p;
            switch (t)
            {
                case RunTrigger.Abort:
                    if (p == RunPhase.Idle) return false;
                    to = RunPhase.Exiting; return true;
                case RunTrigger.Quit:
                    if (p == RunPhase.Idle || p == RunPhase.Exiting) return false;
                    to = RunPhase.Exiting; return true;
                case RunTrigger.OpenSetup: return Step(p, RunPhase.Idle, RunPhase.Setup, out to);
                case RunTrigger.CancelSetup: return Step(p, RunPhase.Setup, RunPhase.Idle, out to);
                case RunTrigger.StartRun: return Step(p, RunPhase.Setup, RunPhase.Loading, out to);
                case RunTrigger.LevelReady:
                    return Step(p, RunPhase.Loading, PendingSummary ? RunPhase.Summary : PendingHunt ? RunPhase.Hunt : RunPhase.Arrival, out to);
                case RunTrigger.HuntDone: return Step(p, RunPhase.Hunt, RunPhase.Loading, out to);
                case RunTrigger.ArrivalDone: return Step(p, RunPhase.Arrival, RunPhase.Camp, out to);
                case RunTrigger.Ready: return Step(p, p == RunPhase.Arrival ? p : RunPhase.Camp, RunPhase.Briefing, out to);   // Deviation 142: a run's first camp is passed by
                case RunTrigger.BriefingDone: return Step(p, RunPhase.Briefing, RunPhase.Fighting, out to);
                case RunTrigger.WaveCleared: return Step(p, RunPhase.Fighting, RunPhase.Camp, out to);
                case RunTrigger.ChampionCleared: return Step(p, RunPhase.Fighting, RunPhase.Spoils, out to);
                case RunTrigger.SpoilsChosen: return Step(p, p == RunPhase.Arrival ? p : RunPhase.Spoils, RunPhase.Shop, out to);   // Deviation 151: a run saved at the shop goes back to it
                case RunTrigger.ShopClosed: return Step(p, RunPhase.Shop, RunPhase.Loading, out to);
                case RunTrigger.PlayerDied:
                    return Step(p, RunPhase.Fighting, PendingSummary ? RunPhase.Loading : RunPhase.Summary, out to);
                case RunTrigger.Retry: return Step(p, RunPhase.Summary, RunPhase.Loading, out to);
                case RunTrigger.MenuLoaded: return Step(p, RunPhase.Exiting, RunPhase.Idle, out to);
                default: return false;
            }
        }

        private static bool Step(RunPhase p, RunPhase from, RunPhase next, out RunPhase to)
        {
            to = p == from ? next : p;
            return p == from;
        }
    }
}
