using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    public enum PlaceSize { Small, Big, Open }

    /// <summary>The game's footstep surfaces, in its LocationType order (steps, falls and drops pick their sound by it).</summary>
    public enum Ground { Dirt, Stone, Wet, Snow, Wood }

    /// <summary>A sound place: one always-loaded ambience loop, one of the game's seven reverb rooms (Wwise aux buses), and its ground.</summary>
    public sealed class PlaceDef
    {
        public string Id, Bed, Room;
        public PlaceSize Size;
        public Ground Ground;
    }

    /// <summary>
    /// Deviation 129 (playtest: "the current ambiences are boring; scenes to switch, big areas, small areas, reverby ones").
    /// Deviation 138 (playtest: "the surface always stays the same"): each place also sets the footstep ground.
    /// Every Bed is in the persistent ATMOSPHERE or Enviro_SFX bank, every Room an aux bus of Init. A normal or Chaos run
    /// draws a place that fits the arena's arrival text for each visit; a rush moves through all of them, a new one each tier.
    /// </summary>
    public static class Places
    {
        public static readonly PlaceDef[] All =
        {
            P("cellar", "AMB_cellar", "Room_Cellar", PlaceSize.Small, Ground.Stone),
            P("training hall", "AMB_village_busy_INT", "Room_Training", PlaceSize.Small, Ground.Wood),
            P("cave", "AMB_cave", "Room_Cave", PlaceSize.Big, Ground.Stone),
            P("temple", "AMB_temple", "Room_Cave", PlaceSize.Big, Ground.Stone),
            P("night forest", "AMB_forest_night", "Room_Forest", PlaceSize.Open, Ground.Dirt),
            P("windy forest", "AMB_forest_windy", "Room_Forest", PlaceSize.Open, Ground.Dirt),
            P("rainy forest", "AMB_forest_light_rain", "Room_Forest", PlaceSize.Open, Ground.Wet),
            P("snowy forest", "AMB_forest_snowy", "Room_Forest", PlaceSize.Open, Ground.Snow),
            P("birdsong forest", "AMB_forest_day_birds", "Room_Forest", PlaceSize.Open, Ground.Dirt),
            P("glade camp", "AMB_camp_glades", "Room_Forest", PlaceSize.Open, Ground.Dirt),
            P("swamp", "AMB_swamp", "Room_Forest", PlaceSize.Open, Ground.Wet),
            P("mountain pass", "AMB_mountain_country", "Room_Open_Exterior", PlaceSize.Open, Ground.Stone),
            P("blizzard", "AMB_blizzard_QUIET", "Room_Open_Exterior", PlaceSize.Open, Ground.Snow),
            P("storm", "AMB_thunderstorm", "Room_Open_Exterior", PlaceSize.Open, Ground.Wet),
            P("grassland", "AMB_grasslands_day", "Room_Open_Exterior", PlaceSize.Open, Ground.Dirt),
            P("countryside", "AMB_countryside_light_wind", "Room_Open_Exterior", PlaceSize.Open, Ground.Dirt),
            P("battlefield", "AMB_battle", "Room_Open_Exterior", PlaceSize.Open, Ground.Dirt),
            P("burning village", "AMB_burning_village", "Room_Open_Village", PlaceSize.Open, Ground.Dirt),
            P("rainy village", "AMB_village_rain", "Room_Open_Village", PlaceSize.Open, Ground.Wet),
            P("village storm", "AMB_village_rain_storm", "Room_Open_Village", PlaceSize.Open, Ground.Wet),
        };

        // Each arena's places agree with its arrival text (Scenes); the Pit keeps its own crowd, so it has none.
        private static readonly Dictionary<string, string[]> ByArena = new Dictionary<string, string[]>
        {
            { "training", new[] { "training hall", "countryside", "rainy village", "grassland" } },
            { "wolves", new[] { "night forest", "windy forest", "rainy forest", "snowy forest" } },
            { "yard", new[] { "burning village", "village storm", "battlefield" } },
            { "ridge", new[] { "mountain pass", "blizzard", "storm" } },
            { "nether", new[] { "cave", "swamp", "temple", "night forest" } },
            { "bandits", new[] { "birdsong forest", "glade camp", "rainy forest" } },
        };

        public static PlaceDef ById(string id) => All.FirstOrDefault(p => p.Id == id);

        /// <summary>The places a visit may draw from: all of them in a rush, else the arena's (none for an arena not listed).</summary>
        public static IReadOnlyList<PlaceDef> For(string arenaId, bool rush)
        {
            if (rush) return All;
            return arenaId != null && ByArena.TryGetValue(arenaId, out string[] ids) ? ids.Select(ById).ToArray() : new PlaceDef[0];
        }

        /// <summary>A place from the pool, never the current one while another is left; null for an empty pool.</summary>
        public static PlaceDef Pick(IReadOnlyList<PlaceDef> pool, PlaceDef current, Rng rng)
        {
            if (pool.Count == 0) return null;
            var others = pool.Where(p => p != current).ToList();
            return rng.Pick(others.Count > 0 ? others : pool.ToList());
        }

        private static PlaceDef P(string id, string bed, string room, PlaceSize size, Ground ground) =>
            new PlaceDef { Id = id, Bed = bed, Room = room, Size = size, Ground = ground };
    }
}
