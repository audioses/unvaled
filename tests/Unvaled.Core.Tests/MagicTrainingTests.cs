using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

/// <summary>NEXT-MILESTONE §3: the magic step's tracks, tiers, spoils and record tags.</summary>
public class MagicTrainingTests
{
    [Theory]
    [InlineData(MagicTrack.Earn, 2, 0, 0, 0, "")]
    [InlineData(MagicTrack.None, 2, 0, 0, 0, "none")]
    [InlineData(MagicTrack.Flame, 2, 2, 0, 2, "flame2")]
    [InlineData(MagicTrack.Wall, 3, 0, 3, 3, "wall3")]
    [InlineData(MagicTrack.Both, 1, 1, 1, 1, "both1")]
    [InlineData(MagicTrack.Both, 9, 5, 5, 5, "both5")]   // clamped to the game's top tier
    public void ApplySetsSpellsAndBothRelicsToTheTier(MagicTrack t, int tier, int sword, int wall, int relics, string tag)
    {
        var r = new RunState();
        MagicTraining.Apply(r, t, tier);
        Assert.Equal((t, sword, wall, relics, relics, tag), (r.Magic, r.FireSword, r.FireWall, r.HitMana, r.BlockMana, r.MagicTag));
    }

    [Fact]
    public void SpoilsOfferOnlyTrainedSpells()
    {
        Assert.True(MagicTraining.OffersFlame(MagicTrack.Earn) && MagicTraining.OffersWall(MagicTrack.Earn));
        Assert.True(MagicTraining.OffersFlame(MagicTrack.Flame) && !MagicTraining.OffersWall(MagicTrack.Flame));
        Assert.True(!MagicTraining.OffersFlame(MagicTrack.Wall) && MagicTraining.OffersWall(MagicTrack.Wall));
        Assert.True(MagicTraining.OffersFlame(MagicTrack.Both) && MagicTraining.OffersWall(MagicTrack.Both));
    }

    // Playtest: Both at tier 5 offered the same purse on each side.
    [Theory]
    [InlineData(MagicTrack.Both, 5, 5, false)]
    [InlineData(MagicTrack.Both, 5, 4, true)]
    [InlineData(MagicTrack.Earn, 0, 0, true)]
    [InlineData(MagicTrack.Earn, 5, 5, false)]
    [InlineData(MagicTrack.Flame, 5, 0, false)]   // the untrained wall pays copper too
    [InlineData(MagicTrack.Flame, 4, 0, true)]
    [InlineData(MagicTrack.Wall, 0, 5, false)]
    [InlineData(MagicTrack.None, 0, 0, false)]
    public void SpoilsAreAChoiceOnlyWhileASpellTierIsOffered(MagicTrack t, int sword, int wall, bool choice) =>
        Assert.Equal(choice, MagicTraining.SpoilsChoice(t, sword, wall));

    [Fact]
    public void MenuListsEveryTrackOnceWithEarnFirst()
    {
        Assert.Equal(MagicTrack.Earn, Menus.Magic[0].Track);
        Assert.Equal(Enum.GetValues<MagicTrack>().OrderBy(t => t), Menus.Magic.Select(o => o.Track).OrderBy(t => t));
        Assert.All(Menus.Magic, o => Assert.NotEmpty(o.Labels));
        Assert.All(Menus.Magic, o => Assert.DoesNotContain(Cue.MenuEnd, o.Labels));   // the list-edge bump
    }

    [Fact]
    public void TierOneWarnsOnlyWhereTheFlameIsTrained()
    {
        Assert.Contains("no impact sound", Phrases.TrainingTier(1, flame: true));
        Assert.DoesNotContain("impact", Phrases.TrainingTier(1, flame: false));
        Assert.Equal("Tier 2.", Phrases.TrainingTier(2, flame: true));
    }

    [Fact]
    public void SpellKeysNameTheKeysOfTheSpellsYouHave()
    {
        string both = Phrases.SpellKeys(true, true);
        Assert.StartsWith("Space or right trigger: flame sword", both);
        Assert.Contains("Alt or left trigger: fire wall", both);
        Assert.DoesNotContain("fire wall", Phrases.SpellKeys(true, false));
        Assert.DoesNotContain("flame sword", Phrases.SpellKeys(false, true));
        Assert.Equal("Alt or left trigger: fire wall.", Phrases.SpellKeys(false, true));
    }

    [Fact]
    public void StatusAddsManaOnlyWhenGiven()
    {
        Assert.Equal("Health 80 percent. 3 enemies left. Mana 20 of 50.", Phrases.Status(80, 3, 20, 50));
        Assert.Equal("Health 80 percent. 3 enemies left.", Phrases.Status(80, 3));
    }

    [Fact]
    public void TrainedRunsKeepTheirOwnBests()
    {
        var book = new RecordBook();
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 2, 1), 10, 1, "death"));
        Assert.True(book.Submit(RecordBook.Normal, new Depth(1, 1, 2), 10, 2, "death", magic: "flame2"));   // shallower, still its own best
        Assert.Equal(new Depth(1, 2, 1), book.Best(RecordBook.Normal));
        Assert.Equal(new Depth(1, 1, 2), book.Best(RecordBook.Normal, "flame2"));
        Assert.Null(book.Best(RecordBook.Normal, "none"));
        Assert.Equal("flame2", book.recent[1].magic);
        // An older file has no tag: it counts as earned magic.
        book.best[0].magic = null!;
        Assert.Equal(new Depth(1, 2, 1), book.Best(RecordBook.Normal));
    }
}
