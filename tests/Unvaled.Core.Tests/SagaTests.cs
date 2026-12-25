using System;
using System.Collections.Generic;
using System.Linq;
using Unvaled.Core;
using Xunit;

public class SagaTests
{
    private static readonly string[] AllArenas = { "training", "wolves", "yard", "ridge", "nether", "bandits", "pit", "unknown" };

    [Fact]
    public void TheSameSeedTellsTheSameStory()
    {
        Assert.Equal(Tell(42), Tell(42));
        Assert.Contains(Enumerable.Range(1, 20), s => Tell((ulong)s) != Tell(42));
    }

    [Fact]
    public void ARunOpensWithItsThreadAndEachArrivalLeavesTheLastPlaceBehind()
    {
        var saga = new Saga(7);
        string opening = saga.Arrive("training", true, 1, false, null);
        Assert.DoesNotContain("Training", opening);   // the thread, not a place left behind
        string next = saga.Arrive("wolves", false, 1, false, null);
        Assert.Contains("the Training Grounds", next, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("the river", saga.Arrive("ridge", false, 2, true, SetPiece.RiverRaid));
    }

    [Fact]
    public void ANewTierCarriesTheThreadOn()
    {
        var saga = new Saga(3);
        saga.Arrive("training", true, 1, false, null);
        string same = saga.Arrive("wolves", false, 1, false, null), newTier = saga.Arrive("ridge", false, 2, true, null);
        Assert.Single(Sentences(same));
        Assert.True(Sentences(newTier).Length >= 2, newTier);
    }

    [Fact]
    public void ACampFollowsTheWaveAndNamesWhoComesNext()
    {
        var saga = new Saga(5);
        string champion = saga.Camp("ridge", 4, 4, false, 80, false);
        Assert.Contains("chief", champion);
        string boss = saga.Camp("ridge", 4, 4, true, 80, false);
        Assert.Contains("raiders", boss);
        Assert.DoesNotContain("chief", boss);
        for (int i = 0; i < 20; i++) Assert.Contains("wolves", saga.Camp("wolves", 2, 4, false, 80, false), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NoCampLineRepeatsTwiceInARow()
    {
        var saga = new Saga(11);
        string? last = null;
        for (int i = 0; i < 50; i++)
        {
            string line = saga.Camp("bandits", 2, 4, false, 80, false);
            Assert.NotEqual(last, line);
            last = line;
        }
    }

    [Fact]
    public void EverySetPieceIsLedInFromWhereTheTierEnded()
    {
        var saga = new Saga(1);
        foreach (SetPiece p in SetPieces.Rotation)
            Assert.Contains("Clansman Ridge", saga.Lead(p, "ridge"));
    }

    [Fact]
    public void EveryLineIsShortPlainAndCapitalised()
    {
        foreach (ulong seed in Enumerable.Range(1, 30).Select(i => (ulong)i))
        foreach (string line in Story(seed))
        {
            Assert.False(string.IsNullOrWhiteSpace(line));
            Assert.True(char.IsUpper(line[0]), line);
            Assert.DoesNotContain("{", line);
            Assert.DoesNotContain(";", line);
            foreach (string sentence in Sentences(line)) Assert.True(sentence.Split(' ').Length <= 16, "over 16 words: " + sentence);
        }
    }

    [Fact]
    public void SetPiecesArePickedAtRandomWithoutRepeatsInALap()
    {
        var offered = new List<SetPiece>();
        var rng = new Rng(9);
        var lap = Enumerable.Range(0, SetPieces.Rotation.Length).Select(_ => SetPieces.Next(offered, SetPieces.Rotation, rng)!.Value).ToList();
        Assert.Equal(SetPieces.Rotation.OrderBy(p => p), lap.OrderBy(p => p));
        var orders = Enumerable.Range(1, 10).Select(s =>
        {
            var o = new List<SetPiece>();
            var r = new Rng((ulong)s);
            return string.Join(",", Enumerable.Range(0, 6).Select(_ => SetPieces.Next(o, SetPieces.Rotation, r)));
        });
        Assert.True(orders.Distinct().Count() > 1);
    }

    private static string[] Sentences(string line) => line.Split(new[] { ". ", "? ", "! ", ": " }, StringSplitOptions.RemoveEmptyEntries);

    private static string Tell(ulong seed) => string.Join(" | ", Story(seed));

    private static IEnumerable<string> Story(ulong seed)
    {
        var saga = new Saga(seed);
        bool first = true;
        int tier = 1;
        foreach (string arena in AllArenas)
        {
            yield return saga.Arrive(arena, first, tier, !first && arena == "ridge", first ? (SetPiece?)null : SetPiece.Bakery);
            first = false;
            for (int wave = 2; wave <= 4; wave++)
                yield return saga.Camp(arena, wave, 4, wave == 4 && arena == "pit", wave == 3 ? 20 : 80, wave == 2);
            foreach (SetPiece p in SetPieces.Rotation) yield return saga.Lead(p, arena);
        }
    }
}
