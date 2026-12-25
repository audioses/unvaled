using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

public class FairnessTests
{
    [Fact]
    public void AtPressureTheGamesOwnCoordinatedWaitLetsSwingsOverlap()
    {
        var t = new TelegraphTimes { PreAttack = 1.2f, MaxSwing = 1.0f, AuthoredCoordinatedWait = 1f };
        Assert.Equal(0.7f, Fairness.CoordinatedWait(t, 0.7f), 3);                                              // default: the game's own, Hard's multiplier kept
        Assert.Equal(0.7f * Fairness.PressureWaitMul, Fairness.CoordinatedWait(t, 0.7f, PressureLevel.Pressure), 3);   // Pressure: past the game
    }

    [Fact]
    public void BossSideSwipesWindUpAtLeastTwoSecondsNeverShorter()
    {
        Assert.Equal(2f, Fairness.SideSwipeWindUp(1f));   // the General's authored 1.0 s
        Assert.Equal(3f, Fairness.SideSwipeWindUp(3f));   // never lowered
    }

    [Fact]
    public void CoordinatedWaitIsTheGamesOwnAndPressureShortensIt()
    {
        var times = new[]
        {
            new TelegraphTimes { PreAttack = 0.6f, PreCombo = 0.8f, PreSideSwipe = 0f, MaxSwing = 0.4f, AuthoredCoordinatedWait = 0.5f },
            new TelegraphTimes { PreAttack = 1.2f, PreCombo = 0f, PreSideSwipe = 1.4f, MaxSwing = 1.0f, AuthoredCoordinatedWait = 3f },
            new TelegraphTimes { PreAttack = 0.3f, MaxSwing = 0.6f, AuthoredCoordinatedWait = 0f },
        };
        foreach (var t in times)
        foreach (float mul in new[] { 0f, 0.5f, 1.0f, 1.5f, 2.5f })   // includes the shipped Hard/Normal/Easy multipliers
        {
            Assert.Equal(t.AuthoredCoordinatedWait * mul, Fairness.CoordinatedWait(t, mul), 4);   // the game's own, as in the story
            Assert.Equal(t.AuthoredCoordinatedWait * mul * Fairness.PressureWaitMul, Fairness.CoordinatedWait(t, mul, PressureLevel.Pressure), 4);
        }
    }

    [Fact]
    public void AuthoredValuesPassEvenOutsideTheModLimits()
    {
        var authored = Authored();
        authored.CounterChance = 1f;      // the game's own knight in level 67 always counters
        authored.HitResist = 3;
        authored.CooldownMin = 0.5f;
        authored.PostBlock = 0.2f;
        AssertSame(authored, Fairness.Clamp(authored, authored.Clone()));
        AssertSame(authored, Fairness.Clamp(authored, authored.Clone(), PressureLevel.Pressure));
    }

    [Fact]
    public void ModValuesAreClamped()
    {
        var authored = Authored();
        var req = authored.Clone();
        req.CounterChance = 0.9f;
        req.HitResist = 5;
        req.CooldownMin = 0.5f;
        req.CooldownMax = 1f;
        req.PostBlock = 0.1f;
        req.BlockChance = 1.5f;
        var r = Fairness.Clamp(authored, req);
        Assert.Equal(Fairness.MaxCounter, r.CounterChance);
        Assert.Equal(Fairness.MaxHitResist, r.HitResist);
        Assert.Equal(Fairness.MinCooldown, r.CooldownMin);
        Assert.Equal(Fairness.MinCooldown, r.CooldownMax);
        Assert.Equal(Fairness.MinPostBlock, r.PostBlock);
        Assert.Equal(1f, r.BlockChance);
        Assert.Equal(0.9f, req.CounterChance);   // inputs are not mutated
        // At Pressure only the cooldown floor moves.
        r = Fairness.Clamp(authored, req, PressureLevel.Pressure);
        Assert.Equal(Fairness.PressureMinCooldown, r.CooldownMin);
        Assert.Equal(Fairness.PressureMinCooldown, r.CooldownMax);
        Assert.Equal(Fairness.MaxCounter, r.CounterChance);
        Assert.Equal(Fairness.MinPostBlock, r.PostBlock);
    }

    private const PressureLevel L = PressureLevel.Learning, P = PressureLevel.Pressure;
    private static readonly Threat[] None = new Threat[0];
    private static Threat At(float bearing, int slot = 0, float until = float.PositiveInfinity) => new(bearing, slot, until);

    [Theory]
    [InlineData(1, RecordBook.Normal, false, PressureMode.Auto, PressureLevel.Learning)]
    [InlineData(2, RecordBook.Normal, false, PressureMode.Auto, PressureLevel.Learning)]
    [InlineData(2, RecordBook.Easy, false, PressureMode.Auto, PressureLevel.Learning)]
    [InlineData(1, RecordBook.Hard, false, PressureMode.Auto, PressureLevel.Learning)]
    [InlineData(2, RecordBook.Hard, false, PressureMode.Auto, PressureLevel.Pressure)]
    [InlineData(3, RecordBook.Easy, false, PressureMode.Auto, PressureLevel.Pressure)]
    [InlineData(1, RecordBook.Easy, true, PressureMode.Auto, PressureLevel.Pressure)]     // Chaos always
    [InlineData(6, RecordBook.Hard, true, PressureMode.Off, PressureLevel.Learning)]
    [InlineData(1, RecordBook.Easy, false, PressureMode.Always, PressureLevel.Pressure)]
    public void PressureComesWithTierDifficultyAndChaos(int tier, int difficulty, bool chaos, PressureMode mode, PressureLevel expected)
    {
        Assert.Equal(expected, Fairness.PressureAt(tier, difficulty, chaos, mode));
    }

    [Fact]
    public void SidesAreSlotsOrSixtyDegreesApart()
    {
        Assert.True(Fairness.SameSide(At(10f), At(-40f)));        // 50 degrees
        Assert.False(Fairness.SameSide(At(10f), At(-50f)));       // 60
        Assert.True(Fairness.SameSide(At(170f), At(-170f)));      // 20, across the back
        Assert.False(Fairness.SameSide(At(0f, 1), At(0f, 2)));    // two melee slots, whatever the angle
        Assert.True(Fairness.SameSide(At(0f, 2), At(90f, 2)));
        Assert.True(Fairness.SameSide(At(0f, 2), At(30f)));       // a slot and a thrower: by bearing
    }

    [Fact]
    public void LearningKeepsOneThreatAtATimeWithAOneSecondGap()
    {
        Assert.True(Fairness.MayWindUp(L, 10f, At(0f), None));
        Assert.False(Fairness.MayWindUp(L, 10f, At(0f), new[] { At(180f) }));   // anyone else live, from any side
        float until = Fairness.NextProjectileAt(L, 10f, 7f, 7f);                // an axe from 7 m lands at 11 s
        Assert.Equal(11f + Fairness.ProjectileGap, until, 4);
        var axe = new[] { At(180f, 0, until) };
        Assert.False(Fairness.MayWindUp(L, 11.5f, At(0f), axe));
        Assert.True(Fairness.MayWindUp(L, until, At(0f), axe));
        Assert.Equal(ProjectileCall.Crowded, Fairness.AtRelease(L, 11.5f, At(0f), axe, false, 0f, 20f, 7f));
    }

    [Fact]
    public void PressureLetsTwoShareAMomentFromDifferentSidesOnly()
    {
        float until = Fairness.NextProjectileAt(P, 10f, 7f, 7f);
        Assert.Equal(11f + Fairness.PressureGap, until, 4);
        var axe = new[] { At(0f, 0, until) };
        Assert.True(Fairness.MayWindUp(P, 10.5f, At(90f), axe));           // a second projectile from another direction
        Assert.False(Fairness.MayWindUp(P, 10.5f, At(30f), axe));          // never from the same side
        Assert.True(Fairness.MayWindUp(P, until, At(30f), axe));           // once it lands plus half a second
        Assert.False(Fairness.MayWindUp(P, 10.5f, At(180f), new[] { At(0f), At(90f) }));   // never a third
        Assert.Equal(ProjectileCall.Release, Fairness.AtRelease(P, 10.5f, At(90f), axe, false, 0f, 20f, 7f));
        Assert.Equal(ProjectileCall.Crowded, Fairness.AtRelease(P, 10.5f, At(20f), axe, false, 0f, 20f, 7f));
    }

    [Fact]
    public void AWindUpJustLetStartHoldsItsSideBack()
    {
        // The drawer's new state shows a frame late: it counts until the settle, at Learning from every side.
        var drawer = new[] { At(0f, 0, 10f + Fairness.WindUpSettle) };
        Assert.False(Fairness.MayWindUp(L, 10.1f, At(120f), drawer));
        Assert.Equal(ProjectileCall.Crowded, Fairness.AtRelease(L, 10.1f, At(120f), drawer, false, 0f, 20f, 7f));
        Assert.True(Fairness.MayWindUp(L, 10f + Fairness.WindUpSettle, At(120f), drawer));
        // At Pressure the settle no longer blocks a second wind-up on another side.
        Assert.True(Fairness.MayWindUp(P, 10.1f, At(120f), drawer));
        Assert.False(Fairness.MayWindUp(P, 10.1f, At(20f), drawer));
    }

    [Fact]
    public void OneChargeAtATimeWithRoomToShieldBetween()
    {
        const float never = float.MinValue;
        Assert.True(Fairness.MayCharge(L, 10f, At(0f, 1), None, never));
        Assert.False(Fairness.MayCharge(L, 10f, At(0f, 1), new[] { At(0f, 3) }, never));   // another attack is live
        // The last charge's attack ended at 10 s: the next waits the level's gap.
        Assert.False(Fairness.MayCharge(L, 10.5f, At(0f, 1), None, 10f));
        Assert.True(Fairness.MayCharge(L, 10f + Fairness.ProjectileGap, At(0f, 1), None, 10f));
        Assert.False(Fairness.MayCharge(P, 10.4f, At(0f, 1), None, 10f));
        Assert.True(Fairness.MayCharge(P, 10f + Fairness.PressureGap, At(0f, 1), None, 10f));
        // At Pressure a charge to the left slot may run while the right slot swings; never into its own side.
        Assert.True(Fairness.MayCharge(P, 10f, At(0f, 1), new[] { At(0f, 3) }, never));
        Assert.False(Fairness.MayCharge(P, 10f, At(0f, 1), new[] { At(10f) }, never));
    }

    // Deviation 140: any number may run in together; no two blows land closer than one turn of the shield.
    [Fact]
    public void RushChargesRunTogetherButLandApart()
    {
        Assert.True(Fairness.MayJoinCharges(5f, Array.Empty<float>()));
        Assert.False(Fairness.MayJoinCharges(5.5f, new[] { 5f }));
        Assert.False(Fairness.MayJoinCharges(4.5f, new[] { 5f }));   // a faster one may not catch it up either
        Assert.True(Fairness.MayJoinCharges(5f + 2 * Fairness.RushChargeGap, new[] { 5f, 5f + Fairness.RushChargeGap - 0.01f }));
        Assert.True(Fairness.RushChargeGap > Fairness.PressureGap);
    }

    [Fact]
    public void AHeardDrawIsNeverCrowded()
    {
        foreach (PressureLevel level in new[] { L, P })
        {
            // Other attacks went live during the draw: the throw the player heard being readied still comes.
            Assert.Equal(ProjectileCall.Release, Fairness.AtRelease(level, 11f, At(0f), new[] { At(0f), At(5f) }, true, 1f, 7f, 7f));
            // But it still has to be shieldable.
            Assert.Equal(ProjectileCall.TooClose, Fairness.AtRelease(level, 11f, At(0f), new[] { At(0f) }, true, 0.2f, 3f, 7f));
        }
    }

    [Theory]
    [InlineData(0f, 5f, 7f, ProjectileCall.TooClose)]    // a charge-throw has no wind-up: 0.71 s from 5 m
    [InlineData(0f, 7.5f, 7f, ProjectileCall.Release)]   // 1.07 s
    [InlineData(1.2f, 5f, 10f, ProjectileCall.Release)]  // an archer's draw counts as its wind-up
    [InlineData(0.02f, 6f, 10f, ProjectileCall.TooClose)] // a draw dropped by a full sound pool is no warning
    [InlineData(3f, 1f, 0f, ProjectileCall.TooClose)]    // never moves, never lands: dropped, so it cannot hold every later throw back
    public void ThrownWeaponsGiveTheFullWarningAtEveryLevel(float windUp, float distance, float speed, ProjectileCall expected)
    {
        foreach (PressureLevel level in new[] { L, P })
        {
            Assert.Equal(expected, Fairness.AtRelease(level, 0f, At(0f), None, false, windUp, distance, speed));
            Assert.Equal(expected, Fairness.AtRelease(level, 0f, At(0f), new[] { At(0f) }, true, windUp, distance, speed));
        }
    }

    [Fact]
    public void MinReleaseDistanceIsTheEdge()
    {
        foreach (float speed in new[] { 6f, 7f, 10f })
        foreach (float windUp in new[] { 0f, 0.3f, 0.9f })
        foreach (PressureLevel level in new[] { L, P })
        {
            float d = Fairness.MinReleaseDistance(speed, windUp);
            Assert.Equal(ProjectileCall.Release, Fairness.AtRelease(level, 0f, At(0f), None, false, windUp, d, speed));
            Assert.Equal(ProjectileCall.TooClose, Fairness.AtRelease(level, 0f, At(0f), None, false, windUp, d - 0.05f, speed));
        }
        Assert.Equal(0f, Fairness.MinReleaseDistance(7f, 3f));
    }

    internal static void AssertSame(EnemyTuning a, EnemyTuning b)
    {
        foreach (var f in typeof(EnemyTuning).GetFields())
            Assert.True(Equals(f.GetValue(a), f.GetValue(b)), $"{f.Name}: {f.GetValue(a)} vs {f.GetValue(b)}");
    }
}
