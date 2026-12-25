using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    internal static class CombatAdapter
    {
        /// <summary>
        /// Every enemy registered with CombatManager. Entries may be Unity-null (reused slots) or inactive: an
        /// inactive enemy still holds its slot (critic §2.2). Used by the arena's fallback sweep.
        /// </summary>
        public static BaseEnemy[] Enemies() => G.Get<BaseEnemy[]>(G.CombatEnemies, CombatManager.Instance) ?? new BaseEnemy[0];
    }
}
