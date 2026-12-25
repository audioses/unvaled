using System.Collections.Generic;
using UnityEngine;
using Unvaled.Core;
using Unvaled.Infra;

namespace Unvaled.Services
{
    /// <summary>
    /// The player's kit and magic for the run, through the game's own inventory (GiveItem, never overrides:
    /// critic C10). Stock items only; never an empty weapon, armour or shield slot.
    /// </summary>
    internal sealed class LoadoutService
    {
        private readonly Dictionary<string, ItemStats> _items = new Dictionary<string, ItemStats>();

        /// <summary>A loaded item asset by name, or null. Only assets of loaded scenes are found (critic C8).</summary>
        public ItemStats Find(string asset)
        {
            if (string.IsNullOrEmpty(asset)) return null;
            ItemStats item;
            if (_items.TryGetValue(asset, out item) && item) return item;
            _items.Clear();
            foreach (ItemStats i in Resources.FindObjectsOfTypeAll<ItemStats>())
                if (i && !_items.ContainsKey(i.name)) _items[i.name] = i;
            return _items.TryGetValue(asset, out item) ? item : null;
        }

        /// <summary>
        /// Gives the four items. Only in Cinema control (no swing or raised shield in progress: the shield stats are
        /// read when it is raised, critic §2.8). A slot whose item cannot be found keeps its current item.
        /// </summary>
        public bool ApplyKit(Kit k)
        {
            if (PlayerManager.ControlType != ControlType.Cinema)
            {
                Log.Warn("loadout", "kit change refused outside Cinema control");
                return false;
            }
            bool ok = true;
            foreach (string asset in new[] { k.Weapon, k.Armour, k.Shield, k.Bow })   // GiveItem routes the bow to the ranged slot
            {
                ItemStats item = Find(asset);
                if (item) PlayerManager.Player.GiveItem(item);
                else
                {
                    ok = false;
                    Log.Error("loadout", "item '" + asset + "' is not loaded; slot unchanged");
                }
            }
            return ok;
        }

        /// <summary>Raw tier setters (the public setters write the backing fields, not the overrides).</summary>
        public void ApplyMagic(int fireSword, int fireWall, int hitMana, int blockMana)
        {
            Player p = PlayerManager.Player;
            p.FireSwordTier = fireSword;
            p.FireWallTier = fireWall;
            p.HitManaTier = hitMana;
            p.BlockManaTier = blockMana;
        }

        public void EnableAbilities()
        {
            Player p = PlayerManager.Player;
            p.enableSword = p.enableShield = p.enableFireSword = p.enableFireWall = true;
        }
    }
}
