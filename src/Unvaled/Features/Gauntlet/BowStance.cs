using UnityEngine;
using Unvaled.Game;

namespace Unvaled.Features.Gauntlet
{
    /// <summary>
    /// A bow held in place (a volley, the Shaman duel, the Sleeping camp) with the game's own Hunting turn: DisableMove
    /// stays off, so HuntingPlayerState turns the player as in The Hunt; only a step is undone. When the sword comes out
    /// the player faces the way they started, so the shield covers the side the enemies come from (playtest: a turned
    /// player heard enemies "off" and blocked the wrong way).
    /// </summary>
    internal static class BowStance
    {
        private static Vector3 _home;
        private static Quaternion _facing;
        private static bool _on;

        public static bool On => _on;

        public static void Begin()
        {
            Player p = PlayerManager.Player;
            _home = p.transform.position;
            _facing = p.transform.rotation;
            _on = true;
            p.DisableMove = false;
        }

        /// <summary>Each frame: a step is undone; with <paramref name="mayWalk"/> (the camp's creep, the duel's dodge) the new spot is kept.</summary>
        public static void Tick(bool mayWalk = false)
        {
            if (!_on || PlayerManager.ControlType != ControlType.Hunting) return;
            Transform t = PlayerManager.Player.transform;
            if (mayWalk) { _home = t.position; return; }
            Vector3 pos = t.position;
            if (new Vector2(pos.x - _home.x, pos.z - _home.z).sqrMagnitude > 1e-4f) t.position = new Vector3(_home.x, pos.y, _home.z);
        }

        /// <summary>Back to the starting facing (and spot) before the sword comes out.</summary>
        public static void End()
        {
            if (!_on) return;
            _on = false;
            PlayerAdapter.Place(_home, _facing);
        }
    }
}
