using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class GearRollerTests
{
    private static readonly Kit Start = new("Weapon_Sword_Tier_2_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER");

    private static IEnumerable<RunAddress> Addresses() =>
        from t in new[] { 1, 2, 5 } from r in Enumerable.Range(1, 5) from w in Enumerable.Range(1, 3) select At(t, r, w);

    [Fact]
    public void NeverOffersTheCurrentWeaponAndOnlyDescribedItemsInTheWindow()
    {
        var rng = new Rng(17);
        foreach (var at in Addresses())
        foreach (var weapon in Gear.Weapons.Where(w => w.Cost <= Gear.WeaponCostCap(at)))
        for (int i = 0; i < 20; i++)
        {
            var kit = Start with { Weapon = weapon.Asset };
            var (w, a) = GearRoller.Offer(at, kit, rng);
            Assert.NotNull(w);
            Assert.NotEqual(kit.Weapon, w);
            var wi = Gear.Weapons.Single(g => g.Asset == w);
            Assert.True(wi.Cost <= Gear.NextWeaponCap(Gear.WeaponCostCap(at)));   // a step up at most
            if (a != null)
            {
                Assert.NotEqual(kit.Armour, a);
                Assert.True(Gear.Armours.Single(g => g.Asset == a).Cost <= Gear.ArmourCostCap(at));
            }
        }
    }

    [Theory]
    [InlineData(1, 1, 60, 60)]
    [InlineData(1, 2, 60, 60)]
    [InlineData(1, 3, 150, 150)]
    [InlineData(1, 4, 150, 150)]
    [InlineData(1, 5, 300, 250)]
    [InlineData(2, 1, int.MaxValue, int.MaxValue)]
    public void TierWindows(int t, int r, int weaponCap, int armourCap)
    {
        Assert.Equal(weaponCap, Gear.WeaponCostCap(At(t, r, 1)));
        Assert.Equal(armourCap, Gear.ArmourCostCap(At(t, r, 1)));
    }

    [Fact]
    public void FirstWindowMatchesTheDesignList()
    {
        var at = At(1, 1, 1);
        Assert.Equal(new[] { "Weapon_Axe_Tier_3_PLAYER", "Weapon_Hammer_Tier_3_PLAYER", "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_3_heavy_PLAYER" },
            Gear.Weapons.Where(w => w.Cost <= Gear.WeaponCostCap(at)).Select(w => w.Asset).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(new[] { "Armour_Heavy_Tier_2_PLAYER", "Armour_Light_Tier_1_PLAYER" },
            Gear.Armours.Where(a => a.Cost <= Gear.ArmourCostCap(at)).Select(a => a.Asset).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void DifferentArchetypeAboutSeventyPercent()
    {
        var rng = new Rng(2024);
        var at = At(2, 1, 1);   // full pool: same-archetype alternatives exist for a light blade
        int different = 0;
        const int n = 10_000;
        for (int i = 0; i < n; i++)
        {
            var (w, _) = GearRoller.Offer(at, Start, rng);
            if (Gear.Find(w!)!.Archetype != Archetype.LightBlade) different++;
        }
        Assert.InRange(different / (double)n, 0.67, 0.73);
    }

    [Fact]
    public void NeverTouchesTheShield()
    {
        // Offer returns only (weapon, armour); no shield asset ever comes out of it.
        var rng = new Rng(4);
        for (int i = 0; i < 1000; i++)
        {
            var (w, a) = GearRoller.Offer(At(2, 3, 2), Start, rng);
            Assert.DoesNotContain("Shield", w ?? "");
            Assert.DoesNotContain("Shield", a ?? "");
        }
    }

    [Fact]
    public void BowLadder()
    {
        Assert.Equal("Weapon_Bow_Tier_2_PLAYER", GearRoller.NextBow(Kit.DefaultBow));
        Assert.Equal("Weapon_Bow_Tier_3_PLAYER", GearRoller.NextBow("Weapon_Bow_Tier_2_PLAYER"));
        Assert.Null(GearRoller.NextBow("Weapon_Bow_Tier_3_PLAYER"));
        Assert.Equal(Gear.BowLadder.OrderBy(b => b.Cost), Gear.BowLadder);
    }

    [Fact]
    public void StepUpClimbsEachKindAndStopsAtTheTop()
    {
        var k = new Kit("Weapon_Sword_Tier_3_heavy_PLAYER", "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER");
        k = GearRoller.StepUp(k);
        Assert.Equal("Weapon_Axe_Tier_5_PLAYER", k.Weapon);        // the heavy sword goes on to the heavy blades
        Assert.Equal("Armour_Light_Tier_5_PLAYER", k.Armour);      // light stays light
        Assert.Equal("Shield_Wood_Tier_3_PLAYER", k.Shield);
        Assert.Equal(Kit.DefaultBow, k.Bow);
        for (int i = 0; i < 6; i++) k = GearRoller.StepUp(k);
        Assert.Equal("Weapon_Axe_Tier_6_PLAYER", k.Weapon);
        Assert.Equal("Armour_Light_Tier_5_PLAYER", k.Armour);
        Assert.Equal("Shield_Wood_Tier_5_PLAYER", k.Shield);
        Assert.Equal("Weapon_Hammer_Tier_6_PLAYER", GearRoller.StepUp(new Kit("Weapon_Hammer_Tier_3_PLAYER", "Armour_Heavy_Tier_2_PLAYER", "Shield_Wood_Tier_2_PLAYER")).Weapon);
    }

    // Deviation 136: each starter climbs its own branch and keeps its top; both sword branches start on the sturdy sword.
    [Theory]
    [InlineData("short sword", "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_4_light_PLAYER", "Weapon_Sword_Tier_6_light_PLAYER", "Weapon_Sword_Tier_6_light_PLAYER")]
    [InlineData("light blade", "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_4_PLAYER", "Weapon_Sword_Tier_5_PLAYER", "Weapon_Sword_Tier_6_PLAYER")]
    [InlineData(null, "Weapon_Sword_Tier_2_PLAYER", "Weapon_Sword_Tier_4_PLAYER", "Weapon_Sword_Tier_5_PLAYER", "Weapon_Sword_Tier_6_PLAYER")]
    [InlineData("heavy sword", "Weapon_Sword_Tier_3_heavy_PLAYER", "Weapon_Axe_Tier_5_PLAYER", "Weapon_Axe_Tier_6_PLAYER", "Weapon_Axe_Tier_6_PLAYER")]
    [InlineData("battle axe", "Weapon_Axe_Tier_3_PLAYER", "Weapon_Axe_Tier_5_PLAYER", "Weapon_Axe_Tier_6_PLAYER", "Weapon_Axe_Tier_6_PLAYER")]
    [InlineData("hammer", "Weapon_Hammer_Tier_3_PLAYER", "Weapon_Hammer_Tier_6_PLAYER", "Weapon_Hammer_Tier_6_PLAYER", "Weapon_Hammer_Tier_6_PLAYER")]
    public void EachStarterClimbsItsOwnBranch(string? branch, string start, string t2, string t3, string t4)
    {
        var k = new Kit(start, "Armour_Light_Tier_1_PLAYER", "Shield_Wood_Tier_2_PLAYER");
        var seen = new List<string>();
        for (int i = 0; i < 3; i++) { k = GearRoller.StepUp(k, branch); seen.Add(k.Weapon); }
        Assert.Equal(new[] { t2, t3, t4 }, seen);
    }

    [Fact]
    public void ShieldLadder()
    {
        Assert.Equal("Shield_Wood_Tier_3_PLAYER", GearRoller.NextShield("Shield_Wood_Tier_2_PLAYER"));
        Assert.Equal("Shield_Metal_Tier_4_PLAYER", GearRoller.NextShield("Shield_Wood_Tier_3_PLAYER"));
        Assert.Equal("Shield_Wood_Tier_5_PLAYER", GearRoller.NextShield("Shield_Metal_Tier_4_PLAYER"));
        Assert.Null(GearRoller.NextShield("Shield_Wood_Tier_5_PLAYER"));
        Assert.Equal("Shield_Wood_Tier_2_PLAYER", GearRoller.NextShield("Shield_Wood_Tier_1_PLAYER"));
    }

    [Fact]
    public void StockBuysBackWhatBrokeAtItsOwnCost()
    {
        var kit = Start with { Weapon = "Weapon_Hammer_Tier_3_PLAYER" };
        var (w, a) = GearRoller.Stock(At(1, 2, 1), kit, "Weapon_Sword_Tier_6_PLAYER", "Armour_Heavy_Tier_5_PLAYER", new Rng(1));
        Assert.Equal("Weapon_Sword_Tier_6_PLAYER", w);   // above the Tier 1 round 2 cap: a buy-back is not a roll
        Assert.Equal("Armour_Heavy_Tier_5_PLAYER", a);
        Assert.Equal("Your old refined arming sword, 300 copper.", Phrases.BuyBack("refined arming sword", 300));
        Assert.Equal("Your old refined arming sword is for sale.", Phrases.SmithHas("refined arming sword"));
    }

    [Fact]
    public void EarlyOffersSometimesStepUpAPrice()
    {
        var rng = new Rng(3);
        var at = At(1, 1, 1);
        var costs = Enumerable.Range(0, 400).Select(_ => Gear.Find(GearRoller.Offer(at, Start, rng).weapon!)!.Cost).ToList();
        double up = costs.Count(c => c > Gear.WeaponCostCap(at)) / (double)costs.Count;
        Assert.InRange(up, 0.1, 0.3);   // StepUpChance, less the step-ups that rolled a cheap weapon anyway
        Assert.All(costs, c => Assert.True(c <= Gear.NextWeaponCap(Gear.WeaponCostCap(at))));
    }

    [Fact]
    public void StockRollsOneOfEachNeverWhatYouHold()
    {
        var rng = new Rng(5);
        foreach (var at in Addresses())
        for (int i = 0; i < 20; i++)
        {
            // Nothing broke, or what broke is held again (taken back from an offer): a roll.
            var (w, a) = GearRoller.Stock(at, Start, i % 2 == 0 ? null : Start.Weapon, i % 2 == 0 ? null : Start.Armour, rng);
            Assert.NotNull(w); Assert.NotNull(a);
            Assert.NotEqual(Start.Weapon, w);
            Assert.NotEqual(Start.Armour, a);
            var next = RunRules.NextRound(at, out _);   // stock is bought for the round ahead
            Assert.True(Gear.Find(w).Cost <= Gear.NextWeaponCap(Gear.WeaponCostCap(next)));
            Assert.True(Gear.Find(a).Cost <= Gear.ArmourCostCap(next));
        }
    }

    [Fact]
    public void StockIsCappedByTheRoundAheadNotTheOneJustFought()
    {
        var rng = new Rng(3);
        // The Tier 1 round 2 shop stocks for round 3 (cap 150), above round 2's own cap of 60.
        var stock = Enumerable.Range(0, 50).Select(_ => GearRoller.Stock(At(1, 2, 4), Start, null, null, rng)).ToList();
        Assert.Contains(stock, s => Gear.Find(s.weapon).Cost > 60);
        Assert.Contains(stock, s => Gear.Find(s.armour).Cost > 60);
    }

    [Fact]
    public void Deterministic()
    {
        Assert.Equal(Offers(9), Offers(9));
    }

    private static List<string> Offers(ulong seed)
    {
        var rng = new Rng(seed);
        return Enumerable.Range(0, 50).Select(_ => GearRoller.Offer(At(1, 3, 1), Start, rng)).Select(o => o.weapon + "|" + o.armour).ToList();
    }
}
