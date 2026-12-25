using Unvaled.Core;
using Xunit;
using static Unvaled.Core.Tests.TestData;

namespace Unvaled.Core.Tests;

/// <summary>Deviation 143: a rush enemy calls in its own voice, with a sound that is always loaded.</summary>
public class WarCallsTests
{
    [Fact]
    public void EveryExtraCallIsAlwaysLoaded() => Assert.All(WarCalls.Extra.Values, e => Assert.Contains(e, PersistentEvents));

    [Theory]
    [InlineData("SFX_effort_wolf_howling", "SFX_effort_wolf_Idle", "SFX_effort_wolf_preattack", "SFX_effort_wolf_howling")]
    [InlineData(null, "SFX_effort_netherwolf_aware", "SFX_effort_netherwolf_preattack", "SFX_effort_netherwolf_howling")]
    [InlineData(null, "SFX_effort_undead_aware", "SFX_effort_undead_preattack", "SFX_effort_undead_aware")]
    [InlineData("SFX_effort_netherbear_distracted", "SFX_effort_netherbear_preattack", "SFX_effort_netherbear_preattack", "SFX_effort_netherbear_distracted")]
    [InlineData(null, "SFX_effort_x_preattack", "SFX_effort_x_preattack", null)]
    [InlineData(null, null, null, null)]
    public void BeastsCallInTheirOwnVoiceNeverTheirWindUp(string? taunt, string? found, string? windUp, string? call)
    {
        for (ulong seed = 1; seed <= 20; seed++) Assert.Equal(call, WarCalls.Pick(taunt!, found!, windUp!, new Rng(seed)));
    }

    [Fact]
    public void PeopleTauntOrLaughAndTheGapStaysInRange()
    {
        var seen = new HashSet<string>();
        var rng = new Rng(3);
        for (int i = 0; i < 100; i++)
        {
            seen.Add(WarCalls.Pick("VO_effort_Bandit01_taunt", "VO_effort_warrior01_camp_found", "VO_effort_warrior01_preattack", rng));
            Assert.InRange(WarCalls.Gap(rng), 4f, 9f);
        }
        Assert.Equal(new[] { "VO_effort_Bandit01_taunt", "VO_effort_warrior01_GENERIC_laugh" }, seen.OrderBy(x => x, StringComparer.Ordinal));
    }
}
