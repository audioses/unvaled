using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class RunMachineTests
{
    private static readonly RunTrigger[] Path =
    {
        RunTrigger.OpenSetup, RunTrigger.StartRun, RunTrigger.LevelReady, RunTrigger.ArrivalDone, RunTrigger.Ready,
        RunTrigger.BriefingDone, RunTrigger.WaveCleared, RunTrigger.Ready, RunTrigger.BriefingDone, RunTrigger.ChampionCleared,
        RunTrigger.SpoilsChosen, RunTrigger.ShopClosed, RunTrigger.LevelReady,
    };

    /// <summary>Drives a fresh machine into the given phase along legal triggers.</summary>
    private static RunMachine In(RunPhase phase)
    {
        var m = new RunMachine();
        var route = phase switch
        {
            RunPhase.Idle => Array.Empty<RunTrigger>(),
            RunPhase.Setup => new[] { RunTrigger.OpenSetup },
            RunPhase.Loading => new[] { RunTrigger.OpenSetup, RunTrigger.StartRun },
            RunPhase.Arrival => Path.Take(3).ToArray(),
            RunPhase.Camp => Path.Take(4).ToArray(),
            RunPhase.Briefing => Path.Take(5).ToArray(),
            RunPhase.Fighting => Path.Take(6).ToArray(),
            RunPhase.Spoils => Path.Take(10).ToArray(),
            RunPhase.Shop => Path.Take(11).ToArray(),
            RunPhase.Summary => Path.Take(6).Append(RunTrigger.PlayerDied).ToArray(),
            RunPhase.Exiting => new[] { RunTrigger.OpenSetup, RunTrigger.Abort },
            RunPhase.Hunt => Path,   // with PendingHunt set as the shop closes
            _ => throw new ArgumentOutOfRangeException(nameof(phase)),
        };
        foreach (var t in route)
        {
            if (phase == RunPhase.Hunt && t == RunTrigger.ShopClosed) m.PendingHunt = true;
            Assert.True(m.TryFire(t), $"{t} from {m.Phase}");
        }
        Assert.Equal(phase, m.Phase);
        return m;
    }

    public static IEnumerable<object[]> Legal() => new[]
    {
        new object[] { RunPhase.Idle, RunTrigger.OpenSetup, RunPhase.Setup },
        new object[] { RunPhase.Setup, RunTrigger.CancelSetup, RunPhase.Idle },
        new object[] { RunPhase.Setup, RunTrigger.StartRun, RunPhase.Loading },
        new object[] { RunPhase.Loading, RunTrigger.LevelReady, RunPhase.Arrival },
        new object[] { RunPhase.Arrival, RunTrigger.ArrivalDone, RunPhase.Camp },
        new object[] { RunPhase.Arrival, RunTrigger.Ready, RunPhase.Briefing },
        new object[] { RunPhase.Camp, RunTrigger.Ready, RunPhase.Briefing },
        new object[] { RunPhase.Briefing, RunTrigger.BriefingDone, RunPhase.Fighting },
        new object[] { RunPhase.Fighting, RunTrigger.WaveCleared, RunPhase.Camp },
        new object[] { RunPhase.Fighting, RunTrigger.ChampionCleared, RunPhase.Spoils },
        new object[] { RunPhase.Spoils, RunTrigger.SpoilsChosen, RunPhase.Shop },
        new object[] { RunPhase.Arrival, RunTrigger.SpoilsChosen, RunPhase.Shop },
        new object[] { RunPhase.Shop, RunTrigger.ShopClosed, RunPhase.Loading },
        new object[] { RunPhase.Fighting, RunTrigger.PlayerDied, RunPhase.Summary },
        new object[] { RunPhase.Summary, RunTrigger.Retry, RunPhase.Loading },
        new object[] { RunPhase.Summary, RunTrigger.Quit, RunPhase.Exiting },
        new object[] { RunPhase.Exiting, RunTrigger.MenuLoaded, RunPhase.Idle },
        new object[] { RunPhase.Hunt, RunTrigger.HuntDone, RunPhase.Loading },
    };

    [Theory, MemberData(nameof(Legal))]
    public void LegalTransition(RunPhase from, RunTrigger t, RunPhase to)
    {
        var m = In(from);
        (RunPhase, RunPhase, RunTrigger)? seen = null;
        m.Changed += (a, b, c) => seen = (a, b, c);
        Assert.True(m.TryFire(t));
        Assert.Equal(to, m.Phase);
        Assert.Equal((from, to, t), seen);
    }

    [Fact]
    public void EveryOtherPairIsIllegalAndChangesNothing()
    {
        var legal = Legal().Select(r => ((RunPhase)r[0], (RunTrigger)r[1])).ToHashSet();
        foreach (RunPhase p in Enum.GetValues<RunPhase>())
        foreach (RunTrigger t in Enum.GetValues<RunTrigger>())
        {
            bool quitOk = t == RunTrigger.Quit && p != RunPhase.Idle && p != RunPhase.Exiting;
            bool abortOk = t == RunTrigger.Abort && p != RunPhase.Idle;
            if (legal.Contains((p, t)) || quitOk || abortOk) continue;
            var m = In(p);
            bool fired = false;
            m.Changed += (_, _, _) => fired = true;
            Assert.False(m.TryFire(t), $"{t} should be illegal in {p}");
            Assert.Equal(p, m.Phase);
            Assert.False(fired);
        }
    }

    [Fact]
    public void QuitFromEveryPhaseButIdleAndExiting()
    {
        foreach (RunPhase p in Enum.GetValues<RunPhase>())
        {
            var m = In(p);
            bool expected = p != RunPhase.Idle && p != RunPhase.Exiting;
            Assert.Equal(expected, m.TryFire(RunTrigger.Quit));
            Assert.Equal(expected ? RunPhase.Exiting : p, m.Phase);
        }
    }

    [Fact]
    public void AbortFromEveryPhaseButIdle()
    {
        foreach (RunPhase p in Enum.GetValues<RunPhase>())
        {
            var m = In(p);
            Assert.Equal(p != RunPhase.Idle, m.TryFire(RunTrigger.Abort));
            Assert.Equal(p == RunPhase.Idle ? RunPhase.Idle : RunPhase.Exiting, m.Phase);
        }
    }

    [Fact]
    public void ExitingIsIdempotent()
    {
        var m = In(RunPhase.Exiting);
        int changes = 0;
        m.Changed += (_, _, _) => changes++;
        Assert.True(m.TryFire(RunTrigger.Abort));
        Assert.True(m.TryFire(RunTrigger.Abort));
        Assert.Equal(RunPhase.Exiting, m.Phase);
        Assert.Equal(0, changes);
        Assert.True(m.TryFire(RunTrigger.MenuLoaded));
        Assert.Equal(RunPhase.Idle, m.Phase);
    }

    [Fact]
    public void PendingSummaryDefersTheSummaryUntilAfterTheReload()
    {
        var m = In(RunPhase.Fighting);
        m.PendingSummary = true;
        Assert.True(m.TryFire(RunTrigger.PlayerDied));
        Assert.Equal(RunPhase.Loading, m.Phase);
        Assert.True(m.TryFire(RunTrigger.LevelReady));
        Assert.Equal(RunPhase.Summary, m.Phase);
        Assert.False(m.PendingSummary);

        Assert.True(m.TryFire(RunTrigger.Retry));
        Assert.True(m.TryFire(RunTrigger.LevelReady));
        Assert.Equal(RunPhase.Arrival, m.Phase);   // the guard was consumed
    }

    [Fact]
    public void PendingHuntPlaysTheHuntThenLoadsTheNextArena()
    {
        var m = In(RunPhase.Shop);
        m.PendingHunt = true;
        Assert.True(m.TryFire(RunTrigger.ShopClosed));
        Assert.True(m.TryFire(RunTrigger.LevelReady));
        Assert.Equal(RunPhase.Hunt, m.Phase);
        Assert.False(m.PendingHunt);   // consumed: the next load is the arena
        Assert.True(m.TryFire(RunTrigger.HuntDone));
        Assert.Equal(RunPhase.Loading, m.Phase);
        Assert.True(m.TryFire(RunTrigger.LevelReady));
        Assert.Equal(RunPhase.Arrival, m.Phase);
    }

    [Fact]
    public void PendingHuntDoesNotSurviveLeavingTheRun()
    {
        var m = In(RunPhase.Shop);
        m.PendingHunt = true;
        Assert.True(m.TryFire(RunTrigger.ShopClosed));
        Assert.True(m.TryFire(RunTrigger.Quit));
        Assert.False(m.PendingHunt);
    }

    [Theory]
    [InlineData(RunTrigger.Abort)]
    [InlineData(RunTrigger.Quit)]
    public void PendingSummaryDoesNotSurviveLeavingTheRun(RunTrigger exit)
    {
        var m = In(RunPhase.Fighting);
        m.PendingSummary = true;
        Assert.True(m.TryFire(RunTrigger.PlayerDied));
        Assert.True(m.TryFire(exit));
        Assert.False(m.PendingSummary);
        foreach (var t in new[] { RunTrigger.MenuLoaded, RunTrigger.OpenSetup, RunTrigger.StartRun, RunTrigger.LevelReady })
            Assert.True(m.TryFire(t), $"{t} from {m.Phase}");
        Assert.Equal(RunPhase.Arrival, m.Phase);
    }
}
