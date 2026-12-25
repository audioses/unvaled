using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class LiveSpeechTests
{
    [Theory]
    [InlineData(SpeechOutput.Auto, true, true, SpeechBackendKind.Nvda)]
    [InlineData(SpeechOutput.Auto, false, true, SpeechBackendKind.Sapi)]
    [InlineData(SpeechOutput.Auto, false, false, SpeechBackendKind.Off)]
    [InlineData(SpeechOutput.Nvda, false, true, SpeechBackendKind.Off)]
    [InlineData(SpeechOutput.Nvda, true, false, SpeechBackendKind.Nvda)]
    [InlineData(SpeechOutput.Sapi, true, true, SpeechBackendKind.Sapi)]
    [InlineData(SpeechOutput.Sapi, true, false, SpeechBackendKind.Off)]
    [InlineData(SpeechOutput.Off, true, true, SpeechBackendKind.Off)]
    public void BackendChoice(SpeechOutput want, bool nvda, bool sapi, SpeechBackendKind expected)
    {
        Assert.Equal(expected, LiveSpeech.Choose(want, nvda, sapi, out string? reason));
        Assert.Equal(expected == SpeechBackendKind.Off, reason != null);
    }

    [Fact]
    public void SsmlEscapesTextAndEndsOnItsMark()
    {
        string ssml = LiveSpeech.Ssml("Tom & \"Jerry\" <b>'x'\n\u0001", 7);
        Assert.Equal("<speak>Tom &amp; \"Jerry\" &lt;b&gt;'x' <mark name=\"vg-7\"/></speak>", ssml);
        Assert.True(LiveSpeech.TryParseMark("vg-7", out int id));
        Assert.Equal(7, id);
        Assert.False(LiveSpeech.TryParseMark("vg-", out _));
        Assert.False(LiveSpeech.TryParseMark("other", out _));
        Assert.False(LiveSpeech.TryParseMark(null!, out _));
    }

    [Fact]
    public void EstimateGrowsWithLengthAndShrinksWithRate()
    {
        double shortLine = LiveSpeech.EstimateSeconds("Start");
        double longLine = LiveSpeech.EstimateSeconds(new string('a', 140));
        Assert.InRange(shortLine, 0.4, 1.0);
        Assert.InRange(longLine, 10.0, 11.0);
        Assert.True(LiveSpeech.EstimateSeconds("hello there", 10) < LiveSpeech.EstimateSeconds("hello there", -10));
        Assert.Equal(60.0, LiveSpeech.EstimateSeconds(new string('a', 100000)));
    }

    [Fact]
    public void TrackerFinishesOnReportOrDeadlineAndSupersedesOldLines()
    {
        var t = new SpeechTracker();
        t.Begin(1, 10.0);
        Assert.False(t.IsDone(1, 0.0));
        t.Finished(1);
        Assert.True(t.IsDone(1, 0.0));

        t.Begin(2, 10.0);
        Assert.False(t.IsDone(2, 9.9));
        Assert.True(t.IsDone(2, 10.0));
        t.DueBy(2, 3.0);
        Assert.True(t.IsDone(2, 3.0));
        t.DueBy(1, 0.0);   // a stale report for an old line changes nothing
        Assert.False(t.IsDone(2, 2.0));

        t.Begin(3, 10.0);
        Assert.True(t.IsDone(2, 0.0));   // superseded
        t.FinishAll();
        Assert.True(t.IsDone(3, 0.0));
    }

    [Fact]
    public void ProtocolRoundTrips()
    {
        string say = SpeechProtocol.Say(12, "line one\r\nline two");
        Assert.Equal("SAY 12 line one  line two", say);
        Assert.True(SpeechProtocol.TryParse(say, out string verb, out int n, out string text));
        Assert.Equal(("SAY", 12, "line one  line two"), (verb, n, text));

        Assert.True(SpeechProtocol.TryParse(SpeechProtocol.Rate(-30), out verb, out n, out text));
        Assert.Equal(("RATE", -10, ""), (verb, n, text));

        Assert.True(SpeechProtocol.TryParse(SpeechProtocol.StopVerb, out verb, out _, out _));
        Assert.Equal("STOP", verb);

        Assert.True(SpeechProtocol.TryParse(SpeechProtocol.Done(5), out verb, out n, out _));
        Assert.Equal(("DONE", 5), (verb, n));

        Assert.True(SpeechProtocol.TryParse("ERR no voice installed", out verb, out _, out text));
        Assert.Equal(("ERR", "no voice installed"), (verb, text));

        Assert.True(SpeechProtocol.TryParse("SAY 3 ", out _, out n, out text));
        Assert.Equal((3, ""), (n, text));

        Assert.False(SpeechProtocol.TryParse("", out _, out _, out _));
        Assert.False(SpeechProtocol.TryParse("SAY x hello", out _, out _, out _));
        Assert.False(SpeechProtocol.TryParse(" 1", out _, out _, out _));
    }

    [Fact]
    public void EveryMenuOptionHasASpokenName()
    {
        Assert.All(Menus.Difficulties, o => Assert.False(string.IsNullOrWhiteSpace(o.Name)));
        Assert.All(Gear.Setup, o => Assert.False(string.IsNullOrWhiteSpace(o.Name)));
    }
}
