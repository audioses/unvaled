using System.Collections.Generic;
using System.Linq;

namespace Unvaled.Core
{
    /// <summary>The per-tier arena order from Gameplay.Arenas (DESIGN §6: first and last fixed, middle shuffled).</summary>
    public static class ArenaRotation
    {
        /// <summary>
        /// Scenes not in the Arenas table, and repeats, are dropped and reported in <paramref name="errors"/>.
        /// The result's length is the "of N" round denominator.
        /// </summary>
        public static string[] Build(IEnumerable<string> configured, bool shuffleMiddle, Rng rng, ICollection<string> errors)
        {
            var scenes = new List<string>();
            foreach (string raw in configured ?? Enumerable.Empty<string>())
            {
                string scene = raw?.Trim();
                if (string.IsNullOrEmpty(scene)) continue;
                if (Arenas.ByScene(scene) == null) errors?.Add("Arenas: '" + scene + "' is not a known arena");
                else if (scenes.Contains(scene)) errors?.Add("Arenas: '" + scene + "' is listed twice");
                else scenes.Add(scene);
            }
            if (shuffleMiddle && scenes.Count > 3)
            {
                var middle = scenes.GetRange(1, scenes.Count - 2);
                rng.Shuffle(middle);
                scenes = new[] { scenes[0] }.Concat(middle).Concat(new[] { scenes[scenes.Count - 1] }).ToList();
            }
            return scenes.ToArray();
        }
    }
}
