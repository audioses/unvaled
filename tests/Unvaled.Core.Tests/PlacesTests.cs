using System.Linq;
using Unvaled.Core;
using Xunit;

namespace Unvaled.Core.Tests;

public class PlacesTests
{
    private static readonly string[] Rooms =
        { "Room_Cellar", "Room_Cave", "Room_Open_Exterior", "Room_Carriage", "Room_Forest", "Room_Open_Village", "Room_Training" };

    [Fact]
    public void EveryPlaceIsAGameLoopInAGameRoom()
    {
        Assert.All(Places.All, p =>
        {
            Assert.StartsWith("AMB_", p.Bed);
            Assert.Contains(p.Room, Rooms);
        });
        Assert.Equal(Places.All.Length, Places.All.Select(p => p.Id).Distinct().Count());
        Assert.Contains(Places.All, p => p.Size == PlaceSize.Small);
        Assert.Contains(Places.All, p => p.Size == PlaceSize.Big);
    }

    [Fact]
    public void ThePlaceChangesTheGroundUnderfoot()
    {
        Assert.Equal(Ground.Snow, Places.ById("blizzard")!.Ground);
        Assert.Equal(Ground.Wood, Places.ById("training hall")!.Ground);
        Assert.Equal(System.Enum.GetValues(typeof(Ground)).Length, Places.All.Select(p => p.Ground).Distinct().Count());   // every surface is heard
    }

    [Fact]
    public void ArenasDrawTheirOwnPlacesAndARushDrawsAll()
    {
        foreach (string arena in new[] { "training", "wolves", "yard", "ridge", "nether", "bandits" })
            Assert.All(Places.For(arena, false), Assert.NotNull);
        Assert.Empty(Places.For("pit", false));   // its own crowd
        Assert.Empty(Places.For("nowhere", false));
        Assert.Equal(Places.All.Length, Places.For("pit", true).Count);
    }

    [Fact]
    public void ANewPlaceIsNeverTheOneYouLeft()
    {
        var rng = new Rng(9);
        var pool = Places.For("ridge", false);
        PlaceDef? at = null;
        for (int i = 0; i < 50; i++)
        {
            PlaceDef? next = Places.Pick(pool, at!, rng);
            Assert.NotEqual(at, next);
            at = next;
        }
        Assert.Null(Places.Pick(Places.For("pit", false), null!, rng));
    }
}
