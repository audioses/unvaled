using System.Runtime.CompilerServices;
using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

internal static class TestSetup
{
    // MILESTONE-3 §4.1: exact-match tests read each line's first variant.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void ExactText() => Phrases.Variants = false;
#pragma warning restore CA2255
}

// Turns the variants on for its own tests, so it runs alone, after the parallel tests.
[CollectionDefinition("Phrases.Variants", DisableParallelization = true)]
public class VariantsCollection { }

[Collection("Phrases.Variants")]
public class VariantsTests
{
    private static List<string> Said(Func<string> line, Func<int, int> roll, int times)
    {
        Func<int, int> was = Phrases.Roll;
        Phrases.Variants = true;
        Phrases.Roll = roll;
        try { return Enumerable.Range(0, times).Select(_ => line()).ToList(); }
        finally
        {
            Phrases.Variants = false;
            Phrases.Roll = was;
        }
    }

    // Playtest: the frequent lines are short facts now, one wording each; Pick stays for any line that wants variety.
    [Fact]
    public void NeverTheSameVariantTwiceInARow()
    {
        List<string> said = Said(() => Phrases.Pick("a", "b", "c"), n => 0, 6);   // the roll keeps landing on the last one
        for (int i = 1; i < said.Count; i++) Assert.NotEqual(said[i - 1], said[i]);
    }

    [Fact]
    public void OffSaysTheFirstVariant() => Assert.Equal("a", Phrases.Pick("a", "b"));

    [Fact]
    public void FrequentLinesAreShortFacts()
    {
        Assert.Equal("25 copper.", Phrases.WaveReward(25, false));
        Assert.Equal("Perfect. 40 copper.", Phrases.WaveReward(40, true));
        Assert.Equal("Wave 3 of 4 next.", Phrases.Ready(3, 4));
        Assert.Equal("Champion next.", Phrases.Ready(4, 4));
        Assert.Equal("On offer: quality plate armour.", Phrases.OfferPrompt("quality plate armour"));
        Assert.Equal("Took the refined war hammer.", Phrases.Taken("refined war hammer"));
    }
}
