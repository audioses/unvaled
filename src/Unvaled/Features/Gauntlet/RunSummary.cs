using System.Collections;
using Unvaled.Core;
using Unvaled.Services;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// DESIGN §4.9: after the death transition the mixer goes back to base; then the tip, the depth reached, and the
    /// new best (or the gap to the old one). Left = Quit, right = Again; Ready also means Again.
    /// </summary>
    internal sealed class RunSummary
    {
        public const float AfterDeathSeconds = 1f;

        private readonly RunController _run;

        public RunSummary(RunController run) { _run = run; }

        /// <param name="best">The standing best, or null when this run just set it.</param>
        public IEnumerator Speak(Cue tip, Depth reached, Depth? best)
        {
            _run.S.Music.SetMixer("Base");
            yield return _run.R.Wait(AfterDeathSeconds);
            Announcer a = _run.S.Announcer;
            int rounds = _run.Run.Rotation.Length;
            a.Say(Lines.Narrator().Text(Phrases.Down()).Line(tip));
            if (_run.Run.Rush)
            {
                // Deviation 123: a rush scores its kills (Rush.Score); no clip says them, so text only.
                a.Say(Lines.Narrator().Text(Phrases.RushScore(Rush.Kills(reached), _run.Clock)));
                if (best.HasValue) a.Say(Lines.Narrator().Clip(Cue.MenuEnd).Text("Your best: " + Phrases.Count(Rush.Kills(best.Value), "kill", "kills") + "."));
            }
            else a.Say(Lines.Narrator().Depth(reached, rounds).Text("You made it to " + Phrases.Depth(reached, rounds) + "."));
            if (_run.Practicing || (_run.Run.Rush && best.HasValue)) { }   // practice keeps no bests
            else if (best.HasValue) a.Say(Lines.Narrator().Clip(Cue.MenuEnd).Depth(best.Value, rounds).Text("Your best: " + Phrases.Depth(best.Value, rounds) + "."));
            else a.Say(new Utterance(Channel.Crowd).Clip(Cue.CrowdCheerFinal).Clip(Cue.FinalStinger).Text("New personal best! Furthest you've ever gone."));
            AudioMenu.Choice(new Utterance(Channel.Keep).Clip(Cue.Quit).Text("Left arrow quits to the main menu."),
                             new Utterance(Channel.Coins).Clip(Cue.Replay).Clip(Cue.Again).Text("Right arrow or Enter, go again."),
                             side => _run.Fire(side == Side.Left ? RunTrigger.Quit : RunTrigger.Retry));
        }
    }
}
