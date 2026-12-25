using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    /// <summary>The game's story flags: GameSaveData._storyFlags, the list the save stores by index (flow.md §8).</summary>
    internal static class StoryAdapter
    {
        public static StoryFlag[] Flags()
        {
            var data = G.Get<GameSaveData>(G.SaveData, Manager<PlatformManager>.Instance);
            return data ? G.Get<StoryFlag[]>(G.SaveStoryFlags, data) ?? new StoryFlag[0] : new StoryFlag[0];
        }
    }
}
