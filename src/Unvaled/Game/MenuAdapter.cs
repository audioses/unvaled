using UnityEngine;
using G = Unvaled.Game.GameAccess;

namespace Unvaled.Game
{
    internal static class MenuAdapter
    {
        /// <summary>The main menu's top MenuList: child 0 of its main canvas, as MenuMain.LoadGameDone opens it. Null if not found.</summary>
        public static Transform MainList(MenuMain menu)
        {
            Component canvas = G.MenuMainCanvas != null ? G.Get<Component>(G.MenuMainCanvas, menu) : null;
            return canvas && canvas.transform.childCount > 0 ? canvas.transform.GetChild(0) : null;
        }
    }
}
