using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class ClipOverrideTests
{
    [Fact]
    public void ValidOverridesApplyAndBadOnesAreReported()
    {
        var errors = new List<string>();
        var map = Clips.ParseOverrides(" ReadyPrompt=VO_menu_select_narrator ; Nope=SFX_menu_accept;MenuEnd=VO_made_up; ;Quit", errors);
        Assert.Equal("VO_menu_select_narrator", Assert.Single(map).Value);
        Assert.Equal(3, errors.Count);
    }

    [Fact]
    public void EmptySpecIsNothing()
    {
        var errors = new List<string>();
        Assert.Empty(Clips.ParseOverrides("", errors));
        Assert.Empty(Clips.ParseOverrides(null!, errors));
        Assert.Empty(errors);
    }

    [Fact]
    public void NumericCueNamesAreRejected()
    {
        var errors = new List<string>();
        Assert.Empty(Clips.ParseOverrides("9999=SFX_menu_accept", errors));
        Assert.Single(errors);
    }
}

public class ArenaRotationTests
{
    private static readonly string[] Default =
        { "Player_Equipment_DEMO", "CH02_06a_combat_wolves", "CH06_03_combat_stores", "CH03_10_combat_clansman", "CH07_04_prize" };

    [Fact]
    public void FirstAndLastStayAndTheMiddleIsAShuffle()
    {
        var seen = new HashSet<string>();
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var r = ArenaRotation.Build(Default, true, new Rng(seed), null);
            Assert.Equal(Default[0], r[0]);
            Assert.Equal(Default[^1], r[^1]);
            Assert.Equal(Default.OrderBy(x => x), r.OrderBy(x => x));
            seen.Add(string.Join(",", r));
        }
        Assert.True(seen.Count > 1);
        Assert.Equal(Default, ArenaRotation.Build(Default, false, new Rng(1), null));
    }

    [Fact]
    public void UnknownAndRepeatedScenesAreDroppedWithAnError()
    {
        var errors = new List<string>();
        var r = ArenaRotation.Build(new[] { "Player_Equipment_DEMO", "CH05_02_hub_greely", "CH07_04_prize", "CH07_04_prize", " " }, true, new Rng(1), errors);
        Assert.Equal(new[] { "Player_Equipment_DEMO", "CH07_04_prize" }, r);
        Assert.Equal(2, errors.Count);
        Assert.Equal("VO_interact_stats_OF_TWO_narrator", NumberSpeech.OfN(r.Length));   // the denominator follows the list
    }
}
