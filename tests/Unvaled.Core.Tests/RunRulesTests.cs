using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class RunRulesTests
{
    [Theory]
    [InlineData(30, 50, 0.10f, 35)]     // camp heal on Normal
    [InlineData(48, 50, 0.10f, 50)]     // never above max
    [InlineData(100, 200, 0.25f, 150)]  // travel carry on Casual
    [InlineData(0, 50, 0.10f, 5)]
    [InlineData(-3, 50, 0f, 1)]         // never below 1
    public void HealIsAFractionOfMaxClampedToTheBar(int hp, int max, float fraction, int expected)
        => Assert.Equal(expected, RunRules.Heal(hp, max, fraction));

    [Fact]
    public void SecondWindLeavesFortyPercent()
    {
        Assert.Equal(20, RunRules.Fraction(50, RunRules.SecondWindHp));
        Assert.Equal(80, RunRules.Fraction(200, RunRules.SecondWindHp));
        Assert.Equal(1, RunRules.Fraction(1, RunRules.SecondWindHp));
    }

    [Theory]
    [InlineData(50, 50, 100)]
    [InlineData(49, 50, 98)]
    [InlineData(1, 200, 0)]
    [InlineData(0, 50, 0)]
    [InlineData(-5, 50, 0)]
    [InlineData(10, 0, 0)]
    public void PercentRoundsDownAndStaysSpeakable(int hp, int max, int expected)
    {
        Assert.Equal(expected, RunRules.Percent(hp, max));
        Assert.NotNull(NumberSpeech.Percent(RunRules.Percent(hp, max)));
    }

    [Fact]
    public void WavesThenRoundsThenTiers()
    {
        var at = RunRules.Start(1, 1, 5);
        Assert.Equal(At(1, 1, 1), at);
        Assert.Equal(At(1, 1, 2), RunRules.NextWave(at));

        Assert.Equal(At(1, 4, 1), RunRules.NextRound(At(1, 3, 4), out bool newTier));
        Assert.False(newTier);
        Assert.Equal(At(2, 1, 1), RunRules.NextRound(At(1, 5, 4), out newTier));
        Assert.True(newTier);

        // The rotation length is the denominator: a four-arena rotation turns over after round 4.
        var four = new RunAddress(3, 4, 4, 4, 4);
        Assert.Equal(new RunAddress(4, 1, 1, 4, 4), RunRules.NextRound(four, out newTier));
        Assert.True(newTier);
    }

    [Fact]
    public void DraftOffersBeforeWavesOneToThreeExceptTheRunsFirst()
    {
        var start = At(1, 1, 1);
        Assert.False(RunRules.OffersGear(start, start, false));
        Assert.True(RunRules.OffersGear(At(1, 1, 2), start, false));
        Assert.True(RunRules.OffersGear(At(1, 1, 3), start, false));
        Assert.False(RunRules.OffersGear(At(1, 1, 4), start, false));   // none before the champion
        Assert.True(RunRules.OffersGear(At(1, 2, 1), start, false));    // wave 1 of a later round
        Assert.True(RunRules.OffersGear(At(2, 1, 1), start, false));
    }

    [Fact]
    public void FromTierTwoDraftOffersOnlyAtTheRoundsFirstCamp()   // MILESTONE-3 §6.3
    {
        var start = At(1, 1, 1);
        Assert.True(RunRules.OffersGear(At(2, 3, 1), start, false));
        Assert.False(RunRules.OffersGear(At(2, 3, 2), start, false));
        Assert.False(RunRules.OffersGear(At(4, 1, 3), start, false));
        Assert.False(RunRules.OffersGear(At(2, 1, 1), At(2, 1, 1), false));   // never the run's first camp
        Assert.True(RunRules.OffersGear(At(2, 3, 2), start, true));             // Roulette unchanged
    }

    [Fact]
    public void RouletteForcesASetBeforeEveryWaveChampionIncluded()
    {
        var start = At(3, 2, 1);   // Debug.StartTier / StartArena
        Assert.False(RunRules.OffersGear(start, start, true));
        Assert.True(RunRules.OffersGear(At(3, 2, 4), start, true));
        Assert.True(RunRules.OffersGear(At(3, 3, 1), start, true));
    }

    [Fact]
    public void TierIsSpokenOnTheRunsFirstRoundAndEveryNewTier()
    {
        Assert.True(RunRules.SpeaksTier(At(1, 1, 1), true));
        Assert.True(RunRules.SpeaksTier(At(1, 3, 1), true));    // a run started mid-rotation
        Assert.False(RunRules.SpeaksTier(At(1, 2, 1), false));
        Assert.True(RunRules.SpeaksTier(At(2, 1, 1), false));
    }

    [Fact]
    public void SpoilsOfferTheNextTierUntilFive()
    {
        Assert.Equal(1, RunRules.NextMagicTier(0));
        Assert.Equal(5, RunRules.NextMagicTier(4));
        Assert.Null(RunRules.NextMagicTier(5));
        for (int t = 1; t <= RunRules.MaxMagicTier; t++) Assert.NotNull(NumberSpeech.Tier(t));
        Assert.True(NumberSpeech.CoinSpeakable(RunRules.LootCopper));
    }
}
