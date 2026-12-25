using UnityEngine;
using UnityEngine.UI;
using Unvaled.Core;
using Unvaled.Game;
using Unvaled.Infra;
using Unvaled.Services;
using Object = UnityEngine.Object;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// Patch 17 (deviation 118): an "Unvaled" entry at the end of the game's main menu list, found with the arrows and
    /// opened with Enter like the game's own items. It is a clone of the list's last item with its game behaviour removed.
    /// </summary>
    internal static class MainMenuItem
    {
        private const string Name = "Unvaled";

        public static void Add(MenuMain menu, RunController run)
        {
            Transform list = MenuAdapter.MainList(menu);
            if (!list) { Log.Warn("menu", "main menu list not found: no Unvaled item (F9 still opens it)"); return; }
            if (list.Find(Name)) return;   // LoadGameDone runs again after a user change
            Selectable last = null;
            foreach (Transform c in list)
                if (c.gameObject.activeSelf && c.GetComponent<MenuListItem>() && c.GetComponent<Selectable>()) last = c.GetComponent<Selectable>();
            if (!last) { Log.Warn("menu", "main menu has no item to copy: no Unvaled item (F9 still opens it)"); return; }
            Selectable up = last.FindSelectableOnUp(), down = last.FindSelectableOnDown();

            // Built under an inactive holder, so none of the copied components' OnEnable runs (Continue hides itself there).
            var holder = new GameObject(Name + " holder");
            holder.SetActive(false);
            try
            {
                GameObject item = Object.Instantiate(last.gameObject, holder.transform, false);
                item.name = Name;
                foreach (MenuListItem c in item.GetComponents<MenuListItem>()) Object.DestroyImmediate(c);   // MenuList takes the first
                foreach (DisableForGameMode c in item.GetComponentsInChildren<DisableForGameMode>(true)) Object.DestroyImmediate(c);
                Button button = item.GetComponent<Button>();
                if (button) button.onClick = new Button.ButtonClickedEvent();
                item.AddComponent<GauntletMenuItem>().Run = run;
                item.transform.SetParent(list, false);
                item.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);

                // Explicit links below the last item, whatever the list's own mode, so the arrows reach it and back.
                Selectable mine = item.GetComponent<Selectable>();
                last.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = mine };
                mine.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = last, selectOnDown = down };
                if (down && down.navigation.mode == Navigation.Mode.Explicit && down.navigation.selectOnUp == last)
                {
                    Navigation n = down.navigation;   // the list wraps: its top now goes up to us
                    n.selectOnUp = mine;
                    down.navigation = n;
                }
                // Without a layout group the copy would sit on the last item: one row further, so automatic links above stay right.
                RectTransform rt = item.transform as RectTransform, lastRt = last.transform as RectTransform, upRt = up ? up.transform as RectTransform : null;
                if (!list.GetComponent<LayoutGroup>() && rt && lastRt && upRt && up.transform.parent == list)
                    rt.anchoredPosition += lastRt.anchoredPosition - upRt.anchoredPosition;
                Log.Info("menu", "Unvaled item added to the main menu after " + last.name + " (up " + (up ? up.name : "none") + ", down "
                                 + (down ? down.name : "none") + ", layout " + (list.GetComponent<LayoutGroup>() ? "group" : "none") + ")");
            }
            finally { Object.Destroy(holder); }
        }
    }

    /// <summary>Speaks its name through the mod's speech (no game clip names it) and opens the Unvaled menu, as F9 does.</summary>
    internal sealed class GauntletMenuItem : MenuListItem
    {
        internal RunController Run;
        private Utterance _label;

        public override bool CanSubmit() => true;

        public override void Selected() =>
            Guard.Run("menu/item", () => Run.S.Announcer.SayNow(_label = Lines.Narrator().Text("Unvaled.")), trip: false);

        public override void Deselected() => Guard.Run("menu/item", () => Run.S.Announcer.Drop(_label), trip: false);

        public override void Submit() =>
            Guard.Run("menu/item", () => { if (GauntletMenu.MainMenuFree()) Run.Fire(RunTrigger.OpenSetup); }, trip: false);
    }
}
