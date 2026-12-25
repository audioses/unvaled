using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class NumberSpeechTests
{
    [Fact]
    public void ZeroToTenAndFifteenToHundredByFivesResolve()
    {
        var speakable = Enumerable.Range(0, 11).Concat(Enumerable.Range(3, 18).Select(i => i * 5)).ToList();
        foreach (int n in speakable)
        {
            var clips = NumberSpeech.Number(n);
            Assert.NotNull(clips);
            Assert.All(clips!, c => Assert.Contains(c, PersistentEvents));
        }
        Assert.Equal("VO_interact_stats_07_narrator", NumberSpeech.Number(7)![0]);
        Assert.Equal("VO_interact_stats_100_narrator", NumberSpeech.Number(100)![0]);
        foreach (int n in Enumerable.Range(-5, 120).Except(speakable)) Assert.Null(NumberSpeech.Number(n));
    }

    [Fact]
    public void ElevenIsUnspeakable() => Assert.Null(NumberSpeech.Number(11));

    [Fact]
    public void EveryPercentFloorsToAnExistingClip()
    {
        for (int pct = 0; pct <= 100; pct++)
        {
            string clip = NumberSpeech.Percent(pct)!.Single();
            Assert.Contains(clip, PersistentEvents);
            int spoken = int.Parse(clip.Split('_')[3]);
            Assert.True(spoken <= pct && pct - spoken < (pct < 20 ? 1 : 5), $"{pct}% spoken as {spoken}%");
        }
        Assert.Null(NumberSpeech.Percent(-1));
        Assert.Null(NumberSpeech.Percent(101));
    }

    [Fact]
    public void Tiers()
    {
        for (int t = 1; t <= 5; t++)
            Assert.Equal(new[] { $"VO_menu_character_tier_0{t}_narrator" }, NumberSpeech.Tier(t));
        for (int t = 6; t <= 15; t++)
        {
            var clips = NumberSpeech.Tier(t)!;
            Assert.Equal(new[] { "VO_menu_character_tier_05_narrator", "SFX_transition_replay", NumberSpeech.Number(t - 5)![0] }, clips);
            Assert.All(clips, c => Assert.Contains(c, PersistentEvents));
        }
        Assert.Null(NumberSpeech.Tier(0));
        Assert.Null(NumberSpeech.Tier(16));
    }

    [Fact]
    public void OfN()
    {
        Assert.Equal("VO_interact_stats_OF_FIVE_narrator", NumberSpeech.OfN(5));
        for (int n = 1; n <= 10; n++) Assert.Contains(NumberSpeech.OfN(n)!, PersistentEvents);
        Assert.Null(NumberSpeech.OfN(0));
        Assert.Null(NumberSpeech.OfN(11));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(1995, true)]
    [InlineData(2000, false)]
    [InlineData(37, false)]
    [InlineData(-5, false)]
    public void CoinSpeakable(int c, bool expected) => Assert.Equal(expected, NumberSpeech.CoinSpeakable(c));
}
