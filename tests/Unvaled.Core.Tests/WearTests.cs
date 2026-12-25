using System.Linq;
using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

// MILESTONE-3 §6.2: a small break chance at camp entry, growing with the waves held.
public class WearTests
{
    private static RunState Held(int weaponWaves, int armourWaves, RunAddress at = default)
    {
        var r = new RunState { Kit = new Kit("Weapon_Sword_Tier_2_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER"), At = at };
        r.WeaponWaves = weaponWaves; r.ArmourWaves = armourWaves;
        return r;
    }

    [Theory]
    [InlineData(0, 0f)]
    [InlineData(3, 0.02f)]
    [InlineData(7, 0.08f)]
    [InlineData(15, 0.20f)]
    [InlineData(40, 0.20f)]   // capped
    public void ChanceGrowsWithWavesHeldAndIsCapped(int held, float p)
    {
        Assert.Equal(p, Wear.Chance(held, GearSlot.Weapon), 4);
        Assert.Equal(p * 0.75f, Wear.Chance(held, GearSlot.Armour), 4);
        Assert.Equal(0f, Wear.Chance(held, GearSlot.Shield));   // the shield never wears
    }

    [Fact]
    public void ConditionWordsFollowTheChance()
    {
        Assert.Equal(Condition.Solid, Wear.ConditionOf(0.049f));
        Assert.Equal(Condition.Worn, Wear.ConditionOf(0.05f));
        Assert.Equal(Condition.Worn, Wear.ConditionOf(0.119f));
        Assert.Equal(Condition.Creaking, Wear.ConditionOf(0.12f));
    }

    [Fact]
    public void ChampionWavesCountTwoAndANewItemStartsAtZero()
    {
        var r = Held(4, 4);
        Wear.Add(r, At(1, 1, 4));
        Assert.Equal(6, Wear.Held(r, GearSlot.Weapon));
        r.Kit = new Kit("Weapon_Axe_Tier_2_PLAYER", r.Kit.Armour, r.Kit.Shield);   // a take, break or purchase
        Assert.Equal(0, Wear.Held(r, GearSlot.Weapon));
        Assert.Equal(6, Wear.Held(r, GearSlot.Armour));
        Wear.Add(r, At(1, 2, 1));
        Assert.Equal(1, Wear.Held(r, GearSlot.Weapon));
        Assert.Equal(7, Wear.Held(r, GearSlot.Armour));
    }

    [Fact]
    public void AnItemTakenBackStartsAtZero()
    {
        var r = Held(10, 10);
        string a = r.Kit.Weapon;
        r.Kit = new Kit("Weapon_Axe_Tier_2_PLAYER", r.Kit.Armour, r.Kit.Shield);   // bought B, no wave cleared
        r.Kit = new Kit(a, r.Kit.Armour, r.Kit.Shield);                           // then A offered back and taken
        Assert.Equal(0, Wear.Held(r, GearSlot.Weapon));
        Assert.Equal(10, Wear.Held(r, GearSlot.Armour));
        r.Kit = new Kit(r.Kit.Weapon, r.Kit.Armour, "Shield_Wood_Tier_1_PLAYER");   // the shield never wears
        Assert.Equal(10, Wear.Held(r, GearSlot.Armour));
    }

    [Fact]
    public void CreakingIsWarnedOnlyOnTheCampItIsReached()
    {
        // Weapon p reaches 0.12 at 10 waves held (worn from 5); armour at 13 (worn from 7).
        Assert.Equal(Condition.Worn, Wear.ConditionOf(Held(5, 7), GearSlot.Weapon));
        Assert.Equal(Condition.Worn, Wear.ConditionOf(Held(5, 7), GearSlot.Armour));
        Assert.Equal(Condition.Solid, Wear.ConditionOf(Held(4, 6), GearSlot.Armour));
        Assert.False(Wear.JustCreaked(Held(9, 0, At(1, 2, 3)), GearSlot.Weapon));
        Assert.True(Wear.JustCreaked(Held(10, 0, At(1, 2, 3)), GearSlot.Weapon));
        Assert.False(Wear.JustCreaked(Held(11, 0, At(1, 2, 4)), GearSlot.Weapon));
        Assert.True(Wear.JustCreaked(Held(11, 0, At(1, 3, 1)), GearSlot.Weapon));   // the champion's 2 crossed it
        Assert.True(Wear.JustCreaked(Held(0, 13, At(1, 2, 3)), GearSlot.Armour));
    }

    [Fact]
    public void MercyAndAFreshKitNeverBreak()
    {
        var rng = new Rng(7);
        for (int i = 0; i < 500; i++)
        {
            Assert.Null(Wear.Roll(Held(40, 40), true, rng));
            Assert.Null(Wear.Roll(Held(1, 1), false, rng));   // 0% until 2 waves held
        }
        Assert.True(Wear.Mercy(At(1, 1, 1), At(1, 1, 1), 100));   // the run's first camp
        Assert.True(Wear.Mercy(At(2, 1, 2), At(1, 1, 1), 34));
        Assert.False(Wear.Mercy(At(2, 1, 2), At(1, 1, 1), 35));
    }

    [Fact]
    public void RollIsSeededWeaponFirstAndAtMostOne()
    {
        GearSlot?[] Run(ulong seed)
        {
            var rng = new Rng(seed);
            return Enumerable.Range(0, 400).Select(_ => Wear.Roll(Held(40, 40), false, rng)).ToArray();
        }
        Assert.Equal(Run(11), Run(11));
        GearSlot?[] rolls = Run(11);
        int weapon = rolls.Count(s => s == GearSlot.Weapon), armour = rolls.Count(s => s == GearSlot.Armour);
        Assert.InRange(weapon, 50, 110);                 // ~20% of 400
        Assert.InRange(armour, 25, 80);                  // ~0.8 × 15% of 400
        Assert.DoesNotContain(rolls, s => s == GearSlot.Shield);
    }

    [Fact]
    public void ReplacementIsNeverTheBrokenItemAndFitsTheCap()
    {
        var rng = new Rng(3);
        var r = Held(0, 0);
        for (int i = 0; i < 200; i++)
        {
            string w = Wear.Replacement(GearSlot.Weapon, At(1, 1, 2), r.Kit, rng);
            string a = Wear.Replacement(GearSlot.Armour, At(1, 1, 2), r.Kit, rng);
            Assert.NotNull(w); Assert.NotNull(a);
            Assert.NotEqual(r.Kit.Weapon, w);
            Assert.NotEqual(r.Kit.Armour, a);
            Assert.True(Gear.Find(a).Cost <= Gear.ArmourCostCap(At(1, 1, 2)));
        }
    }

    [Fact]
    public void LinesNameTheItemsLiterally()
    {
        Assert.Equal("Your refined arming sword is creaking.", Phrases.Condition("refined arming sword", Condition.Creaking));
        Assert.Equal("Your padded armour is solid.", Phrases.Condition("padded armour", Condition.Solid));
        Assert.Equal("Your refined arming sword broke. Now: war hammer.", Phrases.Broke("refined arming sword", "war hammer", true));
        Assert.Equal("Your padded armour broke. Now: basic chain armour.", Phrases.Broke("padded armour", "basic chain armour", false));
    }
}
