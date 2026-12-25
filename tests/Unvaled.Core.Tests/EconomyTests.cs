using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class EconomyTests
{
    [Fact]
    public void EveryRewardIsAMultipleOfFive()
    {
        foreach (int tier in Enumerable.Range(1, 40))
        foreach (bool roulette in new[] { false, true })
        {
            foreach (KillKind k in Enum.GetValues<KillKind>())
            for (int streak = 1; streak <= 3; streak++)
                AssertCoin(Rewards.Kill(k, streak, tier, roulette));
            for (int w = 1; w <= 4; w++)
            {
                AssertCoin(Rewards.WaveClear(w, false, tier, roulette));
                AssertCoin(Rewards.WaveClear(w, true, tier, roulette));
            }
            AssertCoin(Rewards.RoundClear(tier, roulette));
            AssertCoin(Rewards.SkillBonus(tier, roulette));
            AssertCoin(Rewards.Loot(tier, roulette));
        }
        AssertCoin(Rewards.Showboat);
        AssertCoin(Rewards.Riposte);
    }

    private static void AssertCoin(int c)
    {
        Assert.True(c > 0 && c % 5 == 0, $"{c} is not a positive multiple of 5");
    }

    [Fact]
    public void TierOneMatchesTheIncomeTable()
    {
        Assert.Equal(5, Rewards.Kill(KillKind.Normal, 1, 1, false));
        Assert.Equal(15, Rewards.Kill(KillKind.Normal, 3, 1, false));
        Assert.Equal(20, Rewards.Kill(KillKind.Elite, 2, 1, false));
        Assert.Equal(50, Rewards.Kill(KillKind.Champion, 3, 1, false));
        Assert.Equal(15, Rewards.WaveClear(1, false, 1, false));
        Assert.Equal(25, Rewards.WaveClear(3, false, 1, false));
        Assert.Equal(50, Rewards.WaveClear(3, true, 1, false));
        Assert.Equal(50, Rewards.RoundClear(1, false));
    }

    [Fact]
    public void TierAndRouletteScaleAndRoundToFive()
    {
        Assert.Equal(55, Rewards.Kill(KillKind.Champion, 1, 2, false));     // 50 × 1.1
        Assert.Equal(270, Rewards.RoundClear(3, true));                     // 150 × 1.2 × 1.5
        Assert.Equal(10, Rewards.Kill(KillKind.Normal, 1, 4, true));        // 5 × 1.3 × 1.5 = 9.75 → 10
        Assert.Equal(5, Rewards.Kill(KillKind.Normal, 1, 5, false));        // 5 × 1.4 = 7 → 5
    }

    [Fact]
    public void SkillBonusAndLootScaleLikeEveryOtherPayout()
    {
        Assert.Equal(5, Rewards.SkillBonus(1, false));
        Assert.Equal(10, Rewards.SkillBonus(1, true));     // 5 × 1.5 = 7.5 → 10
        Assert.Equal(10, Rewards.SkillBonus(6, false));    // 5 × 1.5 = 7.5 → 10
        Assert.Equal(100, Rewards.Loot(1, false));
        Assert.Equal(120, Rewards.Loot(3, false));         // 100 × 1.2
        Assert.Equal(180, Rewards.Loot(3, true));          // 100 × 1.2 × 1.5
    }

    [Fact]
    public void WalletCapsAndReportsOverflow()
    {
        var w = new Wallet();
        var r = w.Deposit(1990);
        Assert.Equal(1990, r.Credited);
        Assert.False(r.Overflowed);
        r = w.Deposit(50);
        Assert.Equal(5, r.Credited);
        Assert.True(r.Overflowed);
        Assert.Equal(Wallet.Cap, w.Purse);
        Assert.Equal(2040, w.Earned);
        r = w.Deposit(5);
        Assert.Equal(0, r.Credited);
        Assert.True(r.Overflowed);
    }

    [Fact]
    public void WalletSpends()
    {
        var w = new Wallet();
        w.Deposit(100);
        Assert.False(w.TrySpend(150));
        Assert.Equal(100, w.Purse);
        Assert.True(w.TrySpend(40));
        Assert.Equal(60, w.Purse);
        Assert.Throws<ArgumentOutOfRangeException>(() => w.Deposit(-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.TrySpend(-5));
    }

    [Fact]
    public void StreakTiersAndReset()
    {
        var s = new Streak();
        int[] expected = { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3 };
        foreach (int tier in expected)
        {
            Assert.Equal(tier, s.Tier);
            s.OnKill();
        }
        s.OnDamaged();
        Assert.Equal(0, s.Kills);
        Assert.Equal(1, s.Tier);
    }

    [Fact]
    public void Prices()
    {
        Assert.Equal(40, Core.Prices.Heal(1));
        Assert.Equal(60, Core.Prices.Heal(3));
        Assert.Equal(90, Core.Prices.Heal(6));
        Assert.Equal(90, Core.Prices.Heal(30));
        Assert.Equal(150, Core.Prices.SecondWind);
        foreach (int t in Enumerable.Range(1, 30)) Assert.Equal(0, Core.Prices.Heal(t) % 5);
    }
}
