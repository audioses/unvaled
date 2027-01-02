using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class RecordBookTests
{
    [Fact]
    public void DepthOrdersByTierThenRoundThenWave()
    {
        var ordered = new[] { new Depth(1, 1, 1), new Depth(1, 1, 4), new Depth(1, 2, 1), new Depth(1, 5, 4), new Depth(2, 1, 1), new Depth(10, 1, 1) };
        Assert.Equal(ordered, ordered.Reverse().OrderBy(d => d));
        Assert.True(new Depth(2, 1, 1) > new Depth(1, 5, 4));
        Assert.Equal(new Depth(3, 2, 1), Depth.Of(new RunAddress(3, 2, 1, 5, 4)));
    }

    [Fact]
    public void BestIsKeptPerDifficultyAndCopperBreaksTies()
    {
        var book = new RecordBook();
        Assert.Null(book.Best(RecordBook.Normal));
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 3, 2), 200, 1, "death"));
        Assert.False(book.Submit(RecordBook.Normal, new Depth(1, 2, 4), 900, 2, "death"));
        Assert.False(book.Submit(RecordBook.Normal, new Depth(1, 3, 2), 200, 3, "quit"));
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 3, 2), 250, 4, "death"));
        Assert.True(book.Submit(RecordBook.Easy, new Depth(1, 1, 1), 0, 5, "death"));
        Assert.Equal(new Depth(1, 3, 2), book.Best(RecordBook.Normal));
        Assert.Equal(new Depth(1, 1, 1), book.Best(RecordBook.Easy));
        Assert.Null(book.Best(RecordBook.Hard));
        Assert.Equal(2, book.best.Length);
        Assert.Equal(250, book.best.Single(b => b.difficulty == RecordBook.Normal).copper);
        Assert.Equal(5, book.recent.Length);
    }

    [Fact]
    public void RecentIsBounded()
    {
        var book = new RecordBook();
        for (int i = 0; i < RecordBook.RecentLimit + 7; i++) book.Submit(RecordBook.Hard, new Depth(1, 1, 1), i * 5, (ulong)i, "death");
        Assert.Equal(RecordBook.RecentLimit, book.recent.Length);
        Assert.Equal((ulong)(RecordBook.RecentLimit + 6), book.recent[^1].seed);
    }

    [Theory]
    [InlineData(RecordBook.Normal, RecordBook.Easy, RecordBook.Easy)]
    [InlineData(RecordBook.Hard, RecordBook.Normal, RecordBook.Normal)]
    [InlineData(RecordBook.Hard, RecordBook.Easy, RecordBook.Easy)]
    [InlineData(RecordBook.Hard, RecordBook.Hard, RecordBook.Hard)]
    [InlineData(RecordBook.Easy, RecordBook.Normal, RecordBook.Easy)]
    public void RunsAreFiledUnderTheEasiestDifficulty(int a, int b, int expected)
    {
        Assert.Equal(expected, RecordBook.Easiest(a, b));
        Assert.Equal(expected, RecordBook.Easiest(b, a));
    }

    [Fact]
    public void TheFileKeepsEveryBestAndRun()
    {
        var book = new RecordBook();
        book.Submit(RecordBook.Normal, new Depth(2, 4, 3), 1234, ulong.MaxValue, "quit", 638000000000000000);
        book.Submit(RecordBook.Easy, Rush.Score(312), 7020, 7, "death", 5, "both5" + Rush.TagSuffix);
        string text = book.ToText();

        RecordBook back = RecordBook.Parse(text.Replace("\n", "\r\n"), out int skipped);
        Assert.Equal(0, skipped);
        Assert.Equal(text, back.ToText());
        Assert.Equal(new Depth(2, 4, 3), back.Best(RecordBook.Normal));
        Assert.Equal(312, Rush.Kills(back.Best(RecordBook.Easy, "both5" + Rush.TagSuffix)!.Value));
        Assert.Equal(new[] { "quit", "death" }, back.recent.Select(r => r.end));
        Assert.Equal(638000000000000000, back.recent[0].run);
        Assert.Equal(new RecordBook().ToText(), RecordBook.Parse(new RecordBook().ToText(), out _).ToText());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"version\":1}")]
    public void AnotherKindOfFileIsRefused(string text) => Assert.Throws<FormatException>(() => RecordBook.Parse(text, out _));

    [Fact]
    public void ABadLineCostsOnlyItself()
    {
        var book = RecordBook.Parse("Unvaled records 1\nbest\t0\t1\nbest\t0\t1\t1\t1\tx\t1\t\nnew\t1\nrun\t0\t1\t1\t1\t5\t1\t\tdeath\tx\n"
                                    + "best\t0\t2\t3\t4\t50\t1", out int skipped);   // the last one's empty tag was trimmed
        Assert.Equal(4, skipped);
        Assert.Equal(new Depth(2, 3, 4), book.Best(RecordBook.Normal));
        Assert.Empty(book.recent);
    }

    [Fact]
    public void ATagGivesBackItsMagic()
    {
        foreach (MagicTrack t in Enum.GetValues<MagicTrack>())
            foreach (string mode in new[] { "", Rush.TagSuffix, ChaosDirector.TagSuffix })
            {
                Assert.Equal(t, MagicTraining.Picked(MagicTraining.Tag(t, 4) + mode, out int tier));
                Assert.Equal(MagicTraining.Trains(t) ? 4 : tier, tier);
            }
        Assert.Equal(MagicTrack.Earn, MagicTraining.Picked(null, out _));
    }

    [Fact]
    public void ARunsCheckpointsCollapseIntoItsFinalLine()
    {
        var book = new RecordBook();
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 1, 4), 100, 7, RecordBook.Checkpoint));
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 2, 4), 200, 7, RecordBook.Checkpoint));
        Assert.Single(book.recent);
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 3, 2), 250, 7, "death"));
        Assert.Single(book.recent);
        Assert.Equal("death", book.recent[0].end);
        Assert.Equal(new Depth(1, 3, 2), book.Best(RecordBook.Normal));

        // A retry with the same fixed seed is a new run: its checkpoint does not replace the finished one.
        book.Submit(RecordBook.Normal, new Depth(1, 1, 4), 90, 7, RecordBook.Checkpoint);
        Assert.Equal(2, book.recent.Length);
        // A crash leaves the checkpoint as the run's last line.
        book.Submit(RecordBook.Hard, new Depth(1, 1, 1), 0, 8, "quit");
        Assert.Equal(RecordBook.Checkpoint, book.recent[1].end);
    }

    [Fact]
    public void ARunLeftAndContinuedStaysOneLine()
    {
        var book = new RecordBook();
        book.Submit(RecordBook.Normal, new Depth(1, 2, 4), 200, 7, "quit", run: 1000);
        book.Submit(RecordBook.Normal, Rush.Score(12), 40, 8, "death", run: 2000, magic: Rush.TagSuffix);
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 3, 1), 260, 7, "death", run: 1000));
        Assert.Equal(new long[] { 2000, 1000 }, book.recent.Select(r => r.run));   // the last played is last
        Assert.Equal("death", book.recent[1].end);
    }

    [Fact]
    public void ACrashedRunsCheckpointSurvivesTheNextRunWithTheSameFixedSeed()
    {
        var book = new RecordBook();
        book.Submit(RecordBook.Normal, new Depth(1, 2, 4), 200, 7, RecordBook.Checkpoint, run: 1000);
        // Crash, relaunch: the next run has the same seed but its own id, and dies before its first shop.
        book.Submit(RecordBook.Normal, new Depth(1, 1, 3), 40, 7, "death", run: 2000);
        Assert.Equal(new[] { RecordBook.Checkpoint, "death" }, book.recent.Select(r => r.end));
        Assert.Equal(new long[] { 1000, 2000 }, book.recent.Select(r => r.run));
    }
}
